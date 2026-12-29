using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

partial class Core {
  internal readonly Dictionary<string,string> Options=new Dictionary<string,string>();
  internal readonly List<string> Todo=new List<string>(), Skips=new List<string>(), Checked=new List<string>();
  internal readonly WorkReport Work;
  internal string PublishRoot,PublishClient;
  internal bool StandaloneGame,PreserveEnabledAI,KeepWorldPreferences,FirstDefaultAI;
  internal bool HasFullBackup,ModelVerified,InCommit,KoreanHeadings=true;
  internal bool NeedsServer,NeedsDb,NeedsClient,NeedsWorld,NeedsModel,WillStart,CheckOnly;
  internal bool NeedsChanges {get{return NeedsServer||NeedsClient;}}
  internal string WorldPath,ClientExe,KoSource,ModelPath;
  internal Snapshot Backup;
  internal ServerRuntime Rt;
  internal Action<string> Journal=delegate{};
  internal string LastStep="";
  internal string ConfigFile {get{return Path.Combine(Client,@"WTF\Config.wtf");}}
  internal string Ini {get{return Path.Combine(Root,"launcher.ini");}}
  string setupWorld,setupAuth,originalWtf,originalIni;
  byte[] worldBytes;
  // A fresh installation checks the companion before the large download.
  // Reuse that in-memory result, then recheck its digest immediately before saving.
  internal void VerifiedCompanion(byte[] bytes){
    if(PublishRoot==null||bytes==null||ServerFiles.Hash(new MemoryStream(bytes))!=ServerFiles.PatchedHash)
      throw new InvalidDataException("서버 설치용 월드 파일을 확인하지 못했습니다.");
    worldBytes=bytes;
  }
  string modelPrepared;
  readonly List<Language.Item> needed=new List<Language.Item>();
  int sqlId;
  DateTime sqlStart;
  bool sqlStarted,InspectionFinished,saveGamePath;
  internal bool ServerSelected {get{return On.Overlaps(new[]{"world","ko","names","guild","botfix","zones","ah","ai"})||Options.Count>0;}}
  internal bool ClientSelected {get{return On.Overlaps(new[]{"local","locale","remember"})||On.Overlaps(E81Channel.AddonIds);}}
  internal bool Includes(Step s) {
    if(s.Id=="updates")return On.Contains("ko")&&Releases.ContainsKey("ko")&&Releases["ko"].Migrations.Any();
    if(s.Id=="conf")return On.Overlaps(new[]{"ko","ai","ah"})||Options.Count>0;
    return On.Contains(s.Part);
  }
  internal Core() : this(new WorkReport()) {}
  internal Core(WorkReport progress) {
    Work=progress;
    Say=s=>{LastStep=s;Work.Send(s,-1);Journal(s);};
    Pct=p=>Work.Send(LastStep,p);
  }
  void StageName(string text) {LastStep=text;Work.Send(text,-1);Journal(text);}
  void VerifySql() {
    Rt.Poll();
    if(!Rt.Sql.Ready || Rt.Conflict || Rt.Sql.Pid!=sqlId || Rt.Sql.Since!=sqlStart || Rt.Sql.Port.ToString()!=P)
      throw new InvalidOperationException("선택한 서버의 MySQL 연결이 변경되었습니다. 작업을 중단했습니다.");
    if(InCommit && (!Rt.Auth.Off||!Rt.World.Off))throw new InvalidOperationException("다른 서버가 시작되어 DB 쓰기를 중단했습니다.");
  }
  void ReadSelectedDatabase(){
    ReadConf();
    if(PublishRoot!=null)P=Rt.DbInfo[1];
  }
  void UseDb() {
    ReadSelectedDatabase();
    Rt.Poll();
    if(!Rt.Sql.Ready)throw new IOException("로컬 DB가 준비되지 않았습니다.");
    sqlId=Rt.Sql.Pid;sqlStart=Rt.Sql.Since;
    // MySQL for Windows reports this value in the filesystem code page even over a UTF-8 connection.
    string hex=Q("SELECT HEX(@@datadir)");
    if(!MatchesData(hex,Path.Combine(Rt.Db,@"mysql\data")))
      throw new IOException("이 설치의 DB 폴더를 확인할 수 없습니다. DB 연결과 경로를 확인하세요.");
  }
  internal static bool MatchesData(string hex,string path){
    if(string.IsNullOrEmpty(hex) || hex.Length%2!=0 || hex.Length>32768 ||
       !System.Text.RegularExpressions.Regex.IsMatch(hex,@"^[0-9A-Fa-f]+$"))return false;
    byte[] raw=new byte[hex.Length/2];
    for(int i=0;i<raw.Length;i++)raw[i]=Convert.ToByte(hex.Substring(i*2,2),16);
    foreach(var enc in new[]{Encoding.Default,Encoding.UTF8,Encoding.GetEncoding(949)}){
      try{
        string n=enc.GetString(raw);
        if(n.Contains("\uFFFD")||!enc.GetBytes(n).SequenceEqual(raw)||!Path.IsPathRooted(n))continue;
        if(ServerFiles.SamePath(SafeFiles.Full(n),SafeFiles.Full(path)))return true;
      }catch(ArgumentException){}catch(NotSupportedException){}
    }
    return false;
  }
  void EnsureOffline(bool sqlToo) {
    Rt.Poll();
    if(!Rt.Auth.Off||!Rt.World.Off||Rt.Conflict||sqlToo&&!Rt.Sql.Off)
      throw new InvalidOperationException("서버가 완전히 종료되지 않았습니다. 파일을 변경하지 않고 현재 단계를 중단합니다.");
  }
  void StartDb() {
    EnsureOffline(true);
    StageName("서버 자료를 확인하기 위해 이 폴더의 MySQL을 시작합니다.");
    using(var p=Rt.Start(Rt.Sql)) {
      var start=Stopwatch.StartNew();
      sqlId=p.Id;sqlStart=p.StartTime;sqlStarted=true;
      while(start.Elapsed.TotalSeconds<120){
        Rt.Poll();
        if(p.HasExited||Rt.Conflict)throw new IOException("MySQL 시작 실패. 서버 로그의 DB 기록을 확인하세요.");
        if(Rt.Sql.Ready&&Rt.Sql.Pid==p.Id&&Rt.Sql.Since==sqlStart){UseDb();return;}
        Thread.Sleep(300);
      }
      throw new IOException("MySQL이 준비되지 않았습니다. DB 기록을 확인하세요.");
    }
  }
  void EndDb() {
    if(!sqlStarted)return;
    EnsureOffline(false);
    if(Rt.Sql.Off){sqlStarted=false;return;}
    if(!Rt.Sql.Ready||Rt.Sql.Pid!=sqlId||Rt.Sql.Since!=sqlStart)throw new IOException("MySQL 상태가 바뀌어서 종료하지 않았습니다.");
    StageName("DB 저장을 마치고 점검용 MySQL을 종료합니다.");
    var psi=Rt.MySqlCommand(true);
    if(!Rt.World.Off||!Rt.Auth.Off||Rt.Sql.Pid!=sqlId||Rt.Sql.Since!=sqlStart)throw new IOException("다른 서버가 시작되어 MySQL을 유지했습니다.");
    using(var child=Process.Start(psi)){
      child.BeginErrorReadLine();
      if(!child.WaitForExit(95000)||child.ExitCode!=0)throw new IOException("MySQL 종료를 확인하지 못했습니다.");
    }
    for(int i=0;i<100;i++){
      Rt.Poll();if(Rt.Sql.Off){sqlStarted=false;return;}
      Thread.Sleep(160);
    }
    throw new IOException("DB가 종료되지 않았습니다.");
  }
  bool Pending(Step s) {
    try {
      if(reapply.Contains(s.Id)&&!processed.Contains(s.Id))return true;
      if(!Done(s))return true;
      if(!Checked.Contains(s.Name))Checked.Add(s.Name);
      return false;
    }catch(Skip sk){
      skipped.Add(s.Part);
      string reason=s.Name+"  ·  "+sk.Message;
      if(!Skips.Contains(reason))Skips.Add(reason);
      return false;
    }
  }
  void Change(string text,bool server) {
    if(!Todo.Contains(text))Todo.Add(text);
    if(server)NeedsServer=true;else NeedsClient=true;
  }
  void CheckWorld() {
    if(Rt.WorldProblem==null){Checked.Add("월드 종료 수정본 r1"); return;}
    if(File.Exists(Rt.World.PathName)) {
      if(ServerFiles.Hash(Rt.World.PathName)!=ServerFiles.BeforeShutdownFix)
        throw new InvalidDataException("설치된 worldserver_patched.exe가 지원 버전과 다릅니다. 자동 교체하지 않습니다. 기존 파일을 별도 보관한 후 8.1 원본을 선택하세요.");
      WorldPath=Rt.World.PathName;
    }else if(string.IsNullOrWhiteSpace(WorldPath))WorldPath=Discovery.WorldSource(Root);
    if(worldBytes==null&&!File.Exists(WorldPath))throw new FileNotFoundException("월드 파일이 필요합니다. '간편 설치'에서 worldserver_patched.7z를 선택하세요.");
    NeedsWorld=true; Change("종료 충돌 수정본 r1  ·  "+ServerFiles.World,true);
  }
  internal void Inspect() {
    Work.Check();
    if(StandaloneGame){
      if(PublishClient==null||WillStart||ServerSelected||On.Contains("remember"))
        throw new InvalidOperationException("단독 게임 설치에서는 서버를 변경하지 않습니다.");
    }else if(!Discovery.IsServer(Root))throw new IOException("MOPPREMIUM 폴더와 버전을 확인하세요.");
    Root=SafeFiles.Full(Root);
    if(ServerSelected||WillStart)Snapshot.CheckInterrupted(Root);
    if(!StandaloneGame){Rt=new ServerRuntime(Root,PublishRoot!=null);Rt.Poll();}
    if(!ServerSelected&&!ClientSelected&&!WillStart)throw new InvalidOperationException("적용할 항목을 하나 이상 선택하세요.");
    if(ClientSelected) {
      if(!Discovery.ValidExe(ClientExe))throw new InvalidDataException("간편 설치의 ‘게임 받기’에서 빌드 18414의 게임 폴더를 먼저 선택하세요.");
      Client=Path.GetDirectoryName(ClientExe);
      if(!CheckOnly && Language.Running(Client))throw new IOException("게임이 열려 있습니다. 게임을 종료하고 적용하거나 게임 연결과 애드온을 끄고 서버만 선택하세요. 점검은 게임을 켠 채로 할 수 있습니다.");
    }
    FetchReleases();
    Backup=new Snapshot(Root,Client){PublishedRoot=PublishRoot,PublishedClient=PublishClient};
    SafeFiles.NoLinks(Root,Backup.Where);
    if(ServerSelected||WillStart){
      ServerFiles.RequireBase(Root,Rt.WorldProblem!=null&&!File.Exists(Rt.World.PathName));
      if(Rt.Conflict||Rt.Problem!=null)throw new InvalidOperationException(Rt.Issue);
      if(Rt.All.Any(x=>x.State==ServiceState.Starting))throw new InvalidOperationException("서버 시작을 마친 뒤 다시 시도하세요.");
      setupWorld=WorldOptions.Read(Rt.WorldConf); setupAuth=WorldOptions.Read(Rt.AuthConf);
      KeepWorldPreferences=PublishRoot==null&&!WorldOptions.IsStock("worldserver",setupWorld)&&
        (File.Exists(E81Feed.Local(Root,"ko.installed"))||Rt.Get("DBC.Locale")=="1");
      if(On.Contains("ko"))ServerDbc.Target(Root,"AreaTable.dbc");
      foreach(string path in new[]{Rt.WorldConf,Rt.AuthConf,Rt.World.PathName}) SafeFiles.NoLinks(Root,path);
      CheckWorld();
      if(On.Contains("ai")) {
        if(FirstDefaultAI&&(!WorldOptions.IsStock("worldserver",setupWorld)||Receipt(Root)!=null||Rt.Get(Kanana.Flag)!="0"))
          throw new IOException("초기 설치 이후 AI 설정이 변경되었습니다. 월드 설정에서 대화 옵션을 확인하세요.");
        if(PreserveEnabledAI&&(Rt.Get(Kanana.Flag)!="1"||ServerFiles.Value(ServerFiles.Settings(Rt.WorldConf),Kanana.Flag,"")!="1"))
          throw new IOException("AI 대화가 꺼졌거나 설정을 확인할 수 없습니다. 다시 확인하세요.");
        NeedsModel=!Kanana.Valid(Kanana.Target(Root),Work);
        if(NeedsModel) {
          if(!string.IsNullOrEmpty(ModelPath)&&ServerFiles.SamePath(ModelPath,Kanana.Target(Root)))ModelPath=null;
          Change(string.IsNullOrWhiteSpace(ModelPath)?"KANANA Q4_K_M  ·  약 1.5 GB 다운로드 또는 이어받기":"KANANA Q4_K_M  ·  보유 파일 설치",true);
        } else Checked.Add("KANANA  ·  SHA-256 확인");
        // Allow a preview only. Nothing is persisted before the verified model has been placed.
        ModelVerified=true;
      }
      bool dbSet=false;
      foreach(var step in Steps.Where(s=>s.Server&&Includes(s))) {
        Work.Check(); Work.Send(step.Name+"  ·  현재 상태 확인",-1);
        if(step.Files!=null) {
          if(!dbSet) {
            ReadSelectedDatabase();
            if(Rt.Sql.Ready) UseDb();
            dbSet=true;
          }
          if(!Rt.Sql.Ready) {
            NeedsDb=true;Change("MySQL을 잠시 켜서 선택한 번역과 봇 자료 확인",true);continue;
          }
          if(Pending(step)){ NeedsDb=true;Change(step.Name,true); }
        }else if(Pending(step))Change(step.Id=="conf"?"월드 설정 파일  ·  선택한 항목만 반영":step.Name,true);
      }
      if(NeedsServer && !Rt.World.Off && !Rt.World.Ready)throw new InvalidOperationException("월드 서버가 준비된 후 다시 진행하세요.");
    }
    if(ClientSelected)InspectClient();
    InspectionFinished=true;Work.Send("점검 완료",100);
  }
  void InspectClient() {
    originalIni=WorldOptions.Read(Ini);
    SafeFiles.NoLinks(Client,ConfigFile);
    originalWtf=WorldOptions.Read(ConfigFile);
    if(autoProfile)InspectProfile();
    if(On.Contains("remember")){
      string saved=File.Exists(Ini)?ServerFiles.Value(ServerFiles.Settings(Ini),"client",""):"";
      saveGamePath=string.IsNullOrEmpty(saved)||!ServerFiles.SamePath(Path.Combine(Root,saved),ClientExe);
      if(saveGamePath)Change("게임 실행 파일 경로 저장",false);
    }
    if(On.Contains("locale")){
      string dir=Language.Folder(Client);
      SafeFiles.NoLinks(Client,dir);
      int i=0;
      foreach(var item in Language.Items){
        Work.Check();
        Work.Send("한국어 게임 자료 확인    "+(++i)+" / "+Language.Items.Length,100*i/Language.Items.Length);
        SafeFiles.NoLinks(Client,Path.Combine(dir,item.Name));
        try{
          bool valid=autoProfile&&!CheckOnly?Language.ProfileMatch(dir,item,cachedProfile):Language.Matches(dir,item,CheckOnly);
          if(!valid)needed.Add(item);
        }
        catch(IOException){throw new IOException(item.Name+" 자료가 사용 중이거나 변경되었습니다. 게임을 종료하고 점검을 다시 눌러 주세요.");}
      }
      if(needed.Count>0){
        if(autoProfile&&needed.Any(item=>File.Exists(Path.Combine(dir,item.Name))))
          throw new InvalidDataException("기존 한국어 자료 중 배포본과 다른 파일이 있습니다. 원본을 유지했습니다. 게임 설정에서 한글 자료를 선택해 복구하세요.");
        var src=Language.Supplement(KoSource,dir);
        if(src==null||ServerFiles.SamePath(src,dir)||needed.Any(item=>!Language.CorrectSize(src,item)))
          throw new InvalidDataException("한국어 게임 자료 "+needed.Count+"개가 더 필요합니다.\n"+
            string.Join("\n",needed.Take(3).Select(entry=>"  ·  "+entry.Name))+
            "\n\n‘간편 설치 → 게임 설정 → 한글 자료 찾기’에서 다른 한글판을 찾거나 Data\\koKR를 선택하세요.\n한글 자료가 없다면 ‘한국어로 실행’을 끄고 영문판으로 이용하세요.");
        KoSource=src; Change("한국어 게임 자료 "+needed.Count+"개를 보유 폴더에서 복사",false);
      }else Checked.Add("한국어 게임 자료 24개");
    }
    string proposed=Wtf(originalWtf);
    if(proposed!=originalWtf)Change("Config.wtf  ·  "+(On.Contains("locale")?"한국어 ":"")+(On.Contains("local")?"로컬 주소":"")+
      (On.Contains("local")&&GameConnection.Parse(originalWtf).VendorPortal?"  ·  SF portal 제거":""),false);
    if(On.Contains("local")&&GameConnection.Parse(proposed).OtherPortal)
      Skips.Add("다른 portal 설정을 유지했습니다. 로컬 접속 여부는 게임 설정에서 확인하세요.");
    foreach(var s in Steps.Where(x=>!x.Server&&Includes(x)))if(Pending(s))Change(s.Name+" 애드온",false);
    if(NeedsClient && !CheckOnly && Language.Running(Client))throw new IOException("게임을 먼저 종료한 뒤 클라이언트에 적용하세요.");
  }
  string Wtf(string original) {return Language.Config(original,On.Contains("locale"),On.Contains("local"),StandaloneGame?3724:Rt.Auth.Port);}
  internal void Prepare() {
    if(CheckOnly)throw new InvalidOperationException("점검 전용 작업입니다.");
    Work.Check();
    if(NeedsWorld){
      StageName("월드 종료 수정본과 원본 버전을 확인합니다.");
      if(worldBytes==null)worldBytes=Install.World(WorldPath,Root,Work);
    }
    if(NeedsModel)modelPrepared=Kanana.Prepare(Root,ModelPath,Work);
    if(needed.Count>0) {
      SafeFiles.Space(Client,needed.Sum(i=>i.Size));
      foreach(var i in needed){
        Work.Check();
        Work.Send("보유한 한국어 파일 확인  ·  "+i.Name,-1);
        if(ServerFiles.Hash(Path.Combine(KoSource,i.Name))!=i.Hash)throw new InvalidDataException(i.Name+" 한글 자료 확인값이 다릅니다.");
      }
    }
    Work.Check();
    if(NeedsDb) {
      long estimate=0;
      foreach(var path in SafeFiles.Walk(Path.Combine(Rt.Db,@"mysql\data"))){
        var f=new FileInfo(path); if(f.Exists)estimate+=f.Length;
      }
      bool protect=Includes(Steps.First(x=>x.Id=="updates"))&&Releases["ko"].FixCount>0;
      SafeFiles.Space(Root,protect?checked(estimate*2):estimate);
    }
  }
  void WriteClient(){
    if(!NeedsClient)return;
    if(!Discovery.ValidExe(ClientExe)||Language.Running(Client))throw new InvalidOperationException("클라이언트 실행 상태가 변경되었습니다.");
    SafeFiles.NoLinks(Client,ConfigFile);
    if(autoProfile&&!StandaloneGame){
      int port=Rt.Auth.Port;
      Rt.Reload(true);
      if(Rt.Problem!=null||Rt.Auth.Port!=port)throw new IOException("로그인 주소가 변경되었습니다. 다시 확인하세요.");
    }
    if(originalWtf!=WorldOptions.Read(ConfigFile)||originalIni!=WorldOptions.Read(Ini))throw new IOException("클라이언트 설정이 변경되었습니다. 다시 확인하세요.");
    foreach(var item in needed) {
      string file=SafeFiles.Under(Language.Folder(Client),item.Name);
      SafeFiles.NoLinks(Client,file);
      Directory.CreateDirectory(Path.GetDirectoryName(file));
      string temp=file+"."+Guid.NewGuid().ToString("N").Substring(0,6)+".tmp";
      try {
        StageName("한국어 게임 자료  ·  "+item.Name);
        File.Copy(Path.Combine(KoSource,item.Name),temp,false);
        if(ServerFiles.Hash(temp)!=item.Hash)throw new IOException("복사 확인 실패  ·  "+item.Name);
        Backup.Commit(temp,file);
        if(autoProfile&&!Language.ProfileMatch(Language.Folder(Client),item,false))
          throw new IOException("설치된 한글 자료를 확인할 수 없습니다. "+item.Name);
      }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    if(On.Contains("locale")&&!Language.Installed(Client))throw new IOException("한글 게임 데이터가 완전하지 않아 언어 설정을 유지했습니다.");
    string changed=Wtf(originalWtf);
    if(changed!=originalWtf)Backup.Replace(ConfigFile,WorldOptions.Bytes(ConfigFile,changed));
    if(WorldOptions.Read(ConfigFile)!=changed || Wtf(changed)!=changed)
      throw new IOException("Config.wtf의 저장 결과를 확인하세요.");
    foreach(var s in Steps.Where(x=>!x.Server&&Includes(x)))if(Pending(s)) {
      StageName(s.Name+" 애드온 설치");
      Apply(s);
      if(!Done(s))throw new IOException(s.Name+" 애드온을 다시 확인하세요.");
    }
    if(saveGamePath){
      Backup.Save(Ini);
      ServerFiles.SaveIni(Ini,ClientExe);
    }
  }
  void WriteServer(){
    EnsureOffline(true);
    if(setupWorld!=WorldOptions.Read(Rt.WorldConf)||setupAuth!=WorldOptions.Read(Rt.AuthConf))throw new IOException("작업 중 설정이 바뀌었습니다. 다시 점검하세요.");
    if(NeedsWorld){
      if(worldBytes==null || ServerFiles.Hash(new MemoryStream(worldBytes))!=ServerFiles.PatchedHash)throw new InvalidDataException("월드 종료 수정본을 확인하세요.");
      if(File.Exists(Rt.World.PathName)&&ServerFiles.Hash(Rt.World.PathName)!=ServerFiles.BeforeShutdownFix)throw new InvalidDataException("월드 파일이 변경되었습니다.");
      Backup.Replace(Rt.World.PathName,worldBytes);
      StageName("월드 종료 수정본 r1 적용 완료");
    }
    Rt.Reload(true);
    if(Rt.Issue!=null)throw new InvalidDataException(Rt.Issue);
    if(NeedsModel){
      if(modelPrepared==null||!Kanana.Valid(modelPrepared,Work))throw new InvalidDataException("KANANA 모델 검증 실패");
      if(!ServerFiles.SamePath(modelPrepared,Kanana.Target(Root))) Backup.Commit(modelPrepared,Kanana.Target(Root));
      StageName("KANANA 모델 설치와 검증 완료");
    }
    if(On.Contains("ai") && !Kanana.Valid(Kanana.Target(Root),Work))throw new InvalidDataException("KANANA 모델을 확인하지 못해 AI 설정을 유지했습니다.");
    if(NeedsDb) {
      try {
        StartDb();
        var pendingSteps=Steps.Where(s=>s.Files!=null&&Includes(s)&&Pending(s)).ToList();
        if(pendingSteps.Count>0){
          EndDb();
          bool fixes=pendingSteps.Any(x=>x.Id=="updates")&&Releases["ko"].FixCount>0;
          Backup.Cold(Rt,Work,fixes);
          HasFullBackup=true;
          StartDb();
          if(fixes)Backup.BeginFix();
          try{
            foreach(var s in pendingSteps){
              if(!Pending(s))continue;
              VerifySql();
              Apply(s);
              processed.Add(s.Id);
              if(!Done(s))throw new IOException(s.Name+" 결과를 검증하지 못했습니다. 백업과 작업 기록을 확인하세요.");
              Tell(s.Name+" 검증 완료");
            }
            foreach(var s in Steps.Where(x=>x.Files!=null&&Includes(x)&&!skipped.Contains(x.Part)))
              if(!Done(s))throw new IOException("일괄 적용 후 확인 필요  ·  "+s.Name);
          }catch(Exception failure){
            if(!fixes)throw;
            try{
              VerifySql();EndDb();EnsureOffline(true);
              Backup.RestoreBeforeFix(Rt,Work);
              SafeFiles.Atomic(E81Feed.Local(Root,"ko.deferred"),Encoding.ASCII.GetBytes(Releases["ko"].Info.Hash));
            }catch(Exception restore){
              throw new IOException("DB 자동 복구를 확인하지 못했습니다. 백업 폴더를 확인하세요. "+Backup.Where+"\n"+restore.Message+"\n"+failure.Message,restore);
            }
            throw new IOException("DB 수정 전 전체 자료로 복구했습니다. "+failure.Message,failure);
          }
          if(fixes){EndDb();Backup.FinishFix();}
        }
      } finally {EndDb();}
    }
    EnsureOffline(true);
    foreach(var s in Steps.Where(x=>x.Server&&x.Files==null&&Includes(x))) {
      if(!Pending(s))continue;
      StageName(s.Name+" 적용");
      Apply(s);
      if(!Done(s))throw new IOException(s.Name+" 변경 결과를 확인할 수 없습니다.");
    }
    Rt.Reload(true);Rt.Poll();
    if(Rt.Issue!=null)throw new IOException(Rt.Issue);
  }
  internal void Commit() {
    if(CheckOnly||(!StandaloneGame&&Rt==null)||Backup==null||!InspectionFinished)throw new InvalidOperationException("먼저 점검하세요.");
    Work.Check();InCommit=true;
    try {
      if(NeedsServer)WriteServer();
      RememberKo();
      WriteClient();
      if(Backup.Used)Backup.Note("완료    "+DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
      foreach(var sk in Skips)Tell(sk);
      if(NeedsChanges)foreach(string source in Sources)Log(source);
      if(NeedsChanges)Tell("선택한 항목 검증 완료"+(Backup.Used?"  ·  "+Path.GetFileName(Backup.Where):""));
      Work.Send("설치 및 검증 완료",100);
    }catch(Exception x){
      try{if(Backup.Used)Backup.Note("작업 중단    "+x.Message);Log("중단  "+x.Message);}catch{}
      throw;
    }
  }
}
