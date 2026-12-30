using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// Install, link, game settings and launch share the Korean profile.
// An idle update does not scan for language archives. Previews never write.
partial class Core {
  bool autoProfile,quickProfile,cachedProfile,clientSettings;
  internal bool KoreanSettingsPending {get;private set;}
  internal int KoreanFilesPending {get{return needed.Count;}}
  internal const string MissingLanguage="한국어 게임 자료를 모두 확인하지 못했습니다. 게임 설정을 확인하세요.";
  internal void ClientDefaults(bool remember,bool quick=false){
    autoProfile=true;quickProfile=quick;
    On.Add("local");
    if(remember)On.Add("remember");
  }
  // The game settings page uses the same automatic Korean profile as install,
  // folder selection and launch. Local routing remains an independent choice.
  internal void ClientSettings(bool connectLocal){
    ClientDefaults(true);
    clientSettings=true;
    if(!connectLocal)On.Remove("local");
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
    yield return Client;
    var parent=Directory.GetParent(Client);
    if(parent!=null)foreach(string dir in Discovery.Folders(parent.FullName,2,120,false))yield return dir;
    foreach(string dir in Discovery.MainDirs(Root))yield return dir;
    // Users and Program Files are intentionally excluded from broad scans.
    // Look in just the current user's usual unpack locations and game folders.
    foreach(string home in new[]{Discovery.Downloads,Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
             Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)}){
      if(string.IsNullOrEmpty(home))continue;
      foreach(string dir in Discovery.Folders(home,3,90,true)){
        Work.Check();
        if(Directory.Exists(Language.Folder(dir))||Directory.Exists(Path.Combine(dir,"koKR")))yield return dir;
      }
    }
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
  KoreanMedia korean;
  readonly Dictionary<Language.Item,string> beforeKorean=new Dictionary<Language.Item,string>();
  readonly Dictionary<Language.Item,string> beforeStamp=new Dictionary<Language.Item,string>();
  static string CompleteFileHash(string path){
    using(var s=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,1<<20,FileOptions.SequentialScan))
      return ServerFiles.Hash(s);
  }
  bool approvedRepair;
  internal int KoreanDownloads { get{return korean==null?0:korean.Count;} }
  internal long KoreanTransfer {get{return korean==null?0:korean.Remaining;}}
  internal int KoreanReplacements {get{return beforeKorean.Count;}}
  internal int KoreanCustom {get{return beforeKorean.Count(p=>p.Value!=p.Key.OldCache);}}
  internal void ApproveClientRepair(){
    if(!clientSettings||CheckOnly)throw new InvalidOperationException("게임 설정에서 변경 내용을 먼저 확인하세요.");
    approvedRepair=true;
  }
  internal string KoreanSummary {
    get{
      var lines=new List<string>();
      if(KoreanDownloads>0)lines.Add("다운로드 "+KoreanDownloads+"개  ·  약 "+KoreanMedia.Amount(KoreanTransfer));
      if(needed.Count>KoreanDownloads)lines.Add("보유 자료 "+(needed.Count-KoreanDownloads)+"개 사용");
      if(KoreanReplacements>0)lines.Add("기존 파일 "+KoreanReplacements+"개 백업 후 교체");
      return string.Join("  /  ",lines);
    }
  }
  void PlanKorean(string parent,IList<Language.Item> items,string target){
    if(korean!=null)return;
    korean=new KoreanMedia(parent,Work);
    if(!string.IsNullOrEmpty(KoSource)){
      string explicitDir=Language.Supplement(KoSource,target);
      if(explicitDir==null||ServerFiles.SamePath(explicitDir,target))
        throw new InvalidDataException(Language.Missing(KoSource,target));
      korean.Local(explicitDir,items,CheckOnly);
      if(!items.All(korean.Has))throw new InvalidDataException("선택한 폴더에서 필요한 한국어 자료를 검증하지 못했습니다. 다른 폴더를 선택하세요.");
      return;
    }
    korean.Reuse(items);
    if(!items.All(korean.Has)&&(!CheckOnly||clientSettings)){
      Work.Send("이 PC에서 빌드 18414용 한국어 자료를 찾습니다.",-1);
      foreach(string folder in KoreanLocations().Distinct(StringComparer.OrdinalIgnoreCase)){
        Work.Check();
        foreach(var dir in new[]{Language.Folder(folder),Path.Combine(folder,"koKR"),folder}){
          if(ServerFiles.SamePath(dir,target)||!Directory.Exists(dir))continue;
          if(dir==folder&&!string.Equals(Path.GetFileName(dir),"koKR",SafeFiles.Ci))continue;
          try{korean.Local(dir,items,CheckOnly);}
          catch(InvalidDataException){}catch(IOException){}catch(UnauthorizedAccessException){}
          if(items.All(korean.Has))return;
        }
      }
    }
    korean.Plan(items);
  }
  // Do this before extracting the large ZIP: a CDN outage should never
  // require the user to wait through an extraction just to retry the download.
  internal void PreloadKorean(string parent){
    Client=parent;
    PlanKorean(parent,Language.Items,null);
    korean.Prepare();
  }
  void InspectKorean(){
    string dir=Language.Folder(Client);
    SafeFiles.NoLinks(Client,dir);
    int index=0;
    foreach(var item in Language.Items){
      Work.Check();
      Work.Send("한국어 게임 자료 확인    "+(++index)+" / "+Language.Items.Length,100*index/Language.Items.Length);
      string file=Path.Combine(dir,item.Name);
      SafeFiles.NoLinks(Client,file);
      try{
        bool valid=autoProfile&&!CheckOnly?Language.ProfileMatch(dir,item,cachedProfile):Language.Matches(dir,item,CheckOnly);
        if(valid)continue;
        if(File.Exists(file)){
          string stamp=Language.Stamp(file);
          string current=CompleteFileHash(file);
          if(stamp==null||Language.Stamp(file)!=stamp)throw new IOException("한국어 파일이 변경되었습니다.");
          beforeStamp[item]=stamp;
          if(!clientSettings&&current!=item.OldCache)
            throw new InvalidDataException("기존 한국어 자료 중 확인되지 않은 파일이 있습니다. 원본을 유지했습니다.\n간편 설치 → 게임 설정에서 복구 내용을 확인하고 ‘연결 저장’을 누르세요.\n"+item.Name);
          beforeKorean[item]=current;
        }
        needed.Add(item);
      }
      catch(IOException){throw new IOException(item.Name+" 자료가 사용 중이거나 변경되었습니다. 게임을 종료하고 점검을 다시 눌러 주세요.");}
    }
    if(needed.Count==0){Checked.Add("한국어 게임 자료 24개 검증");return;}
    PlanKorean(Client,needed,dir);
    Change("한국어 화면과 음성  ·  "+KoreanSummary,false);
    if(KoreanCustom>0)Change("원본과 다른 한국어 파일 복구  ·  "+string.Join(", ",beforeKorean.Where(p=>p.Value!=p.Key.OldCache).Select(p=>p.Key.Name)),false);
  }
  void PrepareKorean(){
    if(needed.Count==0)return;
    if(KoreanCustom>0&&!approvedRepair)throw new InvalidOperationException("수정된 한국어 자료는 복구 확인 후 적용할 수 있습니다.");
    long files=needed.Sum(i=>i.WithMap);
    long originals=beforeKorean.Keys.Sum(i=>new FileInfo(Path.Combine(Language.Folder(Client),i.Name)).Length);
    bool same=Path.GetPathRoot(Client).Equals(Path.GetPathRoot(Root),SafeFiles.Ci);
    if(InstallSpace.Available(Client)<checked(files+KoreanTransfer+SafeFiles.Reserve+(same?originals:0)))
      throw new IOException("한국어 자료와 백업을 저장할 여유 공간이 부족합니다. 공간을 확보한 뒤 다시 시도하세요.");
    if(!same&&originals>0&&InstallSpace.Available(Root)<originals+SafeFiles.Reserve)
      throw new IOException("서버 드라이브에 한국어 파일을 백업할 여유 공간이 부족합니다.");
    korean.Prepare();
    foreach(var item in needed){
      Work.Check();Work.Send("보유한 한국어 파일 확인  ·  "+item.Name,-1);
      string src=korean.PathFor(item);
      SafeFiles.NoLinks(Path.GetPathRoot(src),src);
      if(!korean.Unchanged(item)||NeedsServer&&!Language.Verify(src,item,false))
        throw new InvalidDataException(item.Name+" 한글 자료가 변경되었습니다. 재점검 후 다시 적용하세요.");
    }
  }
  void CheckKoreanTarget(Language.Item item,string file,bool beforeCommit=false){
    SafeFiles.NoLinks(Client,file);
    string prior;
    if(beforeKorean.TryGetValue(item,out prior)){
      if((prior==item.OldCache||approvedRepair)&&Language.Stamp(file)==beforeStamp[item]&&
         (!beforeCommit||CompleteFileHash(file)==prior))return;
    }else if(!File.Exists(file)&&!Directory.Exists(file))return;
    throw new IOException("확인 후 한국어 파일이 변경되었습니다. 원본을 유지했습니다. 다시 확인하세요.\n"+item.Name);
  }
  // Save every original before replacing the first one. A failed verification
  // can then restore just this operation's writes, without touching later edits.
  void WriteKoreanProfile(){
    string dir=Language.Folder(Client);
    string changed=Wtf(originalWtf);
    foreach(var item in needed){
      string file=SafeFiles.Under(dir,item.Name);
      CheckKoreanTarget(item,file);
      if(beforeKorean.ContainsKey(item)){
        Backup.Save(file);
        if(CompleteFileHash(OriginalKorean(item))!=beforeKorean[item])
          throw new IOException("한글 자료 백업 확인 실패  ·  "+item.Name);
      }
    }
    var saved=new List<Language.Item>();
    bool wroteConfig=false;
    try{
      foreach(var item in needed){
        string file=SafeFiles.Under(dir,item.Name);
        string temp=file+"."+Guid.NewGuid().ToString("N").Substring(0,6)+".tmp";
        try{
          StageName("한국어 게임 자료  ·  "+item.Name);
          string src=korean.PathFor(item);
          SafeFiles.NoLinks(Path.GetPathRoot(src),src);
          CheckKoreanTarget(item,file);
          Directory.CreateDirectory(dir);
          using(var copy=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,1<<20,FileOptions.SequentialScan)){
            if(!Language.Verify(src,item,false,copy))throw new IOException("복사 확인 실패  ·  "+item.Name);
            copy.Flush(true);
          }
          CheckKoreanTarget(item,file,true);
          Backup.Commit(temp,file);saved.Add(item);
          if(!Language.ProfileMatch(dir,item,false))
            throw new IOException("설치된 한글 자료를 확인할 수 없습니다. "+item.Name);
        }finally{if(File.Exists(temp))File.Delete(temp);}
      }
      if(On.Contains("locale")&&(!Language.Installed(Client)||
           autoProfile&&Language.Items.Any(item=>!Language.ProfileMatch(dir,item,true))))
        throw new IOException("한국어 화면과 음성 파일을 확인하지 못했습니다. 언어 설정을 유지합니다.");
      if(originalWtf!=WorldOptions.Read(ConfigFile))
        throw new IOException("자료 확인 중 Config.wtf가 바뀌었습니다. 게임을 종료하고 다시 확인하세요.");
      if(changed!=originalWtf){
        if(Language.Running(Client))throw new IOException("게임이 열렸습니다. 게임 종료 후 다시 적용하세요.");
        Backup.Replace(ConfigFile,WorldOptions.Bytes(ConfigFile,changed));wroteConfig=true;
      }
      if(WorldOptions.Read(ConfigFile)!=changed||Wtf(changed)!=changed)
        throw new IOException("Config.wtf의 저장 결과를 확인하세요.");
    }catch(Exception ex){
      bool failed=false;
      if(wroteConfig){
        try{
          SafeFiles.NoLinks(Client,ConfigFile);
          if(WorldOptions.Read(ConfigFile)!=changed)failed=true;
          else{
            var old=SafeFiles.Under(Backup.Where,@"Client\WTF\Config.wtf");
            if(File.Exists(old))SafeFiles.Atomic(ConfigFile,File.ReadAllBytes(old));
            else File.Delete(ConfigFile);
          }
        }catch{failed=true;}
      }
      saved.Reverse();
      foreach(var item in saved){
        string file=SafeFiles.Under(dir,item.Name),temp=file+"."+Guid.NewGuid().ToString("N").Substring(0,6)+".bak";
        try{
          SafeFiles.NoLinks(Client,file);
          if(!Language.Verify(file,item,false)){failed=true;continue;}
          if(beforeKorean.ContainsKey(item)){
            File.Copy(OriginalKorean(item),temp,false);
            if(CompleteFileHash(temp)!=beforeKorean[item]){failed=true;continue;}
            File.Replace(temp,file,null);
          }else File.Delete(file);
        }catch{failed=true;}
        finally{try{if(File.Exists(temp))File.Delete(temp);}catch{failed=true;}}
      }
      if(failed)throw new IOException(ex.Message+"\n한국어 파일을 모두 복구하지 못했습니다. 백업을 확인하세요.\n"+Backup.Where,ex);
      throw;
    }
  }
  string OriginalKorean(Language.Item item){
    return SafeFiles.Under(Backup.Where,@"Client\Data\koKR\"+item.Name);
  }
  void InspectProfile(){
    int port=StandaloneGame?3724:Rt.Auth.Port;
    bool local=On.Contains("local");
    if(local){
      if(!StandaloneGame&&Rt.Problem!=null)throw new IOException("서버 로그인 설정을 확인할 수 없습니다. "+Rt.Problem);
      var old=GameConnection.Parse(originalWtf);
      if(old.Conflicting)throw new InvalidDataException("Config.wtf의 접속 주소가 여러 개이거나 형식이 잘못되었습니다. 원본을 유지했습니다.");
      string proposed=Language.Config(originalWtf,false,true,port);
      if(!GameConnection.Parse(proposed).Local(port))
        throw GameConnection.Parse(proposed).MarkRouteFault(new InvalidDataException("다른 서버의 접속 설정이 있어 이 PC로 연결할 수 없습니다. 기존 파일을 유지했습니다. 다른 게임 폴더를 선택하거나 원래 설정을 확인하세요."),port);
    }
    bool installed=Language.Installed(Client);
    KoreanSettingsPending=Language.Config(originalWtf,true,false,port)!=originalWtf;
    // Cache only unchanged files checked during this process. New sources,
    // configuration changes, and normal installation always verify full bytes.
    cachedProfile=quickProfile&&installed&&!KoreanSettingsPending&&Language.Config(originalWtf,false,local,port)==originalWtf;
    On.Add("locale");
  }
  internal static string ConnectGame(string root,string file,WorkReport w,bool remember,int expectedPort){
    return LinkProfile(root,file,w,remember,expectedPort,null,null);
  }
  internal static string LinkProfile(string root,string file,WorkReport w,bool remember,int expectedPort,Func<string,bool> accept,Action committing){
    if(InstallState.CheckGameFiles(file,false)!=Present.Yes)throw new IOException("빌드 18414 실행 파일과 게임 공통 자료를 확인하세요.");
    var job=new Core(w){Root=root,ClientExe=file};
    job.ClientDefaults(remember,true);
    job.Inspect();w.Check();
    if(expectedPort!=0&&job.Rt.Auth.Port!=expectedPort)throw new IOException("서버의 로그인 포트가 변경되었습니다. 다시 확인하세요.");
    if(job.NeedsChanges){
      if((job.KoreanDownloads>0||job.KoreanReplacements>0)&&accept!=null&&
         !accept("한국어 화면과 음성을 설치합니다.\n"+job.KoreanSummary+"\n\n설치하시겠습니까?"))throw new OperationCanceledException();
      job.Prepare();w.Check();
      if(committing!=null)committing();
      w.Check();job.Commit();
    }
    var verified=GameConnection.Read(file);
    if(!verified.Local(job.Rt.Auth.Port))throw verified.MarkRouteFault(new IOException("게임의 로컬 접속 주소를 확인하지 못했습니다."),job.Rt.Auth.Port);
    if(remember){
      string saved=ServerFiles.Value(ServerFiles.Settings(job.Ini),"client","");
      if(string.IsNullOrEmpty(saved)||!ServerFiles.SamePath(Path.Combine(root,saved),file))throw new IOException("저장된 게임 위치를 확인하세요.");
    }
    string current=WorldOptions.Read(job.ConfigFile);
    if(InstallState.CheckGame(file)!=Present.Yes||!Language.Installed(job.Client)||Language.Config(current,true,true,job.Rt.Auth.Port)!=current)
      throw new IOException("한국어와 로컬 접속 설정을 다시 확인하세요.");
    return null;
  }
}
