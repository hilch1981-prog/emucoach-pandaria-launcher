using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

// One path for automatic downloads, the manual archive picker and drag/drop.
sealed class InstallMedia:Studio {
  readonly string root,client;
  readonly bool server;
  readonly Panel options;
  readonly Label target,source,patch,estimate,guide;
  readonly Choice copy,autoMap,keepClient;
  readonly Btn start;
  readonly Button resetSource;
  string parent,archive,world,pickedArchive,pickedWorld;
  internal string Installed;
  internal bool KeptClient {get;private set;}
  internal InstallMedia(bool isServer,string serverRoot,string game,string local,string companion)
    :base(isServer?"판다리아  ·  서버 설치":"판다리아  ·  클라이언트 설치",844,570){
    server=isServer;root=serverRoot;client=game;
    pickedArchive=local;pickedWorld=companion;
    parent=SuggestedParent(server,root,game);
    options=Box(this,32,14,780,467,Design.Canvas);
    L(options,server?"서버 설치":"클라이언트 설치",0,2,248,45,28,Interior.Gold,true);
    L(options,"통합 런처 "+LauncherUpdate.Current,265,5,204,36,14,Design.Sub);
    guide=L(options,"",2,49,774,35,15,Design.Clear);
    var dest=Box(options,0,94,780,105,Design.Card);
    L(dest,"설치할 폴더",19,9,370,35,17,Ui.White,true);
    target=PathLabel(dest,null,"",19,50,741,42);
    Link(dest,"다시 확인",470,12,136,UpdateSources);
    B(dest,"위치 변경","folder",2,618,9,144,40,ChooseParent,14);
    int height=server?143:95;
    var files=Box(options,0,211,780,height,Design.Card);
    L(files,"설치 원본",19,5,168,33,16,Ui.Gold,true);
    if(server)Link(files,"받은 폴더 선택",448,5,163,PickSourceFolder);
    else L(files,"WoWClientRebuilder "+Client18414.ToolVersion+"  ·  1.43 MB  ·  검증 후 실행",166,4,440,35,14,Design.Sub);
    resetSource=Link(files,server?"자동 선택":"ZIP 선택 해제",620,5,142,()=>{pickedArchive=pickedWorld=null;UpdateSources();});
    source=Row(files,43,server?"서버":"게임",server?Package.Server:Package.Client,()=>Choose(false));
    if(server)patch=Row(files,92,"월드",Package.World,()=>Choose(true));
    else {
      var language=Box(options,0,312,780,44,Interior.Well);
      L(language,"한국어판 18414  ·  본체와 한국어 화면·음성, 애드온 3종을 설치합니다. 기존 게임 폴더는 유지합니다.",18,4,745,36,14,Design.Clear);
    }
    estimate=L(Box(options,0,361,780,40,Interior.Well),"",18,0,745,40,14,Design.Clear);
    if(server){
      copy=C(options,"서버 폴더에 런처도 저장","",true,0,406,307,49);
      autoMap=C(options,"맵 스레드 자동  ·  PC 사양과 봇 설정 기준","",true,316,406,464,49);
      Tips.SetToolTip(autoMap,"서버를 켜기 전에 CPU와 봇 설정을 확인합니다. 봇 사용 시 1개로 제한하고 봇 구동값이 0이면 1·2·4개 중 선택합니다. 해제하면 배포 설정을 유지합니다.");
    }else if(DirectInstall.CanKeepClient(root,client)){
      keepClient=C(options,"기존 게임 연결 유지","",true,0,406,277,49);
      string current=Path.GetDirectoryName(client);
      keepClient.AccessibleDescription="해제하면 설치 성공 후 새 게임으로 연결합니다. 기존 게임 폴더는 유지합니다.";
      Tips.SetToolTip(keepClient,"현재 연결된 게임\n"+client+"\n해제하면 설치 성공 후 새 게임으로 연결합니다.");
      var link=L(options,"",289,408,486,44,14,Ui.Quiet);
      Action explain=()=>{
        link.Text=keepClient.Checked?"설치 후에도 기존 게임을 실행합니다.":"설치 성공 후 새 게임을 실행 대상으로 바꿉니다.";
        Tips.SetToolTip(link,keepClient.Checked?current:"기존 게임 폴더는 그대로 남습니다.");
      };
      explain();keepClient.CheckedChanged+=(s,e)=>explain();
    }else L(options,"설치 후 새 게임으로 연결합니다. 서버 로그인 호환 여부는 게임에서 확인하세요.",2,408,768,44,14,Ui.Quiet);
    Activity=Put(this,new ActivityView{Visible=false},32,25,780,434);
    Box(this,32,482,780,1,Design.Line);
    Footer(32,508,465);
    start=B(this,"설치 시작","get",0,524,498,165,51,BeginInstall,16);
    CloseButton=B(this,"닫기","back",3,701,499,111,49,StopOrClose);
    AllowDrop=true;
    DragEnter+=(s,e)=>{if(!Busy&&e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
    DragDrop+=(s,e)=>{
      if(Busy)return;
      try{
        var dropped=(string[])e.Data.GetData(DataFormats.FileDrop);
        if(server&&dropped.Length==1&&Directory.Exists(dropped[0]))SelectSourceFolder(dropped[0]);
        else SelectMedia(dropped);
      }catch(Exception ex){Error(ex);}
    };
    UpdateSources();
    Activated+=(s,e)=>{if(!Busy&&Installed==null)UpdateSources();};
  }
  internal static string SuggestedParent(bool server,string root,string game){
    string basis=root??(Discovery.ValidExe(game)?Path.GetDirectoryName(game):null);
    string dir=basis==null?null:Path.GetDirectoryName(basis);
    if(string.IsNullOrEmpty(dir)){
      var disk=DriveInfo.GetDrives().Where(d=>d.DriveType==DriveType.Fixed&&d.IsReady).OrderByDescending(d=>d.AvailableFreeSpace).FirstOrDefault();
      if(disk==null)throw new IOException("설치할 로컬 디스크를 찾지 못했습니다.");
      dir=Path.Combine(disk.RootDirectory.FullName,"Pandaria");
    }
    string name=server?DirectInstall.ServerName:DirectInstall.ClientName;
    if(Path.Combine(dir,name).Length>(server?DirectInstall.MaxServerPath-10:125))
      dir=Path.Combine(Path.GetPathRoot(dir),"Pandaria");
    for(int n=0;n<100;n++){
      string p=n==0?dir:Path.Combine(dir,"Pandaria"+(n==1?"":"-"+n));
      string path=Path.Combine(p,name);
      if(!Directory.Exists(path)&&!File.Exists(path)&&!File.Exists(p))return p;
    }
    return dir;
  }
  Label Row(Panel box,int y,string text,Package package,Action pick){
    L(box,text,19,y,69,39,14,Design.Sub,true);
    var label=PathLabel(box,null,"",82,y,server?402:524,39);
    if(server){
      var get=Link(box,"직접 받기",490,y+3,121,()=>Browse(ArchiveSource.FilePage(package)));
      get.AccessibleName=package.Name+" 직접 받기";
      Tips.SetToolTip(get,package.Name+" 원본을 브라우저에서 열기 · 자동 받기와 같은 제공처입니다.");
    }
    B(box,server?"파일 선택":"보유 ZIP 사용","folder",3,618,y,144,39,pick,14).AccessibleName=text+" 원본 파일 선택";
    return label;
  }
  void PickSourceFolder(){
    string initial=archive??world;
    string path=Folder("MOPPREMIUM.7z와 worldserver_patched.7z를 받은 폴더를 고르세요.",
      initial==null?Discovery.Downloads:Path.GetDirectoryName(initial));
    if(path!=null)SelectSourceFolder(path);
  }
  void SelectSourceFolder(string folder){
    var pair=ServerMedia.Folder(folder,false);
    if(pair==null)throw new InvalidDataException("이 폴더에 MOPPREMIUM.7z 또는 worldserver_patched.7z가 없습니다.\n이미 설치한 서버는 간편 설치의 ‘폴더 선택’을 이용하세요.");
    if(pair.Server!=null)pickedArchive=pair.Server;
    if(pair.World!=null)pickedWorld=pair.World;
    UpdateSources();
  }
  void SelectMedia(string[] paths){
    if(server){
      var chosen=ServerMedia.Selected(paths,true);
      if(chosen==null)throw new InvalidDataException("MOPPREMIUM.7z 또는 worldserver_patched.7z를 선택하세요.");
      if(chosen.Server!=null)pickedArchive=chosen.Server;
      if(chosen.World!=null)pickedWorld=chosen.World;
    }else{
      if(paths==null||paths.Length!=1||!Package.Client.Size(paths[0]))
        throw new InvalidDataException("게임 ZIP의 크기가 원본과 다릅니다. 다운로드가 끝난 "+Package.Client.Name+"을 선택하세요.\n이미 압축을 풀었다면 간편 설치에서 ‘폴더 선택’을 누르세요.");
      pickedArchive=paths[0];
    }
    UpdateSources();
  }
  void Choose(bool companion){
    if(server){
      string current=companion?world??archive:archive??world;
      using(var pick=new OpenFileDialog{Title="서버 7z 파일을 하나 또는 둘 다 선택하세요",Filter="8.1 서버와 월드 원본|*.7z;worldserver_patched.exe",
        CheckFileExists=true,Multiselect=true,RestoreDirectory=true,
        InitialDirectory=string.IsNullOrEmpty(current)?Discovery.Downloads:Path.GetDirectoryName(current)}){
        if(pick.ShowDialog(this)==DialogResult.OK)SelectMedia(pick.FileNames);
      }
    }else{
      string path=FilePick("게임 원본 선택","게임 압축 파일|*.zip",archive??Discovery.Downloads);
      if(path!=null)SelectMedia(new[]{path});
    }
  }
  void ChooseParent(){
    string p=Folder("새 설치 폴더를 만들 상위 폴더를 선택하세요.",Directory.Exists(parent)?parent:Path.GetDirectoryName(parent));
    if(p==null)return;
    parent=p;UpdateSources();
  }
  void UpdateSources(){
    start.Enabled=false;
    guide.ForeColor=Design.Clear;
    try{RefreshSources();}
    catch(Exception ex){
      if(!(ex is IOException||ex is InvalidDataException||ex is UnauthorizedAccessException||
        ex is ArgumentException||ex is NotSupportedException))throw;
      guide.Text="설치 전에 위치와 원본을 확인하세요. 기존 설치는 ‘폴더 선택’으로 연결할 수 있습니다.";
      estimate.ForeColor=Ui.Red;
      estimate.Text=ex.Message.Split('\n')[0];
      Tips.SetToolTip(estimate,ex.Message);
      Status("설치 위치와 원본 파일을 확인해 주세요.");
    }
  }
  void RefreshSources(){
    var p=server?Package.Server:Package.Client;
    archive=pickedArchive;world=pickedWorld;
    resetSource.Visible=server||archive!=null;
    if(server){
      var media=new ServerMedia{Server=archive,World=world};media.Pair();
      archive=media.Server;world=media.World;
    }
    if(server&&archive==null)archive=ArchiveSource.Local(p,parent,root);
    if(server&&world==null){
      if(archive!=null)world=Discovery.ArchiveIn(Package.World,Path.GetDirectoryName(archive));
      if(world==null)world=ArchiveSource.Local(Package.World,parent,root);
      if(world==null&&root!=null)world=Discovery.WorldSource(root);
    }
    string dest=Path.Combine(parent,server?DirectInstall.ServerName:DirectInstall.ClientName);
    RenderFolder(target,dest,"");
    SetPath(source,archive,server?"자동 다운로드   ·   "+p.Name:"한국어판 직접 설치   ·   빌드 18414");
    if(server)SetPath(patch,world,"자동 다운로드   ·   "+Package.World.Name);
    guide.Text=server?ServerMedia.Guidance(archive,world):archive==null?
      "‘설치 시작’을 누르면 본체부터 한국어판으로 받습니다. 기존 자료는 검증 후 재사용합니다.":
      "보유 ZIP에서 공통 자료만 가져옵니다. 실행 파일과 한국어 자료는 따로 확인해 설치합니다.";
    DirectInstall.CheckFolder(parent,server);
    if(archive!=null&&!p.Size(archive))throw new InvalidDataException(p.Name+" 원본을 다시 선택하거나 ‘자동 선택’을 누르세요.");
    if(server&&world!=null&&!ServerMedia.IsWorld(world))throw new InvalidDataException("월드 원본을 다시 선택하거나 ‘자동 선택’을 누르세요.");
    long bytes=DirectInstall.Remaining(parent,server,archive,world);
    var space=InstallSpace.Inspect(parent,server,bytes);
    string mode=bytes==0?"보유한 원본 사용":"다운로드 "+(bytes>=InstallSpace.Unit?
      (bytes/(double)InstallSpace.Unit).ToString("N1")+" GB":(bytes/1048576d).ToString("N1")+" MB");
    if(!server)mode=archive==null?"한국어판 약 23.4 GB  ·  보유 자료 우선":"보유 ZIP  ·  공통 자료만 재사용";
    estimate.Text=Path.GetPathRoot(parent).TrimEnd(Path.DirectorySeparatorChar)+"   "+space.Summary+"     ·     "+mode;
    Tips.SetToolTip(estimate,estimate.Text+"\nWindows 표시 기준 최소 50 GB. 다운로드와 임시 파일"+
      (server?", DB 백업, 한글 패치, 로컬 AI":", 한국어 자료와 임시 저장 공간")+"에 더 필요하면 큰 값을 적용합니다.");
    estimate.ForeColor=space.Allowed?Design.Clear:Ui.Red;
    start.Enabled=space.Allowed;
    Status(!space.Allowed?"공간을 확보하고 ‘다시 확인’을 누르거나 위치를 바꾸세요.":
      server?"7-Zip이 없어도 압축을 풀고 한글 패치와 로컬 AI를 설치합니다.":"중단 후 같은 위치를 선택하면 이어받습니다.");
    if(!space.Allowed){
      guide.Text="새 설치에는 선택한 드라이브의 여유 공간이 최소 50 GB 필요합니다. 기존 파일은 그대로 둡니다.";
      guide.ForeColor=Ui.Gold;
      MessageLine.ForeColor=Ui.Red;
    }
  }
  async void BeginInstall(){
    if(Busy)return;
    UpdateSources();
    if(!start.Enabled)return;
    var w=new WorkReport();
    options.Visible=start.Visible=false;Activity.Visible=true;
    Activity.Reset((server?"게임 서버와 한글 패치":"한국어 게임과 애드온")+"  ·  런처 "+LauncherUpdate.Current);BeginWork(w,true);
    bool save=copy!=null&&copy.Checked,useAuto=autoMap!=null&&autoMap.Checked;
    bool retain=keepClient!=null&&keepClient.Checked;
    Action commit=()=>Invoke(new Action(NoCancel));
    try {
      Installed=await Task.Run(()=>server
        ?DirectInstall.ServerWithMapChoice(parent,archive,world,save,client,w,commit,Discovery.Archive(Package.Model,root),useAuto)
        :DirectInstall.ClientWithChoice(parent,archive,root,w,commit,client,retain));
      KeptClient=!server&&retain;
    }catch(Exception ex){
      // A previous step may already have completed (e.g. the small world archive).
      // Recheck the cache, keeping manual selections and the original failure text.
      try{UpdateSources();}catch(IOException){}catch(UnauthorizedAccessException){}
      Error(server&&!(ex is OperationCanceledException)
        ?new IOException(ex.Message+"\n\n통합 런처 "+LauncherUpdate.Current+"  ·  받은 7z 파일을 그대로 유지하세요.",ex):ex);
    }finally{
      EndWork();Activity.Visible=false;options.Visible=start.Visible=true;
    }
    if(Installed!=null){DialogResult=DialogResult.OK;Close();}
  }
}
