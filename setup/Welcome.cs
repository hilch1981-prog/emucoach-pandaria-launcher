using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

// Before there is a server root, expose the same two installation cards as the hub.
sealed class Welcome:Studio {
  internal string Selected,SelectedWorld;
  internal bool NewlyInstalled;
  string detected,game,heldWorld;
  bool pickedGame;
  readonly InstallRow serverRow,clientRow;
  readonly Panel body;
  readonly Btn go;
  readonly Label note,koPresence;
  int attempt;
  internal Welcome(string active):base("판다리아  ·  간편 설치",844,542){
    StartPosition=FormStartPosition.CenterScreen;
    detected=active;
    body=Box(this,32,16,780,432,Design.Canvas);
    L(body,"판다리아  ·  간편 설치",0,2,560,46,28,Ui.White,true);
    L(body,"새로 설치하거나 기존 폴더를 연결하세요. 게임과 서버는 따로 설치할 수 있습니다.",2,50,771,29,15,Ui.Quiet);
    B(body,"다시 찾기","check",3,640,7,139,41,()=>Scan(null),14);
    serverRow=Card(body,87,true,()=>InstallNew(true,null),()=>Manual(true));
    clientRow=Card(body,201,false,()=>InstallNew(false,null),()=>Manual(false));
    var detail=Box(body,0,315,780,112,Design.Canvas);
    detail.Paint+=(s,e)=>Ui.Glyph(e.Graphics,"world",2,15,24,Ui.Gold);
    L(detail,"한글화 설치",39,9,129,36,19,Ui.White,true);
    koPresence=L(detail,"확인 중…",148,9,183,36,15,Ui.Quiet,true);
    Link(detail,"서버 원본 보기",485,10,141,()=>Browse(Package.ServerUrl));
    Link(detail,"게임 원본 보기",626,10,141,()=>Browse(Package.ClientUrl));
    note=L(detail,"",39,46,738,54,15,Design.Sub);
    Box(this,32,454,780,1,Design.Line);
    Footer(32,481,456);
    go=B(this,"런처 열기","ok",0,506,470,185,52,Connect);
    CloseButton=B(this,"닫기","back",3,701,471,111,50,StopOrClose);
    RefreshFiles();
    Shown+=(s,e)=>Scan(active);
    AllowDrop=true;
    DragEnter+=(s,e)=>{if(!Busy&&e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
    DragDrop+=(s,e)=>{
      if(Busy)return;
      try{
        var files=(string[])e.Data.GetData(DataFormats.FileDrop);
        foreach(string p in files)if(Package.World.Size(p)||Path.GetFileName(p).Equals(ServerFiles.World,SafeFiles.Ci))heldWorld=p;
        foreach(string p in files){
          if(Package.Server.Size(p)){InstallNew(true,p);return;}
          if(Package.Client.Size(p)){InstallNew(false,p);return;}
          string exe=Discovery.ClientAt(p),path=Discovery.Normalize(p);
          if(path!=null){ServerFiles.RequireBase(path,false);detected=path;}
          if(exe!=null){pickedGame=true;game=exe;}
        }
        RefreshFiles();
      }catch(Exception x){Error(x);}
    };
  }
  async void RefreshFiles(){
    int key=++attempt;
    string root=detected,file=game;
    bool ok=Discovery.IsServer(root),has=Discovery.ValidExe(file);
    ShowPresence(serverRow,Present.Checking);ShowPresence(clientRow,Present.Checking);
    koPresence.Text="확인 중…";koPresence.ForeColor=Ui.Quiet;
    RenderFolder(serverRow.Path,ok?root:null,"서버가 없다면 ‘서버 설치’를 누르세요.");
    RenderFolder(clientRow.Path,has?Path.GetDirectoryName(file):null,"나중에 게임을 설치하거나 연결할 수도 있습니다.");
    note.Text="서버에는 한글 패치와 카나나를, 게임에는 GM 미니바와 봇 대화를 설치합니다.\n"+
      (ok?"‘런처 열기’를 누르면 설치 상태를 확인하고 필요한 항목을 적용할 수 있습니다.":"이미 받은 압축 파일은 이 창에 끌어 놓으세요.");
    go.Enabled=false;
    if(!Visible)return;
    InstallState v;
    try{v=await Task.Run(()=>InstallState.Review(root,file,new WorkReport()));}
    catch{v=new InstallState{Server=Present.Failed,Game=Present.Failed,Korean=Present.Failed};}
    if(IsDisposed||Busy||key!=attempt)return;
    ShowPresence(serverRow,v.Server);ShowPresence(clientRow,v.Game);
    koPresence.Text=InstallState.Text(v.Korean);koPresence.ForeColor=InstallState.Ink(v.Korean);
    go.Enabled=ok;
    if(ok&&v.Korean!=Present.Yes)NewlyInstalled=true;
  }
  void Lock(WorkReport w){
    ++attempt;
    ShowPresence(serverRow,Present.Checking);ShowPresence(clientRow,Present.Checking);
    koPresence.Text="확인 중…";koPresence.ForeColor=Ui.Quiet;
    body.Enabled=go.Enabled=false;BeginWork(w,true);
    Status("판다리아 설치 경로를 확인합니다.",-1);
  }
  void Unlock(){
    EndWork();body.Enabled=true;RefreshFiles();
  }
  async void Scan(string active){
    if(Busy)return;
    var w=new WorkReport();Lock(w);
    try{
      var found=active==null?await Task.Run(()=>Discovery.Scan(false,null,w)):new[]{active};
      w.Check();
      if(found.Length>0)detected=PickList(found,"사용할 서버를 선택하세요")??detected;
      if(!pickedGame){
        game=await Task.Run(()=>{
          if(detected!=null){
            string ini=Path.Combine(detected,"launcher.ini");
            if(File.Exists(ini)){
              string c=Path.Combine(detected,ServerFiles.Value(ServerFiles.Settings(ini),"client",""));
              if(Discovery.ValidExe(c))return c;
            }
            var near=Discovery.Game(detected);if(near!=null)return near;
          }
          return Discovery.Scan(true,null,w).FirstOrDefault();
        });
      }
      w.Check();
      Status(detected==null?"설치하거나 서버 폴더를 선택하세요.":"서버를 찾았습니다. 폴더를 확인하세요.",100);
    }catch(Exception ex){Error(ex);}finally{Unlock();}
  }
  async void Manual(bool server){
    if(Busy)return;
    try{
      string dir=PickLocation(server,server?detected:game==null?null:Path.GetDirectoryName(game));
      if(dir==null)return;
      var w=new WorkReport();Lock(w);
      string path=await ResolveFolder(server,dir,w);
      if(path==null)return;
      if(server){detected=path;heldWorld=null;}
      else{game=path;pickedGame=true;}
      Status(server?"서버 폴더 확인 완료":"클라이언트 폴더 확인 완료",100);
    }catch(Exception ex){Error(ex);}finally{if(Busy)Unlock();}
  }
  void InstallNew(bool server,string archive){
    if(Busy)return;
    using(var dlg=new InstallMedia(server,detected,game,archive,server?heldWorld:null)){
      if(dlg.ShowDialog(this)!=DialogResult.OK)return;
      if(!server){
        game=dlg.Installed;pickedGame=true;RefreshFiles();Status("게임과 애드온 2종 설치 완료",100);
      }else{
        detected=dlg.Installed;heldWorld=null;NewlyInstalled=true;RefreshFiles();Connect();
      }
    }
  }
  void Connect(){
    if(Busy)return;
    if(!Discovery.IsServer(detected))throw new IOException("서버 경로를 확인하세요.");
    ServerFiles.RequireBase(detected,false);
    if(pickedGame&&Discovery.ValidExe(game))DirectInstall.Remember(detected,game);
    Selected=detected;SelectedWorld=heldWorld??Discovery.WorldSource(Selected);
    DialogResult=DialogResult.OK;Close();
  }
}
