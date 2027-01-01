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
  readonly Btn go,guest;
  GameIme guestIme;
  readonly Label note,koPresence,version;
  readonly WorkReport firstCheck=new WorkReport();
  bool touched;
  int attempt;
  internal Welcome(string active):base("판다리아  ·  간편 설치",844,542){
    StartPosition=FormStartPosition.CenterScreen;
    detected=active;
    body=Box(this,32,16,780,432,Design.Canvas);
    L(body,"판다리아  ·  간편 설치",0,2,283,46,28,Interior.Gold,true);
    version=L(body,"",288,9,340,38,14,Design.Sub);
    VersionText(active==null?"업데이트 확인 중":"런처에서 자동 갱신");
    L(body,"새 설치는 여유 공간 50 GB 이상이 필요합니다. 받은 7z 두 개는 풀지 말고 함께 끌어 놓으세요.",2,50,771,29,15,Ui.Quiet);
    B(body,"다시 찾기","check",3,640,7,139,41,()=>{TouchSetup();Scan(null);},14);
    serverRow=Card(body,87,true,()=>InstallNew(true,null),()=>Manual(true));
    clientRow=Card(body,201,false,()=>InstallNew(false,null),()=>Manual(false));
    var detail=Box(body,0,311,780,115,Design.Card);
    detail.Paint+=(s,e)=>Ui.Glyph(e.Graphics,"world",13,15,24,Ui.Gold);
    L(detail,"한글화 설치",43,9,129,36,19,Ui.White,true);
    koPresence=Badge(detail,159,9,180,36);
    guest=B(detail,"다른 서버 접속","world",1,431,5,180,40,Guest,14);
    Link(detail,"서버 원본 보기",626,10,141,()=>Browse(Package.ServerUrl));
    note=L(detail,"",39,46,738,54,15,Design.Sub);
    Box(this,32,454,780,1,Design.Line);
    Footer(32,481,456);
    go=B(this,"런처 열기","ok",0,506,470,185,52,Connect);
    CloseButton=B(this,"닫기","back",3,701,471,111,50,StopOrClose);
    RefreshFiles();
    Shown+=(s,e)=>{
      LauncherUpdate.SetupOpened();
      Scan(active);
      if(active==null)CheckFirstUpdate();
    };
    FormClosed+=(s,e)=>{firstCheck.Cancel=true;if(guestIme!=null)guestIme.Dispose();};
    AllowDrop=true;
    DragEnter+=(s,e)=>{if(!Busy&&e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
    DragDrop+=(s,e)=>{
      if(Busy)return;
      try{
        TouchSetup();
        var files=(string[])e.Data.GetData(DataFormats.FileDrop);
        var media=ServerMedia.Files(files,!Discovery.IsServer(detected));
        if(media!=null){InstallNew(true,media.Server,media.World);return;}
        foreach(string p in files){
          if(ServerMedia.IsWorld(p)){heldWorld=p;continue;}
          if(Package.Client.Size(p)){InstallNew(false,p);return;}
          string exe=Discovery.ClientAt(p),path=Discovery.Normalize(p);
          if(path!=null){ServerFiles.RequireBase(path,false);detected=path;}
          if(exe!=null){pickedGame=true;game=exe;}
          else if(path==null&&(Discovery.GameFolder(p)||Discovery.KnownClient(p)))throw new IOException(Discovery.MissingGameExe);
        }
        RefreshFiles();
      }catch(Exception x){Error(x);}
    };
  }
  void Guest(){
    if(Busy||!guest.Enabled)return;
    TouchSetup();
    string file=game;
    try{
      if(InstallState.CheckGame(file)!=Present.Yes)throw new IOException("먼저 게임 폴더를 확인하세요.");
      string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Pandaria81","Guest");
      Directory.CreateDirectory(folder);
      using(var d=new RealmDialog(folder,file,true))if(d.ShowDialog(this)!=DialogResult.OK)return;
      string address=ServerChoice.Selected(folder,file);
      ServerChoice.Require(folder,file,address);
      if(MessageBox.Show(this,"접속 주소를 저장했습니다.\n"+address+"\n\n이 주소로 게임을 시작할까요?",Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
      bool withChat;
      if(!global::Main.ChooseGameChat(this,out withChat))return;
      ServerChoice.Require(folder,file,address);
      if(Language.Running(Path.GetDirectoryName(file)))throw new IOException("선택한 게임이 이미 실행 중입니다.");
      using(var p=System.Diagnostics.Process.Start(GameBinary.LaunchInfo(file))){
        if(p==null)throw new IOException("게임 실행을 확인할 수 없습니다.");
        Status("다른 서버 설정으로 게임을 실행했습니다.",100);
        if(withChat)try{global::Main.OpenGameChat(p,file);}catch{Status("게임 실행 · 통합 채팅 시작 실패",100);}
        try{if(guestIme!=null)guestIme.Dispose();guestIme=GameIme.Attach(p,file);}catch{Status("게임 실행 · 한영 도우미 연결 실패",100);}
      }
    }catch(Exception e){Error(e);}
  }
  void VersionText(string state){
    version.Text="런처 "+LauncherUpdate.Current+"  ·  "+state;
    version.AccessibleName=version.Text;
  }
  void TouchSetup(){touched=true;}
  // No server or account is needed for this check. Do not restart the
  // launcher over a user's file choices, a scan, a picker or a running job.
  async void CheckFirstUpdate(){
    bool swapping=false,newVersion=false;
    try{
      var latest=await Task.Run(()=>LauncherUpdate.CheckSetup(firstCheck));
      if(IsDisposed||firstCheck.Cancel)return;
      if(latest.Version<=LauncherUpdate.Current){
        VersionText(latest.Version==LauncherUpdate.Current?"최신":"현재 버전 유지");return;
      }
      newVersion=true;
      var args=Environment.GetCommandLineArgs().Skip(1);
      if(args.Any(a=>a!="--choose")){
        VersionText(latest.Version+" 갱신 대기");return;
      }
      VersionText(latest.Version+" 갱신 준비");
      if(!touched){
        latest=await Task.Run(()=>LauncherUpdate.PrepareSetup(latest,firstCheck));
        if(IsDisposed||firstCheck.Cancel)return;
        VersionText(latest.Version+" 업데이트 예정");
        while(Busy&&!touched&&!firstCheck.Cancel)await Task.Delay(200);
        await Task.Delay(1300);
      }
      if(IsDisposed||firstCheck.Cancel)return;
      if(touched||!Visible||!Enabled||Busy||Application.OpenForms.Count!=1){
        VersionText(latest.Version+" 갱신 대기");return;
      }
      swapping=true;body.Enabled=go.Enabled=false;
      BeginWork(firstCheck,false);Status("런처를 백업한 뒤 새 버전으로 다시 엽니다.",-1);
      await Task.Run(()=>LauncherUpdate.BeginSetup(latest));
      EndWork();DialogResult=DialogResult.Cancel;Close();
    }catch(Exception ex){
      if(IsDisposed||firstCheck.Cancel)return;
      if(swapping){EndWork();body.Enabled=true;RefreshFiles();Status("런처 갱신을 보류했습니다. 설치는 계속할 수 있습니다.");}
      VersionText(newVersion?"자동 갱신 보류":"업데이트 확인 불가");
      Tips.SetToolTip(version,ex.Message+"\n기존 런처에서 설치를 계속할 수 있습니다.");
    }
  }
  async void RefreshFiles(){
    int key=++attempt;
    string root=detected,file=game;
    bool ok=Discovery.IsServer(root),has=Discovery.ValidExe(file);
    ShowPresence(serverRow,Present.Checking);ShowPresence(clientRow,Present.Checking);
    koPresence.Text="확인 중…";koPresence.ForeColor=Ui.Quiet;
    RenderFolder(serverRow.Path,ok?root:null,"새로 받으려면 ‘서버 설치’  ·  기존 서버나 7z 두 개가 있는 폴더는 ‘폴더 선택’");
    RenderFolder(clientRow.Path,has?Path.GetDirectoryName(file):null,"한국어판은 ‘클라이언트 설치’  ·  기존 게임은 Wow.exe와 Data가 있는 폴더 선택");
    note.Text="서버에는 한글 패치와 로컬 AI를, 게임에는 GM 미니바, 봇 대화, 봇 제어를 설치합니다.\n"+
      (ok?"‘런처 열기’를 누르면 설치 상태를 확인하고 필요한 항목을 적용할 수 있습니다.":"‘서버 설치’에서 설치 위치를 확인한 뒤 ‘설치 시작’을 누르세요.");
    go.Enabled=guest.Enabled=false;
    if(!Visible)return;
    InstallState v;
    string downloaded=null;
    try{v=await Task.Run(()=>{
      if(!ok){
        try{
          string server7z=Discovery.Archive(Package.Server,null);
          string world7z=Discovery.Archive(Package.World,null);
          if(server7z!=null||world7z!=null)downloaded=server7z!=null&&world7z!=null?
            "서버 7z 파일 2개를 찾았습니다. ‘서버 설치’ → ‘설치 시작’을 누르세요.":
            (server7z==null?Package.Server.Name:Package.World.Name)+" 필요  ·  ‘서버 설치’에서 받거나 직접 선택하세요.";
        }catch(IOException){}catch(UnauthorizedAccessException){}
      }
      return InstallState.Review(root,file,new WorkReport());
    });}
    catch{v=new InstallState{Server=Present.Failed,Game=Present.Failed,Korean=Present.Failed};}
    if(IsDisposed||Busy||key!=attempt)return;
    if(downloaded!=null)RenderFolder(serverRow.Path,null,downloaded);
    ShowPresence(serverRow,v.Server);ShowPresence(clientRow,v.Game);
    koPresence.Text=InstallState.Text(v.Korean);koPresence.ForeColor=InstallState.Ink(v.Korean);
    go.Enabled=ok;
    guest.Enabled=v.Game==Present.Yes;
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
      if(found.Length>1)TouchSetup();
      if(found.Length>0)detected=PickList(found,"사용할 서버를 선택하세요")??detected;
      if(!pickedGame){
        game=await Task.Run(()=>{
          if(detected!=null){
            string ini=Path.Combine(detected,"launcher.ini");
            if(File.Exists(ini)){
              string c=ServerFiles.Value(ServerFiles.Settings(ini),"client","");
              if(!string.IsNullOrWhiteSpace(c))return Discovery.ClientAt(Path.Combine(detected,c));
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
    TouchSetup();
    try{
      string dir=PickLocation(server,server?detected:game==null?null:Path.GetDirectoryName(game));
      if(dir==null)return;
      if(server){
        var media=ServerMedia.Folder(dir,true);
        if(media!=null){InstallNew(true,media.Server,media.World);return;}
      }else if(Discovery.ClientAt(dir)==null){
        string zip=Discovery.ArchiveIn(Package.Client,dir);
        if(zip!=null){InstallNew(false,zip);return;}
      }
      var w=new WorkReport();Lock(w);
      string path=await ResolveFolder(server,dir,w);
      if(path==null)return;
      if(server){detected=path;heldWorld=null;}
      else{game=path;pickedGame=true;}
      Status(server?"서버 폴더 확인 완료":"클라이언트 폴더 확인 완료",100);
    }catch(Exception ex){Error(ex);}finally{if(Busy)Unlock();}
  }
  void InstallNew(bool server,string archive,string companion=null){
    if(Busy)return;
    TouchSetup();
    using(var dlg=new InstallMedia(server,detected,game,archive,server?companion??heldWorld:null)){
      if(dlg.ShowDialog(this)!=DialogResult.OK)return;
      if(!server){
        if(dlg.KeptClient){
          RefreshFiles();Status("한국어판 설치 완료  ·  기존 게임 연결 유지",100);
          Info("기존 게임으로 계속 실행합니다. 새 게임을 사용하려면 아래 폴더를 선택하세요.\n"+Path.GetDirectoryName(dlg.Installed));
          return;
        }
        game=dlg.Installed;pickedGame=true;RefreshFiles();Status(Language.Installed(Path.GetDirectoryName(game))?"한국어 게임과 애드온 3종 설치 완료":Core.MissingLanguage,100);
      }else{
        detected=dlg.Installed;heldWorld=null;NewlyInstalled=true;RefreshFiles();Connect();
      }
    }
  }
  async void Connect(){
    if(Busy)return;
    TouchSetup();
    try{
      if(!Discovery.IsServer(detected))throw new IOException("서버 경로를 확인하세요.");
      ServerFiles.RequireBase(detected,false);
      if(pickedGame&&Discovery.ValidExe(game)){
        var w=new WorkReport();Lock(w);
        try{
          string note=await Task.Run(()=>Core.LinkProfile(detected,game,w,true,0,null,()=>Invoke(new Action(NoCancel))));
          if(note!=null)Status(note,100);
        }finally{Unlock();}
      }
      Selected=detected;SelectedWorld=heldWorld??Discovery.WorldSource(Selected);
      DialogResult=DialogResult.OK;Close();
    }catch(Exception ex){Error(ex);}
  }
}
