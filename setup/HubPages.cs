using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Diagnostics;
using System.Threading.Tasks;

sealed partial class Hub {
  void Client(Panel p){
    var top=Box(p,0,0,780,125,Design.Card);
    L(top,"게임 실행 파일",17,6,293,34,17,Ui.White,true);
    gameMeta=L(top,"",313,9,447,30,14,Ui.Teal,true);gameMeta.TextAlign=ContentAlignment.MiddleRight;
    gameFull=PathLabel(top,game,"연결된 게임이 없습니다. 자동으로 찾거나 직접 선택하세요.",17,41,742,31);
    B(top,"자동 찾기","check",2,13,78,128,40,FindGame,14);
    B(top,"파일 선택","folder",3,147,78,128,40,PickGame,14);
    B(top,"간편 설치","get",2,570,78,195,40,()=>ShowPage(0),14);
    local=C(Box(p,0,139,383,72,Design.Card),"내 서버로 연결","Config.wtf의 접속 주소를 이 PC로 설정",true,2,2,379,68);
    language=C(Box(p,397,139,383,72,Design.Card),"한국어로 실행","koKR 자료를 확인하고 언어를 변경",false,2,2,379,68);
    var ko=Box(p,0,225,780,50,Design.Bar);
    koPath=PathLabel(ko,null,"보유한 한국어 자료가 있으면 Data\\koKR 폴더를 선택하세요.",15,7,542,36);
    B(ko,"한글 자료 선택","folder",3,565,5,203,40,()=>ChooseKo(null),14);
    var how=Box(p,0,289,780,126,Design.Card);
    L(how,"화면과 음성은 보유한 5.4.8 한글 게임 자료를 사용합니다.",13,8,750,31,15,Design.Clear,true);
    L(how,"애드온은 간편 설치에서 관리합니다. 봇 대화는 채팅을, GM 미니바는 관리 메뉴를 한글로 표시합니다.",13,44,755,29,14,Design.Sub);
    L(how,"게임 안의 모든 글과 음성을 번역하는 기능은 아닙니다. 계정, 그래픽, 키 설정은 그대로 유지합니다.",13,77,755,29,14,Ui.Quiet);
    language.Checked=source!=null||game!=null&&Language.Installed(Path.GetDirectoryName(game));
    foreach(var option in new[]{language,local})option.CheckedChanged+=(s,e)=>{if(page==4)PlanCheck();};
  }
  void Help(Panel p){
    string[] titles={"서버 준비","패치와 AI","게임 연결","접속과 종료"};
    string[] notes={
      "‘서버 설치’에서 서버와 한글 패치를 받으세요.\n이미 받은 7z 두 개는 풀지 말고 함께 끌어 놓으세요.\n기존 서버는 MOPPREMIUM 폴더를 선택하세요.",
      "로컬 AI 모델은 약 1.5 GB입니다.\n간편 설치 후 월드는 종료 오류를 고친\nworldserver_patched.exe로 실행됩니다.",
      "‘클라이언트 설치’로 게임과 애드온을 받으세요.\n기존 18414 게임은 ‘폴더 선택’으로 연결하세요.\n영문판은 게임 설정에서 보유한 한글 자료를 연결하세요.",
      "계정을 만든 뒤 ‘게임 시작’을 누르세요.\n기존 계정의 GM 권한을 바꾸면 다시 로그인하세요.\n게임을 종료한 후 ‘서버 끄기’를 누르세요."
    };
    for(int i=0;i<4;i++){
      string symbol=new[]{"server","bot","chain","people"}[i];
      var row=Box(p,i%2*397,i/2*143,383,131,Design.Card);
      row.Paint+=(s,e)=>Ui.Glyph(e.Graphics,symbol,340,19,24,Interior.Gold);
      L(row,"0"+(i+1),10,7,62,48,32,Interior.Gold,true);
      L(row,titles[i],73,8,249,47,20,Ui.White,true);
      L(row,notes[i],14,54,355,68,14,Design.Clear).TextAlign=ContentAlignment.TopLeft;
    }
    var note=Box(p,0,285,780,36,Interior.Bronze);
    note.Paint+=(s,e)=>Ui.Glyph(e.Graphics,"info",13,10,16,Interior.Gold);
    L(note,"KO_Patch\\backup 폴더에 적용 시각별로 백업합니다. 복구 전에는 서버와 게임을 먼저 종료하세요.",35,2,733,32,14,Interior.Gold);
    B(p,"서버 파일 받기","get",2,0,330,144,41,()=>Browse(Package.ServerUrl),14);
    B(p,"게임 ZIP","controller",2,150,330,115,41,()=>Browse(Package.ClientUrl),14);
    B(p,"모델 페이지","world",2,271,330,128,41,()=>Browse(Package.ModelUrl),14);
    B(p,"백업 폴더","folder",2,405,330,118,41,OpenBackup,14);
    B(p,"복구 안내","info",2,529,330,122,41,RestoreHelp,14);
    B(p,"작업 기록","log",2,657,330,123,41,()=>ViewText(Path.Combine(root,@"KO_Patch\ko_patch_log.txt")),14);
    var shortcuts=Box(p,0,382,780,46,Design.Card);
    shortcuts.AccessibleName="메인 단축키  F1 사용 안내, F5 점검, Ctrl+I 간편 설치, Ctrl+U 업데이트, Ctrl+N 계정 생성";
    shortcuts.Paint+=(s,e)=>{
      var g=e.Graphics;
      Ui.T(g,"단축키",15,0,53,46,14,Interior.Gold,true);
      Ui.Rule(g,74,12,74,34,Interior.Edge);
      string[] keys={"F1","F5","Ctrl + I","Ctrl + U","Ctrl + N"}, labels={"사용 안내","점검","간편 설치","업데이트","계정 생성"};
      int x=93;
      for(int i=0;i<keys.Length;i++){
        int width=i<2?29:63;
        Design.Shape(g,new RectangleF(x,12,width,23),Color.FromArgb(30,Interior.Gold),Color.FromArgb(115,Interior.Gold),6);
        Ui.T(g,keys[i],x,11,width,24,13,Interior.Gold,true,TextFormatFlags.HorizontalCenter);
        Ui.T(g,labels[i],x+width+8,0,72,46,14,Design.Clear);
        x+=i==0?119:i==1?93:157;
      }
    };
  }
  void RestoreHelp(){
    Info("적용 전으로 돌아가기\n\n1. 게임을 종료하고 서버 끄기에서 모든 서비스가 꺼졌는지 확인합니다.\n2. 백업 폴더에서 해당 시각의 ‘복구 목록.txt’를 엽니다.\n3. 현재 상태도 별도 보관한 뒤 교체 항목만 원래 위치로 복사합니다. Client는 선택한 게임 폴더를 뜻합니다.\n4. DB 전체를 복구하려면 DB-backup.ok가 있어야 합니다. 기존 data 폴더는 다른 이름으로 보관하고 백업의 data 폴더 전체를 복사합니다. 파일을 섞지 마세요.\n\nDB 복구 시 백업 시점 이후의 캐릭터 진행 내용도 되돌아갑니다.");
  }
  void OpenBackup(){
    string dir=Path.Combine(root,@"KO_Patch\backup");
    if(!Directory.Exists(dir)){Info("아직 백업이 없습니다. 변경 직전에 자동으로 생성합니다.");return;}Browse(dir);
  }
  void ModelFile(){
    var p=FilePick("KANANA 1.5 2.1B Q4_K_M 파일 선택","GGUF 모델|*.gguf",model??Discovery.Downloads);
    if(p==null)return;
    if(!Package.Model.Size(p))throw new InvalidDataException("모델 크기가 다릅니다. 2.1B Instruct Q4_K_M 버전을 선택하세요.");
    model=p;manualModel=true;aiEnabled.Checked=true;Sync();
  }
  void WorldFile(){
    var p=FilePick("월드 파일 선택","8.1 월드 파일|*.7z;worldserver_patched.exe",world??Discovery.Downloads);
    if(p==null)return;
    if(p.EndsWith(".7z",SafeFiles.Ci)&&!Package.World.Size(p))throw new InvalidDataException("월드 압축 파일 크기가 다릅니다.");
    world=p;Sync();Status("월드 파일을 선택했습니다. 설치 전에 확인합니다.");
  }
  void PickGame(){
    var p=FilePick("판다리아 5.4.8 게임 실행 파일","게임 실행 파일|"+string.Join(";",Discovery.GameFiles),game??Path.GetDirectoryName(root));
    if(p!=null)GameChosen(p);
  }
  void GameChosen(string p){
    if(!Discovery.ValidExe(p))throw new IOException("빌드 18414 게임 실행 파일과 Data 폴더가 필요합니다.");
    game=p;source=null;if(language!=null)language.Checked=Language.Installed(Path.GetDirectoryName(game));
    Sync();Status(easy?"게임 경로를 선택했습니다. 파일을 확인합니다.":"게임 경로 선택 완료  ·  연결 저장을 눌러 주세요.");
  }
  void ChooseKo(string existing){
    var p=existing??Folder("같은 버전의 한글판 게임 또는 Data\\koKR 폴더를 선택하세요.",game==null?Path.GetDirectoryName(root):Path.GetDirectoryName(game));
    if(p==null)return;
    string src=Language.Source(p);
    if(src==null)throw new InvalidDataException("koKR 파일 24개가 모두 있는 빌드 18414용 한글 폴더가 필요합니다.");
    source=src;if(language!=null)language.Checked=true;Sync();Status("보유한 한국어 자료를 선택했습니다.");
  }
  async void FindGame(){
    if(Busy)return;
    var w=new WorkReport();SetBusy(w);Status("판다리아 5.4.8 게임을 찾고 있습니다.",-1);
    try {
      var all=await Task.Run(()=>{
        string first=Discovery.Game(root);
        var results=Discovery.Scan(true,null,w);
        return new[]{first}.Concat(results).Where(c=>c!=null).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
      });
      w.Check();
      string p=PickList(all,"빌드 18414 게임 선택");
      if(p!=null)GameChosen(p);else Status("파일 선택 또는 ZIP 설치를 이용하세요.");
    }catch(Exception x){Error(x);}finally{Unlock();}
  }
  void InstallZip(string path){
    if(Busy)return;
    if(path==null)path=FilePick("기존 게임 ZIP 선택","게임 압축 파일|*.zip",Discovery.Archive(Package.Client,root)??Discovery.Downloads);
    if(path!=null)NewInstall(false,path,null);
  }
  void NewInstall(bool server,string archive,string companion){
    if(Busy)return;
    InvalidateCheck();
    using(var dlg=new InstallMedia(server,root,game,archive,companion)){
      if(dlg.ShowDialog(this)!=DialogResult.OK){PlanCheck();return;}
      if(server){SwitchRoot=dlg.Installed;SwitchWorld=null;Close();return;}
      GameChosen(dlg.Installed);
      Status("클라이언트와 GM 미니바, 봇 대화 설치 완료",100);
    }
  }
  async void ConnectDroppedServer(string path){
    try{await ConnectFolder(true,path);}catch(Exception ex){Error(ex);}
  }
  async void ExistingFolder(bool server){
    if(Busy)return;
    try{
      string folder=PickLocation(server,server?root:HasGame?Path.GetDirectoryName(game):Path.GetDirectoryName(root));
      if(folder==null)return;
      if(server){
        var media=ServerMedia.Folder(folder,true);
        if(media!=null){NewInstall(true,media.Server,media.World);return;}
      }else if(Discovery.ClientAt(folder)==null){
        string zip=Discovery.ArchiveIn(Package.Client,folder);
        if(zip!=null){NewInstall(false,zip,null);return;}
      }
      await ConnectFolder(server,folder);
    }catch(Exception x){Error(x);}
  }
  async Task ConnectFolder(bool server,string folder){
    var w=new WorkReport();SetBusy(w);
    string path;
    try{
      Status("폴더와 빌드 버전을 확인합니다.",-1);
      path=await ResolveFolder(server,folder,w);
      if(path==null)return;
      if(!server){
        if(InstallState.CheckGame(path)!=Present.Yes)throw new IOException("빌드 18414 실행 파일과 공통 및 언어 자료가 모두 있는 폴더를 선택하세요.");
        NoCancel();await Task.Run(()=>DirectInstall.Remember(root,path));
      }
    }finally{Unlock();}
    if(!server){
      GameChosen(path);Status("클라이언트 폴더를 연결하고 경로를 저장했습니다.",100);return;
    }
    if(ServerFiles.SamePath(path,root)){Sync();Status("현재 서버 폴더를 확인했습니다.",100);return;}
    SwitchRoot=path;SwitchWorld=Discovery.WorldSource(path);Close();
  }
  void Sync(){
    if(!joined)return;
    if(gameFull!=null){
    bool ok=HasGame;
    SetPath(gameFull,game,"게임을 찾지 못했습니다. 자동 찾기 또는 파일 선택을 이용하세요.");
    bool kr=ok&&Language.Installed(Path.GetDirectoryName(game));
    gameMeta.Text=ok?"빌드 18414    ·    "+(kr?"koKR 자료 24개 감지":"게임 언어 유지"):"연결 대기";
    gameMeta.ForeColor=kr?Ui.Teal:Ui.Gold;
    SetPath(koPath,source??(kr?Language.Folder(Path.GetDirectoryName(game)):null),"영문판이라면 보유 중인 Data\\koKR 폴더를 선택하세요.");
    }
    ModelDescription();UpdateButtons();PlanCheck();
  }
  void ShowPage(int index){
    if(Busy)return;
    if(index<3||index>=panels.Length)index=0;
    InvalidateCheck();
    page=index;easy=index==0;if(!easy)AfterSwap=false;
    SuspendLayout();
    bool wasJoined=joined;joined=false;
    try{
      if((easy||index==6)&&easyPage==null){ReleasePage(panels[6]);MakeEasyPage();}
      if(index==3&&aiEnabled==null)World(panels[3]);
      if(index==4&&gameFull==null)Client(panels[4]);
      if(index==5&&panels[5].Controls.Count==0)Help(panels[5]);
    }finally{joined=wasJoined;}
    SizeHub(false);
    for(int i=0;i<panels.Length;i++)panels[i].Visible=!easy&&i==index;
    heading.Text=titles[page];subhead.Text=prompts[page];
    Text="판다리아  ·  "+heading.Text;
    footerOptions.Visible=preview.Visible=!easy&&page!=5;
    run.Visible=false;
    selectionInfo.Left=page==3?1:203;selectionInfo.Width=page==3?780:579;
    selectionInfo.TextAlign=page==3?ContentAlignment.MiddleLeft:ContentAlignment.MiddleRight;
    ResumeLayout(false);
    if(index==4)Sync();else UpdateButtons();
    Status(page==5?"닫기를 누르면 런처로 돌아갑니다.":page==4?"게임 파일을 이 창에 끌어 놓아도 됩니다.":page==3?"원본을 백업한 뒤 선택한 값만 저장합니다.":"자동 점검을 준비합니다.");
    if(index!=4)PlanCheck();
  }
  void UpdateButtons(){
    if(!joined||Busy)return;
    if(easy){UpdateEasy();return;}
    apply.Kind=0;apply.Invalidate();apply.AccessibleName=null;
    apply.glyph=page==6||page==5?"tick":"ok";
    preview.glyph=page==6?"refresh":"check";
    preview.Text=page==6?"새로고침":page==3?"미리보기":"재점검";
    if(page==6) {
      int n=SelectionIds().Length;
      apply.Text="선택 적용";apply.Enabled=!versionCheck&&n>0;preview.Enabled=!versionCheck;
      selectionInfo.Text=versionCheck?"설치된 버전과 최신 버전을 확인합니다.":n==0?"설치하거나 복구할 항목을 선택하세요.":n+"개 선택   ·   변경하는 파일은 먼저 백업합니다.";
      return;
    }
    if(page==3){WorldButtons();return;}
    apply.Text=page==4?"연결 저장":"간편 설치";
    apply.Enabled=page!=4||HasGame;
    preview.Enabled=page!=4||HasGame;
    selectionInfo.Text=page==4?"저장할 때는 게임을 닫아 주세요.":"";
  }
  void SetBusy(WorkReport w) {
    InvalidateCheck();
    panels[page].Visible=guide.Enabled=preview.Enabled=preview.Visible=apply.Enabled=footerOptions.Visible=false;
    SizeHub(true);
    Activity.Reset(titles[page]+"   /   진행 상황");
    Activity.Visible=true;Activity.BringToFront();BeginWork(w,true);
  }
  void Unlock(){
    EndWork();Activity.Visible=false;
    SizeHub(false);
    panels[page].Visible=!easy;guide.Enabled=preview.Enabled=apply.Enabled=true;
    footerOptions.Visible=preview.Visible=!easy&&page!=5;
    UpdateButtons();
    if(versionCheck&&(easy||page==6))PlanCheck();
  }
}
