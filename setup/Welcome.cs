using System;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Diagnostics;

sealed class Welcome:Studio {
  internal string Selected,SelectedWorld;
  string archive,folder,detected;
  Label pServer,pWorld,pFolder,pFound;
  Panel body;
  Btn go,install;
  Choice copy;
  Bitmap back;
  internal Welcome(string active):base("판다리아  ·  서버 연결과 설치",940,614){
    StartPosition=FormStartPosition.CenterScreen;
    back=new Bitmap(Width,Height);
    using(var g=Graphics.FromImage(back)){
      g.Clear(Design.Canvas);
      using(var brush=new SolidBrush(Design.Nav))g.FillRectangle(brush,0,0,280,614);
      Design.Art(g,new Rectangle(0,0,280,285));
      Ui.Mark(g,32,252,5,Ui.Gold);Ui.Rule(g,45,252,68,252,Ui.Gold);
      Ui.T(g,"P A N D A R I A    /    8 . 1",78,237,190,28,13,Ui.Gold,true,TextFormatFlags.Left,"Segoe UI");
      Ui.T(g,"판다리아",25,264,236,77,48,Ui.White,true,TextFormatFlags.Left,"Batang");
      Ui.T(g,"통합 런처   "+LauncherUpdate.Label,30,335,217,32,20,Ui.Gold,true);
      Ui.T(g,"5.4.8    ·    빌드 18414",30,370,217,27,15,Ui.Quiet);
      Ui.Rule(g,30,418,248,418,Design.Line);
      Ui.T(g,"서버와 게임을 준비한 뒤",30,435,231,27,15,Ui.White);
      Ui.T(g,"한글 패치, AI 대화와 월드 설정을",30,461,242,27,15,Ui.White);
      Ui.T(g,"한곳에서 관리하세요.",30,487,226,27,15,Ui.White);
      Ui.T(g,"EMUCOACH   /   PREMIUM",30,548,229,31,13,Ui.Quiet,true,TextFormatFlags.Left,"Segoe UI");
    }
    BackgroundImage=back;BackgroundImageLayout=ImageLayout.None;Disposed+=(s,e)=>back.Dispose();
    body=Box(this,280,0,660,538,Design.Canvas);
    L(body,"서버를 준비하세요",32,16,400,47,28,Ui.White,true);
    Link(body,"게임 다운로드",491,23,132,()=>Browse(Package.ClientUrl));
    L(body,"이미 설치했다면 아래 경로만 확인하세요. 게임 연결은 다음 화면에서 진행합니다.",33,65,600,27,14,Ui.Quiet);
    var old=Box(body,34,105,590,137,Design.Card);
    L(old,"설치된 서버 연결",18,10,255,30,18,Ui.Teal,true);
    Link(old,"폴더 선택",360,10,98,Manual);
    Link(old,"다시 찾기",466,10,104,()=>Scan(null));
    pFound=PathLabel(old,active,"설치된 MOPPREMIUM 폴더를 찾습니다.",18,46,550,26);
    go=B(old,"이 서버 열기","ok",0,397,82,175,43,Connect);
    L(old,"Repack 및 Database 폴더를 함께 확인합니다.",18,87,370,31,14,Design.Sub);
    L(body,"처음 설치하기",34,252,290,39,19,Ui.White,true);
    Link(body,"서버 파일 받기",473,255,155,()=>Browse(Package.ServerUrl));
    L(body,"서버 다운로드에서 두 파일을 모두 받으세요. 한 폴더에 두면 자동으로 찾습니다.",34,289,593,25,14,Ui.Quiet);
    LabelRow(320,"서버",out pServer,()=>Choose(false));
    LabelRow(361,"월드",out pWorld,()=>Choose(true));
    LabelRow(402,"설치 위치",out pFolder,ChoosePath);
    var space=DriveInfo.GetDrives().Where(d=>d.DriveType==DriveType.Fixed&&d.IsReady).OrderByDescending(d=>d.AvailableFreeSpace).FirstOrDefault();
    folder=space==null?null:Path.Combine(space.RootDirectory.FullName,"Pandaria");
    copy=C(body,"서버 폴더에 런처도 저장","",true,33,456,345,49);
    install=B(body,"검사 후 설치","db",1,397,456,227,49,Extract);
    L(body,"설치할 상위 폴더에 MOPPREMIUM이 생성됩니다. 기존 폴더는 보존합니다.",34,508,596,28,13,Ui.Quiet);
    Footer(315,554,464);
    CloseButton=B(this,"닫기","stop",3,805,548,100,44,StopOrClose);
    detected=active;
    RefreshFiles();
    Shown+=(s,e)=>Scan(active);
    AllowDrop=true;
    DragEnter+=(s,e)=>{if(!Busy&&e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
    DragDrop+=(s,e)=>{
      if(Busy)return;
      try{
        foreach(string p in (string[])e.Data.GetData(DataFormats.FileDrop)){
          if(Package.Server.Size(p)&&p.EndsWith(".7z",SafeFiles.Ci))archive=p;
          else if(Package.World.Size(p)&&p.EndsWith(".7z",SafeFiles.Ci))SelectedWorld=p;
          else if(Discovery.Normalize(p)!=null)detected=Discovery.Normalize(p);
        }
        RefreshFiles();
      }catch(Exception x){Error(x);}
    };
  }
  void LabelRow(int y,string title,out Label path,Action choose){
    L(body,title,34,y,83,38,14,Ui.Gold,true);
    path=PathLabel(body,null,"",118,y,392,38);
    B(body,"선택","folder",3,518,y,106,37,choose,14);
  }
  void RefreshFiles(){
    SetPath(pFound,detected,"찾은 서버가 없습니다. 폴더를 선택하거나 새로 설치하세요.");
    SetPath(pServer,archive,Package.Server.Name+"   ·   선택 필요");
    SetPath(pWorld,SelectedWorld,Package.World.Name+"   ·   선택 필요");
    SetPath(pFolder,folder,"서버 상위 폴더를 지정하세요.");
    go.Enabled=Discovery.IsServer(detected);
    install.Kind=Discovery.IsServer(detected)?1:0; install.Invalidate();
  }
  async void Scan(string active){
    if(Busy)return;
    var w=new WorkReport();body.Enabled=false;BeginWork(w,true);Status("이 PC의 설치 경로와 다운로드를 찾고 있습니다.",-1);
    try{
      var found=await Task.Run(()=>Discovery.Scan(false,null,w));
      string server=await Task.Run(()=>Discovery.Archive(Package.Server,active??found.FirstOrDefault()));
      string world=await Task.Run(()=>Discovery.Archive(Package.World,active??found.FirstOrDefault()));
      w.Check();
      if(server!=null)archive=server;
      if(world!=null)SelectedWorld=world;
      if(!string.IsNullOrEmpty(active))detected=active;
      else if(found.Length>0)detected=PickList(found,"사용할 서버를 선택하세요");
      RefreshFiles();
      Status(detected!=null?"설치된 서버를 찾았습니다. 경로를 확인하고 열어 주세요.":"파일을 끌어 놓거나 선택을 눌러 주세요.",detected!=null?100:0);
    }catch(Exception x){Error(x);}
    finally{body.Enabled=true;EndWork();}
  }
  async void Manual(){
    var p=Folder("MOPPREMIUM 또는 상위 폴더를 선택하세요.",detected);
    if(p==null)return;
    var w=new WorkReport();body.Enabled=false;BeginWork(w,true);
    try{
      string direct=Discovery.Normalize(p);
      if(direct==null){
        Status("선택한 폴더의 하위 경로를 확인합니다.",-1);
        var opts=await Task.Run(()=>Discovery.Folders(p,7,4500,false).Where(x=>{w.Check();return Discovery.IsServer(x);}).ToArray());
        direct=PickList(opts,"사용할 서버를 선택하세요");
      }
      if(direct!=null){detected=direct;RefreshFiles();Status("서버 폴더를 확인했습니다.",100);}
    }catch(Exception x){Error(x);}finally{body.Enabled=true;EndWork();}
  }
  void Choose(bool world){
    var p=FilePick(world?"8.1 월드 파일 선택":"8.1 서버 압축 파일 선택",world?"월드 파일|*.7z;worldserver_patched.exe":"서버 압축 파일|*.7z",world?SelectedWorld??archive??Discovery.Downloads:archive??Discovery.Downloads);
    if(p==null)return;
    if(world)SelectedWorld=p;
    else {archive=p;var alt=Path.Combine(Path.GetDirectoryName(p),Package.World.Name);if(File.Exists(alt))SelectedWorld=alt;}
    RefreshFiles();
  }
  void ChoosePath(){var p=Folder("MOPPREMIUM을 만들 상위 폴더를 선택하세요.",folder);if(p!=null){folder=p;RefreshFiles();}}
  void Connect(){
    if(!Discovery.IsServer(detected))throw new IOException("서버 경로가 올바르지 않습니다.");
    ServerFiles.RequireBase(detected,false);
    Selected=detected;DialogResult=DialogResult.OK;Close();
  }
  async void Extract(){
    if(Busy)return;
    if(!File.Exists(archive)||!File.Exists(SelectedWorld)||string.IsNullOrEmpty(folder)){
      Info("서버 파일 받기에서 MOPPREMIUM.7z와 worldserver_patched.7z를 모두 다운로드한 뒤 두 파일과 설치 위치를 선택하세요.");return;
    }
    if(!Confirm("서버 파일을 검사한 뒤 이 위치에 새로 설치할까요?\n\n"+Path.Combine(folder,"MOPPREMIUM")+"\n\n한글과 AI는 다음 화면에서 선택할 수 있습니다."))return;
    var w=new WorkReport();bool success=false;
    body.Enabled=false;BeginWork(w,true);
    try{
      string dest=await Task.Run(()=>{
        // Validate the paired archive first, so a mix of different versions cannot partially install.
        Install.World(SelectedWorld,Directory.CreateDirectory(folder).FullName,w);
        return Install.Server(archive,folder,w);
      });
      detected=dest;RefreshFiles();
      if(copy.Checked){
        var target=Path.Combine(dest,"판다리아 통합 런처.exe");
        if(!File.Exists(target))File.Copy(Application.ExecutablePath,target,false);
      }
      Status("서버 압축 해제 완료",100);
      success=true;
    }catch(Exception x){Error(x);}finally{EndWork();body.Enabled=true;}
    if(success)Connect();
  }
}
