using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Both the first-run window and the dashboard install into new, private directories.
// Only a fully prepared directory is renamed into the requested location.
static class DirectInstall {
  internal const int MaxServerPath=119;
  internal const string ServerName="MOPPREMIUM",ClientName="Pandaria-18414";
  // The server grows during import. Include a cold DB copy, DB growth,
  // the local model and per-file allocation, not just the archive size.
  internal static long RequiredSpace(bool server,long download){
    return checked((server?Package.ServerExpanded+2300000000L+Package.Model.Bytes+InstallPatch.ExtraStorage:Package.ClientExpanded+Language.Bytes*2)+download);
  }
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
  static extern bool GetDiskFreeSpace(string root,out uint sectors,out uint bytes,out uint unused,out uint total);
  internal static long Storage(string parent,bool server,long download){
    string root=Path.GetPathRoot(SafeFiles.Full(parent));
    uint sectors,bytes,free,count;
    long cluster=GetDiskFreeSpace(root,out sectors,out bytes,out free,out count)?(long)sectors*bytes:4096;
    if(!server&&download>0&&new DriveInfo(root).DriveFormat.StartsWith("FAT",StringComparison.OrdinalIgnoreCase))
      throw new IOException("게임 ZIP을 저장할 수 없는 파일 시스템입니다. NTFS 또는 exFAT 드라이브를 선택하세요.");
    return checked(RequiredSpace(server,download)+cluster*(server?41000L:512L));
  }
  internal static string CheckFolder(string parent,bool server) {
    if(string.IsNullOrWhiteSpace(parent))throw new IOException("설치 위치를 선택하세요.");
    if(Path.GetPathRoot(SafeFiles.Full(parent)).Length!=3)throw new IOException("로컬 드라이브를 선택하세요.");
    if(File.Exists(parent))throw new IOException("설치 위치로 파일 대신 상위 폴더를 선택하세요.");
    string path=SafeFiles.Under(parent,server?ServerName:ClientName);
    if(Directory.Exists(path)||File.Exists(path))
      throw new IOException(Path.GetFileName(path)+" 폴더가 이미 있습니다. ‘폴더 선택’으로 연결하거나 다른 곳에 설치하세요.");
    if(path.Length>(server?MaxServerPath:142))throw new IOException("더 짧은 설치 경로를 선택하세요. 예를 들어 D:\\Pandaria를 사용할 수 있습니다.");
    if(Discovery.IsServer(parent)||Discovery.GameFolder(parent))throw new IOException("기존 서버나 게임 내부에는 새로 설치하지 않습니다. 상위 폴더를 선택하세요.");
    SafeFiles.NoLinks(parent,ArchiveSource.Cache(parent));
    return path;
  }
  internal static string Destination(string parent,bool server,long download=0) {
    string path=CheckFolder(parent,server);
    InstallSpace.Inspect(parent,server,download).Require();
    return path;
  }
  internal static long Remaining(string parent,bool server,string archive,string world){
    if(!server)return 0; // Direct download is already covered by the expanded client allowance.
    long bytes=string.IsNullOrEmpty(archive)?ArchiveSource.Remaining(Package.Server,parent):0;
    if(server&&string.IsNullOrEmpty(world))bytes=checked(bytes+ArchiveSource.Remaining(Package.World,parent));
    return bytes;
  }
  internal static string Server(string parent,string archive,string world,bool copy,string client,WorkReport w,Action committing,string model=null) {
    return ServerWithMapChoice(parent,archive,world,copy,client,w,committing,model,true);
  }
  internal static string ServerWithMapChoice(string parent,string archive,string world,bool copy,string client,WorkReport w,Action committing,string model,bool autoMap) {
    Destination(parent,true,Remaining(parent,true,archive,world));
    Directory.CreateDirectory(parent);
    var korean=InstallPatch.Prepare(parent,w);
    w.Check();
    string patch=string.IsNullOrEmpty(world)?ArchiveSource.Resolve(Package.World,null,parent,w):world;
    // Check the small companion before spending time transferring or extracting the server.
    byte[] verifiedWorld=Install.World(patch,parent,w);
    string media=ArchiveSource.Resolve(Package.Server,archive,parent,w);
    return Install.Server(media,parent,w,(root,dest)=>{
      var task=new Core(w){Root=root,WorldPath=patch,PublishRoot=dest,ModelPath=model};
      korean.Stage(task);
      task.VerifiedCompanion(verifiedWorld);
      task.On.UnionWith(new[]{"world","ko","names","botfix","zones","guild","ah","ai"});
      // Plan from the newly extracted server, never the user's other installation.
      var baseline=new ServerRuntime(root);
      if(baseline.Problem!=null)throw new IOException(baseline.Problem);
      string workers=MapWorkers.InstallTarget(baseline,autoMap);
      if(workers!=baseline.Get(MapWorkers.Key))task.Options[MapWorkers.Key]=workers;
      w.Send("한글/디비오류 패치와 카나나 모델, 월드 수정본을 준비합니다.",-1);
      task.Inspect();
      task.Prepare();
      w.Check();committing();w.Check();
      task.Commit();
      task.Rt.Reload(true);task.Rt.Poll();
      if(task.Rt.Busy||task.Rt.Issue!=null||task.Rt.Get("DBC.Locale")!="1"||
         task.Rt.Get("RealmZone")!="6"||task.Rt.Get("StrictPlayerNames")!="0"||
         task.skipped.Contains("ko")||!Kanana.Configured(task.Rt))
        throw new IOException("한글 패치와 월드 서버 설정을 검증하지 못했습니다. 설치 위치를 확인하세요.");
      if(task.Rt.Get(MapWorkers.Key)!=workers)
        throw new IOException("맵 처리 스레드 저장 결과를 확인하지 못했습니다.");
      MapWorkers.SetAutomatic(root,workers,autoMap);
      if(copy){
        string target=Path.Combine(root,"판다리아 통합 런처.exe");
        File.Copy(Application.ExecutablePath,target,false);
      }
      if(Discovery.ValidExe(client))ServerFiles.SaveIni(Path.Combine(root,"launcher.ini"),client);
    });
  }
  // No automatic ZIP source. A user-picked ZIP can supply verified Data
  // only, and follows exactly the same Korean executable installation.
  internal static string Client(string parent,string archive,string root,WorkReport w,Action committing,string reuse=null) {
    return ClientWithChoice(parent,archive,root,w,committing,reuse,false);
  }
  // Only an existing, explicitly saved link is eligible. Nearby folders,
  // the source of reused data and a candidate's login history are not consent.
  internal static bool SameSavedClient(string root,string exe){
    if(string.IsNullOrWhiteSpace(root)||string.IsNullOrWhiteSpace(exe))return false;
    try{
      string file=Path.Combine(root,"launcher.ini");
      SafeFiles.NoLinks(root,file);
      if(!File.Exists(file))return false;
      string prior=ServerFiles.Value(ServerFiles.Settings(file),"client","");
      return !string.IsNullOrWhiteSpace(prior)&&ServerFiles.SamePath(Path.Combine(root,prior),exe);
    }catch(Exception){return false;}
  }
  internal static bool CanKeepClient(string root,string exe){
    return SameSavedClient(root,exe)&&InstallState.CheckGame(exe)==Present.Yes;
  }
  internal static void RequireSavedClient(string root,string exe){
    if(!CanKeepClient(root,exe))
      throw new IOException("기존 게임 연결이 달라졌거나 파일을 확인할 수 없습니다. 경로를 바꾸지 않았습니다. 게임 폴더를 다시 확인하세요.");
  }
  internal static string ClientWithChoice(string parent,string archive,string root,WorkReport w,Action committing,string reuse,bool keep) {
    if(keep)RequireSavedClient(root,reuse);
    string target=Destination(parent,false);
    w.Check();
    Directory.CreateDirectory(parent);
    return Client18414.Install(parent,target,root,reuse,archive,w,committing,keep);
  }
  internal static void PrepareGame(Core task,string exe,string published,WorkReport w,Action committing) {
    if(InstallState.CheckGame(exe)!=Present.Yes)throw new InvalidDataException("게임 실행 파일과 18414 자료를 확인하지 못했습니다.");
    task.ClientExe=exe;task.PublishClient=Path.GetDirectoryName(published);
    task.On.UnionWith(E81Channel.AddonIds);
    task.ClientDefaults(false);
    w.Send("GM 미니바, 봇 대화, 봇 제어의 최신 버전을 확인합니다.",-1);
    task.Inspect();
    if(task.Skips.Count!=0)throw new IOException(string.Join("\n",task.Skips));
    task.Prepare();w.Check();committing();w.Check();
    task.Commit();
    if(!Language.Installed(task.Client)||!task.On.Contains("locale")||
       Language.Config(WorldOptions.Read(task.ConfigFile),true,true,task.StandaloneGame?3724:task.Rt.Auth.Port)!=WorldOptions.Read(task.ConfigFile))
      throw new IOException("한국어 게임 자료와 로컬 접속 설정을 확인할 수 없습니다.");
    foreach(string id in E81Channel.AddonIds)
      if(task.Addon(id,false)!=0)throw new IOException(E81Channel.For(id).Title+" 설치를 확인하지 못했습니다.");
  }
  // Keep the chosen directory, relative paths, comments, BOM and line endings.
  // A read-only or ambiguous INI cannot make the game fall back to x64.
  internal static bool MigrateGameLink(string root,string prior,string exe){
    if(string.IsNullOrWhiteSpace(prior)||!Discovery.ValidExe(exe)||
       !Discovery.GameFiles.Contains(Path.GetFileName(prior),StringComparer.OrdinalIgnoreCase))return false;
    var old=Path.GetFullPath(Path.Combine(root,prior));
    if(ServerFiles.SamePath(old,exe)||!ServerFiles.SamePath(Path.GetDirectoryName(old),Path.GetDirectoryName(exe))||
       InstallState.CheckGameFiles(exe,false)!=Present.Yes)return false;
    string ini=Path.Combine(root,"launcher.ini");
    SafeFiles.NoLinks(root,ini);
    var raw=File.ReadAllBytes(ini);
    var utf8=new UTF8Encoding(false,true);
    var text=utf8.GetString(raw);
    var keys=Regex.Matches(text,@"(?im)^(?:\uFEFF)?[ \t]*client[ \t]*=[ \t]*""?");
    if(keys.Count!=1)return false;
    int start=keys[0].Index+keys[0].Length;
    if(!text.Substring(start).StartsWith(prior,StringComparison.Ordinal)||
       ServerFiles.Value(ServerFiles.Settings(ini),"client","")!=prior)return false;
    int length=Path.GetFileName(prior).Length,offset=start+prior.Length-length;
    var updated=text.Remove(offset,length).Insert(offset,Discovery.GameExe);
    var snapshot=new Snapshot(root,null);
    snapshot.Save(ini);
    if(!raw.SequenceEqual(File.ReadAllBytes(ini)))throw new IOException("게임 연결이 변경되어 기존 설정을 유지했습니다.");
    SafeFiles.Atomic(ini,utf8.GetBytes(updated));
    return true;
  }
  // A new client was configured in its staging folder. Save the final path only after publication.
  internal static void Remember(string root,string exe) {
    if(!Discovery.ValidExe(exe)||!Discovery.IsServer(root))throw new IOException("서버와 게임의 설치 경로를 확인하세요.");
    ServerFiles.RequireBase(root,false);
    string file=Path.Combine(root,"launcher.ini");
    SafeFiles.NoLinks(root,file);
    string current=File.Exists(file)?ServerFiles.Value(ServerFiles.Settings(file),"client",""):"";
    if(!string.IsNullOrEmpty(current)&&ServerFiles.SamePath(Path.Combine(root,current),exe))return;
    var backup=new Snapshot(root,null);
    backup.Save(file);
    ServerFiles.SaveIni(file,exe);
    if(!ServerFiles.SamePath(ServerFiles.Value(ServerFiles.Settings(file),"client",""),exe))
      throw new IOException("게임 경로를 저장하지 못했습니다. 설치한 폴더를 다시 선택하세요.");
    backup.Note("게임 폴더 연결 완료");
  }
}
