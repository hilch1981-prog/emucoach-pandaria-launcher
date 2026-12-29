using System;
using System.IO;
using System.Windows.Forms;

// Both the first-run window and the dashboard install into new, private directories.
// Only a fully prepared directory is renamed into the requested location.
static class DirectInstall {
  internal const int MaxServerPath=119;
  internal const string ServerName="MOPPREMIUM",ClientName="Pandaria-18414";
  internal static long RequiredSpace(bool server,long download){
    return (server?14800000000L+Package.Model.Bytes:Package.ClientExpanded)+download;
  }
  internal static string Destination(string parent,bool server) {
    if(string.IsNullOrWhiteSpace(parent))throw new IOException("설치 위치를 선택하세요.");
    string path=SafeFiles.Under(parent,server?ServerName:ClientName);
    if(Directory.Exists(path)||File.Exists(path))
      throw new IOException(Path.GetFileName(path)+" 폴더가 이미 있습니다. ‘폴더 선택’으로 연결하거나 다른 곳에 설치하세요.");
    if(path.Length>(server?MaxServerPath:142))throw new IOException("더 짧은 설치 경로를 선택하세요. 예를 들어 D:\\Pandaria를 사용할 수 있습니다.");
    if(Discovery.IsServer(parent)||Discovery.ClientAt(parent)!=null)throw new IOException("기존 서버나 게임 내부에는 새로 설치하지 않습니다. 상위 폴더를 선택하세요.");
    SafeFiles.NoLinks(parent,ArchiveSource.Cache(parent));
    SafeFiles.Space(parent,server?14800000000L:Package.ClientExpanded);
    return path;
  }
  internal static string Server(string parent,string archive,string world,bool copy,string client,WorkReport w,Action committing,string model=null) {
    return ServerWithMapChoice(parent,archive,world,copy,client,w,committing,model,true);
  }
  internal static string ServerWithMapChoice(string parent,string archive,string world,bool copy,string client,WorkReport w,Action committing,string model,bool singleWorker) {
    Destination(parent,true);
    Directory.CreateDirectory(parent);
    long need=RequiredSpace(true,0);
    if(string.IsNullOrEmpty(archive))need+=ArchiveSource.Remaining(Package.Server,parent);
    if(string.IsNullOrEmpty(world))need+=ArchiveSource.Remaining(Package.World,parent);
    SafeFiles.Space(parent,need);
    string patch=string.IsNullOrEmpty(world)?ArchiveSource.Resolve(Package.World,null,parent,w):world;
    // Check the small companion before spending time transferring or extracting the server.
    Install.World(patch,parent,w);
    string media=ArchiveSource.Resolve(Package.Server,archive,parent,w);
    return Install.Server(media,parent,w,(root,dest)=>{
      var task=new Core(w){Root=root,WorldPath=patch,PublishRoot=dest,ModelPath=model};
      task.On.UnionWith(new[]{"world","ko","names","botfix","zones","guild","ah","ai"});
      if(singleWorker)task.Options[MapWorkers.Key]="1";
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
      if(singleWorker&&task.Rt.Get(MapWorkers.Key)!="1")
        throw new IOException("맵 처리 스레드 저장 결과를 확인하지 못했습니다.");
      MapWorkers.Remember(root,singleWorker?"single":"keep");
      if(copy){
        string target=Path.Combine(root,"판다리아 통합 런처.exe");
        File.Copy(Application.ExecutablePath,target,false);
      }
      if(Discovery.ValidExe(client))ServerFiles.SaveIni(Path.Combine(root,"launcher.ini"),client);
    });
  }
  internal static string Client(string parent,string archive,string root,WorkReport w,Action committing) {
    Destination(parent,false);
    Directory.CreateDirectory(parent);
    if(string.IsNullOrEmpty(archive))SafeFiles.Space(parent,RequiredSpace(false,ArchiveSource.Remaining(Package.Client,parent)));
    string media=ArchiveSource.Resolve(Package.Client,archive,parent,w);
    using(var verified=Package.Client.Open(media,w))
      return DeployGame(verified,parent,root,w,committing);
  }
  // The caller holds the verified archive open for the entire extraction.
  internal static string DeployGame(Stream verified,string parent,string root,WorkReport w,Action committing){
    string file=Install.ExtractGame(verified,parent,w,(temp,published)=>PrepareGame(root,parent,temp,published,w,committing));
    if(root!=null)Remember(root,file);
    return file;
  }
  internal static void PrepareGame(string root,string parent,string exe,string published,WorkReport w,Action committing) {
    if(InstallState.CheckGame(exe)!=Present.Yes)throw new InvalidDataException("게임 실행 파일과 18414 자료를 확인하지 못했습니다.");
    var task=new Core(w){
      Root=root??ArchiveSource.Cache(parent),StandaloneGame=root==null,
      ClientExe=exe,PublishClient=Path.GetDirectoryName(published),RepairAddons=true
    };
    task.On.UnionWith(new[]{"gm","chat","local"});
    if(Language.Installed(Path.GetDirectoryName(exe)))task.On.Add("locale");
    w.Send("GM 미니바와 봇 대화의 최신 버전을 확인합니다.",-1);
    task.Inspect();
    if(task.Skips.Count!=0)throw new IOException(string.Join("\n",task.Skips));
    task.Prepare();w.Check();committing();w.Check();
    task.Commit();
    foreach(string id in new[]{"gm","chat"})
      if(task.Addon(id,false)!=0)throw new IOException(E81Channel.For(id).Title+" 설치를 확인하지 못했습니다.");
  }
  // A folder selection changes only the launcher preference. Changing Config.wtf or
  // addons on a pre-existing client stays in the normal backed-up Apply workflow.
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
