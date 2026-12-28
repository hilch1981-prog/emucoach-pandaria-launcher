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
    B(top,"ZIP 설치","get",2,494,78,123,40,()=>InstallZip(null),14);
    B(top,"게임 받기","pc",2,623,78,142,40,()=>Browse(Package.ClientUrl),14);
    local=C(p,"내 서버로 연결","Config.wtf의 접속 주소를 이 PC로 설정",true,0,139,383,72);
    language=C(p,"한국어로 실행","koKR 자료를 확인하고 언어를 변경",false,397,139,383,72);
    var ko=Box(p,0,225,780,50,Design.Bar);
    koPath=PathLabel(ko,null,"보유한 한국어 자료가 있으면 Data\\koKR 폴더를 선택하세요.",15,7,542,36);
    B(ko,"한글 자료 선택","folder",3,565,5,203,40,()=>ChooseKo(null),14);
    gm=C(p,"GM 미니바","GM 계정용 한글 명령 도구 모음",true,0,289,383,72);
    chat=C(p,"봇 대화 애드온","내 화면에 퀘스트 기반 채팅을 표시",true,397,289,383,72);
    L(p,"다운로드 링크는 enUS ZIP입니다. 한글 음성과 화면에는 같은 빌드의 koKR 게임 자료가 필요합니다.",0,372,780,27,14,Ui.Gold);
    L(p,"계정, 그래픽, 키 설정은 유지합니다. 기존 애드온은 이전 버전이거나 파일이 빠졌을 때만 갱신합니다.",0,400,780,27,14,Ui.Quiet);
    language.Checked=game!=null&&Language.Installed(Path.GetDirectoryName(game));
  }
  void Help(Panel p){
    string[] titles={"서버 준비","패치와 AI","게임 연결","접속과 종료"};
    string[] notes={
      "서버 파일 두 개를 받은 뒤 ‘설치 위치 변경’에서 압축을 풉니다.\n설치된 서버가 있다면 MOPPREMIUM을 선택하세요.",
      "간편 설치에서 위치를 확인하고 시작하세요. AI 모델은 약 1.5 GB입니다.\n월드는 종료 충돌을 수정한 worldserver_patched.exe로만 켜집니다.",
      "기존 Wow-64.exe를 고르거나 ‘게임 받기’ 후 ‘ZIP 설치’를 누르세요.\n영문판에서 한글을 쓰려면 보유한 18414용 Data\\koKR 폴더를 선택하세요.",
      "‘계정 생성’에서 이름과 비밀번호를 넣으세요. GM이 필요할 때만 체크하세요.\n기존 이름을 입력하면 GM 권한을 주거나 회수할 수 있습니다. 적용 후 다시 로그인하세요."
    };
    for(int i=0;i<4;i++){
      int y=i*77;
      var row=Box(p,0,y,780,68,Design.Card);
      L(row,"0"+(i+1),13,8,42,51,19,Ui.Gold,true);
      L(row,titles[i],55,8,104,51,15,Ui.White,true);
      L(row,notes[i],162,5,604,57,14,Design.Clear);
    }
    L(p,"백업은 KO_Patch\\backup 아래에 적용 시각별로 저장합니다. 복구할 때는 서버와 게임을 먼저 종료하세요.",0,309,780,30,14,Ui.Quiet);
    Link(p,"서버 파일 받기",0,352,137,()=>Browse(Package.ServerUrl));
    Link(p,"게임 받기",144,352,115,()=>Browse(Package.ClientUrl));
    Link(p,"모델 페이지",270,352,124,()=>Browse(Package.ModelUrl));
    Link(p,"백업 폴더",398,352,117,OpenBackup);
    Link(p,"복구 안내",522,352,127,RestoreHelp);
    Link(p,"작업 기록",655,352,125,()=>ViewText(Path.Combine(root,@"KO_Patch\ko_patch_log.txt")));
    L(p,"단축키     F1   사용 안내        F5   점검        Ctrl + I   간편 설치        Ctrl + U   업데이트        Ctrl + N   계정 생성",0,393,780,30,14,Ui.Gold);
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
    model=p;aiEnabled.Checked=true;Sync();
  }
  void WorldFile(){
    var p=FilePick("월드 파일 선택","8.1 월드 파일|*.7z;worldserver_patched.exe",world??Discovery.Downloads);
    if(p==null)return;
    if(p.EndsWith(".7z",SafeFiles.Ci)&&!Package.World.Size(p))throw new InvalidDataException("월드 압축 파일 크기가 다릅니다.");
    world=p;Sync();Status("월드 파일을 선택했습니다. 설치 전에 확인합니다.");
  }
  void PickGame(){
    var p=FilePick("판다리아 5.4.8 게임 실행 파일","게임 실행 파일|Wow-64.exe;Wow.exe;Mists of Pandaria.exe",game??Path.GetDirectoryName(root));
    if(p!=null)GameChosen(p);
  }
  void GameChosen(string p){
    if(!Discovery.ValidExe(p))throw new IOException("빌드 18414 게임 실행 파일과 Data 폴더가 필요합니다.");
    fetched=0;game=p;source=null;language.Checked=Language.Installed(Path.GetDirectoryName(game));quickClient.Checked=true;
    Sync();Status(easy?"게임 확인 완료  ·  설치 후 시작을 눌러 주세요.":"게임 경로 선택 완료  ·  연결 저장을 눌러 주세요.");
  }
  void ChooseKo(string existing){
    var p=existing??Folder("같은 버전의 한글판 게임 또는 Data\\koKR 폴더를 선택하세요.",game==null?Path.GetDirectoryName(root):Path.GetDirectoryName(game));
    if(p==null)return;
    string src=Language.Source(p);
    if(src==null)throw new InvalidDataException("koKR 파일 24개가 모두 있는 빌드 18414용 한글 폴더가 필요합니다.");
    source=src;language.Checked=true;Sync();Status("보유한 한국어 자료를 선택했습니다.");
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
  async void InstallZip(string path){
    if(Busy)return;
    try {
      if(path==null){
        path=Discovery.Archive(Package.Client,root);
        if(path==null||!Confirm("다운로드한 게임 ZIP을 찾았습니다.\n\n"+path+"\n\n이 파일로 설치할까요?"))
          path=FilePick("게임 다운로드가 끝난 ZIP 파일 선택","게임 ZIP|*.zip",Discovery.Downloads);
      }
      if(path==null)return;
      if(!Package.Client.Size(path))throw new InvalidDataException("게임 ZIP 크기가 다릅니다. 제공된 enUS Repack v4 다운로드를 완료하세요. 다른 게임은 직접 압축을 풀고 파일 선택을 이용하세요.");
      string parent=Folder("게임 설치 상위 폴더를 선택하세요. Pandaria-18414 폴더가 생성됩니다.",Path.GetDirectoryName(root));
      if(parent==null)return;
      if(!Confirm("게임 파일을 검사하고 새 폴더에 압축을 풀까요?\n\n"+Path.Combine(parent,"Pandaria-18414")+"\n\n압축 크기는 24.1 GB입니다. 필요한 여유 공간은 ZIP 검사 후 계산합니다."))return;
      var w=new WorkReport();SetBusy(w);
      string file=await Task.Run(()=>Install.Client(path,parent,w));
      GameChosen(file);
      Status(easy?"압축 해제 완료  ·  설치 후 시작을 눌러 주세요.":"압축 해제 완료  ·  접속 설정을 저장하세요.",100);
    }catch(Exception x){Error(x);}finally{if(Busy)Unlock();}
  }
  void Switch(){
    if(Busy)return;
    using(var f=new Welcome(root)) {
      if(f.ShowDialog(this)!=DialogResult.OK)return;
      if(ServerFiles.SamePath(f.Selected,root)){if(f.SelectedWorld!=null)world=f.SelectedWorld;Sync();return;}
      SwitchRoot=f.Selected;SwitchWorld=f.SelectedWorld;Close();
    }
  }
  void Sync(){
    if(!joined)return;
    PlanCheck();
    SetPath(serverPath,root,"");
    if(rt.WorldProblem==null){worldBrief.Text="worldserver_patched.exe    ·    종료 수정본 r1 확인";worldBrief.ForeColor=Ui.Teal;Tips.SetToolTip(worldBrief,rt.World.PathName);}
    else SetPath(worldBrief,world,"worldserver_patched.7z를 다운로드한 뒤 지정하세요.");
    bool ok=Discovery.ValidExe(game);
    SetPath(gameBrief,game,"게임 연결에서 클라이언트를 먼저 준비할 수 있습니다.");
    SetPath(gameFull,game,"게임을 찾지 못했습니다. 자동 찾기 또는 파일 선택을 이용하세요.");
    bool kr=ok&&Language.Installed(Path.GetDirectoryName(game));
    gameMeta.Text=ok?"빌드 18414    ·    "+(kr?"koKR 자료 24개 감지":"한국어 자료 확인 필요"):"연결 대기";
    gameMeta.ForeColor=kr?Ui.Teal:Ui.Gold;
    SetPath(koPath,source??(kr?Language.Folder(Path.GetDirectoryName(game)):null),"영문판이라면 보유 중인 Data\\koKR 폴더를 선택하세요.");
    quickClient.Detail=!ok?"게임 연결에서 실행 파일 또는 ZIP 선택":(kr||source!=null?"한글 확인 · ":"언어 유지 · ")+"로컬 접속 · 애드온 2종";
    quickClient.Invalidate();
    bool installed=Package.Model.Size(Kanana.Target(root));
    bool active=rt.Get("PlayerBots.AI.Enabled")=="1" && rt.Get("PlayerBots.AI.Model").Equals(Core.Model,SafeFiles.Ci);
    bool loaded=active&&ModelLog.Loaded(rt);
    modelBadge.Text=installed?(loaded?"월드에서 로드 완료":active?"모델 감지    ·    AI 설정 켜짐":"모델 감지    ·    AI 미사용"):"모델 설치 필요";
    modelBadge.ForeColor=active&&installed?Ui.Teal:Ui.Gold;
    modelStatus.Text=loaded?"현재 월드의 서버 로그에서 KANANA 초기화 성공을 확인했습니다.":installed?"적용 또는 점검 시 SHA-256을 검사해 같은 파일을 다시 받지 않습니다.":"자동 다운로드 또는 보유한 모델 파일 선택 중 편한 방법을 이용하세요.";
    SetPath(modelLocation,model,installed?"기존 모델 우선 사용  ·  오류 시 다시 받기":"자동 다운로드  ·  Hugging Face에서 받기");
    quickAi.Detail=installed?"설치된 모델 검증 · 한국어 귓속말 설정":"모델 설치와 귓속말 설정  ·  약 1.5 GB";
    quickAi.Invalidate();UpdateButtons();
  }
  void ShowPage(int index){
    if(Busy)return;
    easy=index==0;
    if(index==7)index=0;
    easyCurrent=false;
    page=index;
    SuspendLayout();
    SizeHub(false);
    for(int i=0;i<panels.Length;i++){panels[i].Visible=!easy&&i==index;nav[i].Chosen=i==index;nav[i].Invalidate();}
    heading.Text=easy?"간편 설치":labels[index];subhead.Text=easy?"서버와 게임을 자동으로 찾습니다. 위치만 확인하고 시작하세요.":prompts[index];guide.Visible=page!=5;
    ResumeLayout(false);
    Text=easy?"판다리아  ·  간편 설치":"판다리아  ·  설정 및 관리";
    footerOptions.Visible=!easy&&page!=5;
    preview.Visible=!easy&&page!=5;
    run.Visible=page<=3;
    UpdateButtons();
    InvalidateCheck();
    if(page==6){ShowUpdates();return;}
    Status(page==5?"닫기를 누르면 런처로 돌아갑니다.":page==4?"게임 파일을 이 창에 끌어 놓아도 됩니다.":page==3?"원본을 백업한 뒤 선택한 값만 저장합니다.":"자동 점검을 준비합니다.");
    PlanCheck();
  }
  void UpdateButtons(){
    if(!joined||Busy)return;
    if(easy){UpdateEasy();return;}
    apply.AccessibleName=null;
    preview.Text=page==6?"새로고침":"재점검";
    if(page==6) {
      int n=releaseChoices.Values.Count(c=>c.Checked&&c.Enabled);
      apply.Text="선택 적용";apply.Enabled=n>0;preview.Enabled=true;
      selectionInfo.Text=n==0?"설치하거나 복구할 항목을 선택하세요.":n+"개 선택   ·   적용 예정 내용을 먼저 확인합니다.";
      return;
    }
    if(page==3)ReadValues(false);
    bool on=run.Checked&&page<4;
    apply.Text=page==0?(on?"설치 후 시작":"선택 설치"):page==1?"한글 패치 적용":page==2?(aiEnabled.Checked?"AI 설치 · 적용":"AI 끄기"):page==3?"변경 저장":page==4?"연결 저장":"간편 설치";
    apply.Enabled=page==3?draft.Count>0:page!=4||Discovery.ValidExe(game);
    preview.Enabled=page!=4||Discovery.ValidExe(game);
    selectionInfo.Text=page==4?"게임을 켠 상태에서는 점검만 가능합니다. 저장 전에는 게임을 닫아 주세요.":page==3?draft.Count+"개 변경  ·  "+(on?"저장 후 자동 시작":"저장 후 서버 종료 유지"):
      page==2&&!aiEnabled.Checked?"대화 기능만 끄고 모델은 보관합니다.":on?"변경이 필요할 때만 종료하고 적용 후 서버를 켭니다.":"서버 변경 시 정상 종료 후 꺼진 상태로 둡니다.";
  }
  void SetBusy(WorkReport w) {
    InvalidateCheck();
    foreach(Control item in rail.Controls)if(item is Button)item.Enabled=false;
    panels[page].Visible=guide.Enabled=preview.Enabled=apply.Enabled=footerOptions.Visible=false;
    SizeHub(true);
    Activity.Reset(titles[page]+"   /   진행 상황");
    Activity.Visible=true;Activity.BringToFront();BeginWork(w,true);
  }
  void Unlock(){
    EndWork();Activity.Visible=false;
    foreach(Control item in rail.Controls)if(item is Button)item.Enabled=true;
    SizeHub(false);
    panels[page].Visible=!easy;guide.Enabled=preview.Enabled=apply.Enabled=true;
    footerOptions.Visible=!easy&&page!=5;
    UpdateButtons();
  }
}
