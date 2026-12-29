using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// Only explicit installation, linking and launch use the automatic profile.
// An idle update or read-only audit never changes a game or searches for large files.
partial class Core {
  bool autoProfile,quickProfile,cachedProfile;
  internal bool KoreanDataMissing {get;private set;}
  internal const string MissingLanguage="한글 자료 없음  ·  게임 설정에서 빌드 18414용 Data\\koKR를 선택하세요.";
  internal void ClientDefaults(bool remember,bool quick=false){
    autoProfile=true;quickProfile=quick;
    On.Add("local");
    if(remember)On.Add("remember");
  }
  IEnumerable<string> KoreanLocations(){
    // Prefer a previously selected game over a broad drive search, especially
    // when installing a second client next to an already working Korean game.
    if(!StandaloneGame&&File.Exists(Ini)){
      string saved=ServerFiles.Value(ServerFiles.Settings(Ini),"client","");
      if(!string.IsNullOrEmpty(saved)){
        string file=Path.Combine(Root,saved);
        if(Discovery.ValidExe(file))yield return Path.GetDirectoryName(file);
      }
    }
    string near=Discovery.Game(Root);
    if(near!=null)yield return Path.GetDirectoryName(near);
    var parent=Directory.GetParent(Client);
    if(parent!=null)foreach(string dir in Discovery.Folders(parent.FullName,2,120,false))yield return dir;
    foreach(string dir in Discovery.MainDirs(Root))yield return dir;
    // General game discovery ranks all matches. Here a single verified copy
    // is enough. Visit fixed drives in turn so a busy first disk does not
    // have to finish its entire tree before we try another local drive.
    var scans=DriveInfo.GetDrives().Where(d=>d.DriveType==DriveType.Fixed&&d.IsReady)
      .Select(d=>Discovery.Folders(d.RootDirectory.FullName,7,1500,true).GetEnumerator()).ToList();
    try{
      while(scans.Count!=0){
        for(int i=scans.Count-1;i>=0;i--){
          Work.Check();
          if(!scans[i].MoveNext()){scans[i].Dispose();scans.RemoveAt(i);continue;}
          string dir=scans[i].Current;
          if(Directory.Exists(Language.Folder(dir))||Directory.Exists(Path.Combine(dir,"koKR")))yield return dir;
        }
      }
    }finally{foreach(var scan in scans)scan.Dispose();}
  }
  string FindKoreanData(){
    Work.Send("이 PC에서 빌드 18414용 한국어 자료를 찾습니다.",-1);
    string target=Language.Folder(Client);
    var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    foreach(string folder in KoreanLocations().Distinct(StringComparer.OrdinalIgnoreCase)){
      Work.Check();
      string dir=Language.Source(folder);
      if(dir==null||ServerFiles.SamePath(dir,target)||!seen.Add(dir))continue;
      var drive=Path.GetPathRoot(Path.GetFullPath(dir));
      if(string.IsNullOrEmpty(drive)||drive.StartsWith(@"\\")||new DriveInfo(drive).DriveType!=DriveType.Fixed)continue;
      try{
        SafeFiles.NoLinks(drive,dir);
        foreach(var item in Language.Items)SafeFiles.NoLinks(dir,Path.Combine(dir,item.Name));
      }catch(InvalidDataException){continue;}catch(IOException){continue;}catch(UnauthorizedAccessException){continue;}
      try{
        // A same-sized but corrupt candidate must not hide another valid source.
        bool matches=true;
        foreach(var item in Language.Items){
          Work.Check();
          if(!Language.Matches(dir,item,false)){matches=false;break;}
        }
        if(matches)return dir;
      }catch(IOException){continue;}catch(UnauthorizedAccessException){continue;}
    }
    return null;
  }
  void InspectProfile(){
    int port=StandaloneGame?3724:Rt.Auth.Port;
    if(!StandaloneGame&&Rt.Problem!=null)throw new IOException("서버 로그인 설정을 확인할 수 없습니다. "+Rt.Problem);
    var old=GameConnection.Parse(originalWtf);
    if(old.Conflicting)throw new InvalidDataException("Config.wtf의 접속 주소가 여러 개이거나 형식이 잘못되었습니다. 원본을 유지했습니다.");
    string local=Language.Config(originalWtf,false,true,port);
    if(!GameConnection.Parse(local).Local(port))
      throw new InvalidDataException("다른 portal 설정이 있어 로컬 접속을 확인할 수 없습니다. Config.wtf의 portal을 확인하세요. 기존 파일은 유지했습니다.");
    bool installed=Language.Installed(Client);
    if(!installed&&string.IsNullOrEmpty(KoSource)&&!CheckOnly)KoSource=FindKoreanData();
    if(!installed&&string.IsNullOrEmpty(KoSource)){
      KoreanDataMissing=true;
      Checked.Add(MissingLanguage);
      Work.Send(MissingLanguage,-1);
      return;
    }
    // Cache only unchanged files checked during this process. New sources,
    // configuration changes, and normal installation always verify full bytes.
    cachedProfile=quickProfile&&installed&&Language.Config(originalWtf,true,true,port)==originalWtf;
    On.Add("locale");
  }
  internal static string ConnectGame(string root,string file,WorkReport w,bool remember,int expectedPort){
    if(InstallState.CheckGame(file)!=Present.Yes)throw new IOException("빌드 18414 실행 파일과 게임 자료를 확인하세요.");
    var job=new Core(w){Root=root,ClientExe=file};
    job.ClientDefaults(remember,true);
    job.Inspect();w.Check();
    if(expectedPort!=0&&job.Rt.Auth.Port!=expectedPort)throw new IOException("서버의 로그인 포트가 변경되었습니다. 다시 확인하세요.");
    if(job.NeedsChanges){job.Prepare();w.Check();job.Commit();}
    if(!GameConnection.Read(file).Local(job.Rt.Auth.Port))throw new IOException("게임의 로컬 접속 주소를 확인하지 못했습니다.");
    if(remember){
      string saved=ServerFiles.Value(ServerFiles.Settings(job.Ini),"client","");
      if(string.IsNullOrEmpty(saved)||!ServerFiles.SamePath(Path.Combine(root,saved),file))throw new IOException("저장된 게임 위치를 확인하세요.");
    }
    string current=WorldOptions.Read(job.ConfigFile);
    if(job.KoreanDataMissing){
      if(Language.Setting(current,"locale").Equals("koKR",SafeFiles.Ci))
        throw new IOException("게임 설정은 한국어이지만 한국어 파일이 부족합니다. "+MissingLanguage);
      return MissingLanguage;
    }
    if(!Language.Installed(job.Client)||Language.Config(current,true,true,job.Rt.Auth.Port)!=current)
      throw new IOException("한국어와 로컬 접속 설정을 다시 확인하세요.");
    return null;
  }
}
