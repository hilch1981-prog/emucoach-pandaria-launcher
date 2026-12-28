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
  readonly Label target,source,patch,estimate;
  readonly Choice copy;
  readonly Btn start;
  string parent,archive,world;
  internal string Installed;
  internal InstallMedia(bool isServer,string serverRoot,string game,string local,string companion)
    :base(isServer?"판다리아  ·  서버 설치":"판다리아  ·  클라이언트 설치",844,570){
    server=isServer;root=serverRoot;client=game;
    archive=local;world=companion;
    if(server&&local!=null&&companion==null)SetArchive(local);
    parent=SuggestedParent(server,root,game);
    options=Box(this,32,14,780,467,Design.Canvas);
    L(options,server?"서버 설치":"클라이언트 설치",0,2,515,45,27,Ui.White,true);
    L(options,server?"서버 설치와 함께 한글 패치, 봇 설정과 카나나 모델(약 1.5 GB)을 적용합니다.":
      "게임을 설치한 뒤 GM 미니바와 봇 대화를 자동으로 받아 적용합니다.",2,51,765,29,15,Ui.Quiet);
    var dest=Box(options,0,94,780,105,Design.Card);
    L(dest,"설치할 폴더",19,9,370,35,17,Ui.White,true);
    target=PathLabel(dest,null,"",19,50,741,42);
    B(dest,"위치 변경","folder",2,618,9,144,40,ChooseParent,14);
    int height=server?143:95;
    var files=Box(options,0,211,780,height,Design.Card);
    L(files,"설치 원본",19,5,168,33,16,Ui.Gold,true);
    Link(files,"자동 선택",622,4,140,()=>{archive=world=null;UpdateSources();});
    source=Row(files,43,server?"서버":"게임",()=>Choose(false));
    if(server)patch=Row(files,92,"월드",()=>Choose(true));
    else L(options,"영문판 빌드 18414입니다. 한글 게임 자료는 ‘간편 설치 → 게임 설정’에서 연결할 수 있습니다.",2,319,775,34,14,Design.Sub);
    estimate=L(options,"",2,358,776,40,14,Design.Sub);
    if(server)copy=C(options,"서버 폴더에 런처도 저장","",true,0,406,309,49);
    L(options,"기존 설치는 그대로 두고 새 폴더에 설치합니다.",server?337:2,408,438,44,14,Ui.Quiet);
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
        foreach(string file in (string[])e.Data.GetData(DataFormats.FileDrop)){
          if(server&&Package.Server.Size(file))SetArchive(file);
          else if(server&&IsWorld(file))world=file;
          else if(!server&&Package.Client.Size(file))archive=file;
          else throw new IOException("이 설치에 맞는 원본 파일을 선택하세요.");
        }
        UpdateSources();
      }catch(Exception ex){Error(ex);}
    };
    UpdateSources();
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
  Label Row(Panel box,int y,string text,Action pick){
    L(box,text,19,y,69,39,14,Design.Sub,true);
    var label=PathLabel(box,null,"",88,y,518,39);
    B(box,"파일 선택","folder",3,618,y,144,39,pick,14).AccessibleName=text+" 원본 파일 선택";
    return label;
  }
  static bool IsWorld(string path){
    return Package.World.Size(path)||File.Exists(path)&&Path.GetFileName(path).Equals(ServerFiles.World,SafeFiles.Ci);
  }
  void SetArchive(string path){
    archive=path;
    string pair=Path.Combine(Path.GetDirectoryName(path),Package.World.Name);
    if(Package.World.Size(pair))world=pair;
  }
  void Choose(bool companion){
    string path=FilePick(companion?"월드 원본 선택":server?"서버 원본 선택":"게임 원본 선택",
      companion?"월드 파일|*.7z;worldserver_patched.exe":server?"서버 압축 파일|*.7z":"게임 압축 파일|*.zip",
      (companion?world??archive:archive)??Discovery.Downloads);
    if(path==null)return;
    if(companion){
      if(!IsWorld(path))throw new InvalidDataException("worldserver_patched.7z 또는 8.1용 월드 실행 파일을 선택하세요.");
      world=path;
    }else{
      var p=server?Package.Server:Package.Client;
      if(!p.Size(path))throw new InvalidDataException(p.Name+" 크기가 다릅니다. 다운로드를 마친 파일을 선택하세요.");
      if(server)SetArchive(path);else archive=path;
    }
    UpdateSources();
  }
  void ChooseParent(){
    string p=Folder("새 설치 폴더를 만들 상위 폴더를 선택하세요.",Directory.Exists(parent)?parent:Path.GetDirectoryName(parent));
    if(p==null)return;
    parent=p;UpdateSources();
  }
  void UpdateSources(){
    var p=server?Package.Server:Package.Client;
    if(archive==null)archive=ArchiveSource.Local(p,parent,root);
    if(server&&world==null){
      world=ArchiveSource.Local(Package.World,parent,root);
      if(world==null&&root!=null)world=Discovery.WorldSource(root);
    }
    string dest=Path.Combine(parent,server?DirectInstall.ServerName:DirectInstall.ClientName);
    RenderFolder(target,dest,"");
    SetPath(source,archive,"자동 다운로드   ·   "+p.Name);
    if(server)SetPath(patch,world,"자동 다운로드   ·   "+Package.World.Name);
    long bytes=(archive==null?ArchiveSource.Remaining(p,parent):0)+(server&&world==null?ArchiveSource.Remaining(Package.World,parent):0);
    long free=new DriveInfo(Path.GetPathRoot(parent)).AvailableFreeSpace;
    estimate.Text=(bytes==0?"보유한 원본 사용":"다운로드 약 "+(bytes>=1000000000?(bytes/1e9).ToString("N1")+" GB":(bytes/1e6).ToString("N1")+" MB"))+
      "     ·     남은 공간 "+(free/1e9).ToString("N1")+" GB     ·     중단한 다운로드는 같은 위치에서 이어받습니다.";
    bool exists=File.Exists(dest)||Directory.Exists(dest);
    start.Enabled=!exists;
    Status(exists?"이미 있는 폴더입니다. 설치 위치를 변경하세요.":"설치 전에 원본과 여유 공간을 확인합니다.");
  }
  async void BeginInstall(){
    if(Busy)return;
    var w=new WorkReport();
    options.Visible=start.Visible=false;Activity.Visible=true;
    Activity.Reset(server?"게임 서버와 한글 패치":"게임과 애드온");BeginWork(w,true);
    bool save=copy!=null&&copy.Checked;
    Action commit=()=>Invoke(new Action(NoCancel));
    try {
      Installed=await Task.Run(()=>server
        ?DirectInstall.Server(parent,archive,world,save,client,w,commit,Discovery.Archive(Package.Model,root))
        :DirectInstall.Client(parent,archive,root,w,commit));
    }catch(Exception ex){
      Error(ex);
    }finally{
      EndWork();Activity.Visible=false;options.Visible=start.Visible=true;
    }
    if(Installed!=null){DialogResult=DialogResult.OK;Close();}
  }
}
