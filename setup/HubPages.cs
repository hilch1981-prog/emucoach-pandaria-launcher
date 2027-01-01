using System;
using System.Drawing;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Diagnostics;
using System.Threading.Tasks;

sealed partial class Hub {
  Panel clientIdentity;
  Label clientEdition;
  Btn newKoreanGame;
  void Client(Panel p){
    var top=Box(p,0,0,780,125,Design.Card);
    L(top,"Wow.exe  ·  32비트 실행",17,6,293,34,17,Ui.White,true);
    gameMeta=L(top,"",313,9,447,30,14,Ui.Teal,true);gameMeta.TextAlign=ContentAlignment.MiddleRight;
    gameFull=PathLabel(top,game,"연결된 게임이 없습니다. 자동으로 찾거나 직접 선택하세요.",17,41,742,31);
    B(top,"자동 찾기","check",2,13,78,128,40,FindGame,14);
    B(top,"파일 선택","folder",3,147,78,128,40,PickGame,14);
    B(top,"일반판 찾기","check",3,282,78,186,40,()=>SearchGame(true),14);
    B(top,"게임 오류 기록","log",2,570,78,195,40,GameErrors,14);
    local=C(Box(p,0,139,383,72,Design.Card),"내 서버로 연결","게임의 접속 주소를 이 PC로 설정",true,2,2,379,68);
    var localeBox=Box(p,397,139,383,72,Design.Card);
    L(localeBox,"게임 언어",16,4,125,32,16,Ui.White,true);
    koStatus=L(localeBox,"",143,4,223,32,16,Design.Sub,true);
    koStatus.Name="clientLanguageStatus";koStatus.TextAlign=ContentAlignment.MiddleRight;
    koDetail=L(localeBox,"",16,34,351,31,14,Design.Sub);
    koRecovery=Box(p,0,225,780,50,Design.Bar);
    koRecovery.Name="clientLanguageRecovery";koRecovery.Visible=false;
    koPath=PathLabel(koRecovery,null,"한글판 게임 폴더를 선택하세요.",15,7,421,36);
    B(koRecovery,"한글 자료 찾기","check",2,446,5,161,40,FindKo,14);
    B(koRecovery,"폴더 선택","folder",3,613,5,155,40,()=>ChooseKo(null),14).AccessibleName="한글 자료 폴더 선택";
    clientHelp=Box(p,0,225,780,126,Design.Card);
    L(clientHelp,"게임 설정 안내",17,9,744,30,16,Interior.Gold,true);
    koNote=L(clientHelp,"",17,43,744,30,15,Design.Clear);
    L(clientHelp,"변경 전에는 기존 Config.wtf를 백업합니다. 게임을 종료한 뒤 저장하세요.",17,77,744,31,14,Design.Sub);
    clientIdentity=Box(p,0,363,780,58,Design.Card);
    clientEdition=L(clientIdentity,"",17,7,740,44,14,Design.Clear);
    clientEdition.Name="gameSource";
    newKoreanGame=B(clientIdentity,"한국어판 설치","get",2,609,9,156,40,()=>NewInstall(false,null,null),14);
    newKoreanGame.AccessibleDescription="기존 폴더를 남기고 새 폴더에 설치합니다. 설치 시작 전에 경로를 확인하세요.";
    local.CheckedChanged+=(s,e)=>{if(page==4)PlanCheck();};
  }
  void ClientLanguage(string state,Color color,string detail,string note,bool recovery){
    if(koStatus==null)return;
    koStatus.Text=state;koStatus.ForeColor=color;koDetail.Text=detail;koNote.Text=note;
    koStatus.AccessibleName="게임 언어  "+state;
    Tips.SetToolTip(koStatus,detail);
    clientHelp.Top=recovery?289:225;
    clientIdentity.Visible=!recovery;
    koRecovery.Visible=recovery;
    if(recovery)SetPath(koPath,source,"한글판이 있으면 선택하세요. 없으면 자동으로 받습니다.");
  }
  void ClientLanguagePending(){
    clientCheckPending=HasGame;
    ClientSource(clientCheckPending);
    if(!clientCheckPending){
      ClientLanguage("게임 선택 대기",Ui.Quiet,"빌드 18414의 게임을 선택하세요.",
        "게임 실행 파일을 선택하거나 이 화면에 끌어 놓으면 한글 자료를 확인합니다.",false);
    }else ClientLanguage("확인 중…",Design.Sub,"한국어 파일과 설정을 확인하고 있습니다.",
       "한글 자료가 확인되면 표시 언어와 설치 언어를 한국어로 맞춥니다.",source!=null);
  }
  void ClientSource(bool checking){
    newKoreanGame.Visible=!checking;
    clientEdition.Width=checking?740:579;
    clientEdition.Text=checking?"선택한 게임의 실행 파일 확인 중…":
      !HasGame?"한국어판을 새로 설치하거나 위에서 보유한 게임을 선택하세요.":
      "기존 MPQ 패치를 유지합니다. 새 한국어판은 별도 폴더에 설치합니다.";
    clientEdition.ForeColor=Design.Clear;
    Tips.SetToolTip(clientEdition,clientEdition.Text);
  }
  void ClientLanguageResult(Core job){
    clientCheckPending=false;
    if(job.KoreanCustom>0){
      ClientLanguage("복구 확인 필요",Ui.Red,"비었거나 미완료인 파일 "+job.KoreanCustom+"개  ·  변경 전",
        "‘연결 저장’을 눌러 복구할 목록을 확인하세요. 동의하면 기존 파일을 백업한 뒤 복구합니다.",true);
    }else if(job.KoreanDownloads>0){
      ClientLanguage("한국어 설치 예정",Ui.Gold,"받을 파일 "+job.KoreanDownloads+"개  ·  약 "+KoreanMedia.Amount(job.KoreanTransfer),
        "‘연결 저장’에서 받을 용량을 확인하세요. 화면과 음성 파일을 모두 확인한 뒤 한국어로 바꿉니다.",true);
    }else if(job.KoreanFilesPending>0){
      ClientLanguage("한국어 적용 예정",Ui.Gold,"확인한 자료 "+job.KoreanFilesPending+"개  ·  다운로드 없음",
        "‘연결 저장’을 누르면 필요한 파일만 복사한 뒤 표시 언어와 설치 언어를 한국어로 설정합니다.",source!=null);
    }else if(job.KoreanSettingsPending){
      ClientLanguage("한국어 적용 예정",Ui.Gold,"한글 자료 확인  ·  언어 설정만 변경",
        "‘연결 저장’을 누르면 기존 자료를 그대로 사용하고 게임 언어를 한국어로 설정합니다.",false);
    }else{
      ClientLanguage("한국어 적용됨",Ui.Teal,"표시 언어와 설치 언어 모두 한국어입니다.",
        "한글 파일과 언어 설정을 확인했습니다. 기존 MPQ는 원본과 달라도 유지합니다.",false);
    }
  }
  void ClientLanguageFailed(Exception error){
    clientCheckPending=false;
    bool data=error.Message.Contains("한국어")||error.Message.Contains("한글")||error.Message.Contains(".MPQ");
    ClientLanguage("확인 실패",Ui.Red,data?"한글 자료를 다시 확인하세요.":"게임 파일과 설정을 확인하세요.",
      data?"‘재점검’ 후 연결을 저장하면 다시 시도합니다. 보유한 한글판 폴더도 선택할 수 있습니다.":
        "게임을 종료하고 ‘재점검’을 누르면 문제를 확인할 수 있습니다.",data||source!=null);
    Tips.SetToolTip(koStatus,error.Message);
  }
  void Help(Panel p){
    string[] titles={"서버 준비","패치와 AI","게임 연결","접속과 종료"};
    string[] notes={
      "새 설치는 여유 공간 50 GB 이상이 필요합니다.\n이미 받은 7z는 풀지 말고 함께 끌어 놓으세요.\n한도 초과 시 받은 파일은 두고 나중에 시도하세요.",
      "로컬 AI 모델은 약 1.5 GB입니다.\n한글 패치는 서버에 자동으로 적용됩니다.\n월드는 worldserver_patched.exe로 켭니다.",
      "‘클라이언트 설치’로 한국어판을 설치합니다.\n기존 18414 게임은 ‘폴더 선택’으로 연결하세요.\n한국어 자료와 애드온 3종을 자동으로 받습니다.",
      "서버를 켜고 ‘게임 시작’이 활성화되면 누르세요.\n처음에는 ‘계정 생성’에서 계정을 만드세요.\n게임을 종료한 후 ‘서버 끄기’를 누르세요."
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
    B(p,"게임 설치","controller",2,150,330,115,41,()=>NewInstall(false,null,null),14);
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
  void GameErrors(){
    if(!HasGame){Info("먼저 빌드 18414 게임을 선택하세요.");return;}
    string dir=Path.Combine(Path.GetDirectoryName(game),"Errors");
    string note=GameConnection.ErrorFiles(game)+"\n\n게임 종료 시각과 기록 시각을 비교해 주세요. 기록만으로 오류 원인을 단정할 수 없습니다.\n캐시와 설정은 삭제하지 않습니다.";
    if(!Directory.Exists(dir)){Info(note);return;}
    SafeFiles.NoLinks(Path.GetDirectoryName(game),dir);
    if(Confirm(note+"\n\n이 게임의 Errors 폴더를 열까요?"))Browse(dir);
  }
  void PickGame(){
    var p=FilePick("판다리아 5.4.8 · Wow.exe 선택","32비트 게임 실행 파일|"+Discovery.GameExe,game??Path.GetDirectoryName(root));
    if(p!=null)GameChosen(p);
  }
  void GameChosen(string p){
    var selected=Discovery.ClientAt(p);
    if(selected==null)throw new IOException(Discovery.MissingGameExe);
    game=selected;source=null;
    Sync();Status(easy?"게임 경로를 선택했습니다. 파일을 확인합니다.":"게임 경로 선택 완료  ·  연결 저장을 눌러 주세요.");
  }
  void ChooseKo(string existing){
    var p=existing??Folder("같은 버전의 한글판 게임 폴더를 선택하세요.",game==null?Path.GetDirectoryName(root):Path.GetDirectoryName(game));
    if(p==null)return;
    string target=HasGame?Language.Folder(Path.GetDirectoryName(game)):null;
    string src=Language.Supplement(p,target);
    if(src==null)throw new InvalidDataException(Language.Missing(p,target));
    source=src;Sync();Status("한글 자료 선택  ·  ‘연결 저장’ 전에 실제 파일을 확인합니다.");
  }
  async void FindKo(){
    if(Busy)return;
    var w=new WorkReport();SetBusy(w);Status("이 PC의 18414용 한글 자료를 찾고 있습니다.",-1);
    string chosen=null;
    try{
      var matches=await Task.Run(()=>Language.FindSources(root,game,w));
      w.Check();
      if(matches.Length==0){
        Info("다른 한글판 게임을 찾지 못했습니다.\n\n‘연결 저장’을 누르면 필요한 한국어 파일을 받습니다. 갖고 있는 한글판이 있다면 게임 폴더를 직접 선택해도 됩니다.");
        Status("다른 한글 자료를 찾지 못했습니다.");
      }else chosen=PickList(matches,"한글 자료 선택  ·  저장 전에 파일 확인");
      if(matches.Length>0&&chosen==null)Status("한글 자료 선택을 취소했습니다.");
    }catch(Exception x){Error(x);}finally{Unlock();}
    if(chosen!=null)try{ChooseKo(chosen);}catch(Exception x){Error(x);}
  }
  void FindGame(){SearchGame(false);}
  internal void FindAlternate(){if(!IsDisposed&&page==4&&!Busy)SearchGame(true);}
  async void SearchGame(bool standard){
    if(Busy)return;
    var labels=standard?new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase):null;
    int authPort=rt.Problem==null?rt.Auth.Port:0;
    var w=new WorkReport();SetBusy(w);Status("판다리아 5.4.8 게임을 찾고 있습니다.",-1);
    try {
      string[] live=new string[0];
      if(standard){
        live=await Task.Run(()=>Discovery.RunningAlternatives(game,w,labels,authPort));
        w.Check();
        if(live.Length!=0){
          bool more=false;
          string active=PickList(live,"실행 중인 게임 폴더  ·  Wow.exe 연결",true,labels,()=>more=true);
          if(!more){
            if(active==null){Status("선택을 취소했습니다. 기존 게임을 유지합니다.");return;}
            GameChosen(active);
            if(page==4)clientCheckPending=true;
            Status("게임을 종료한 뒤 ‘연결 저장’을 누르세요.");
            return;
          }
          labels.Clear();Status("다른 설치 위치도 찾고 있습니다.",-1);
        }
      }
      var all=await Task.Run(()=>{
        string first=Discovery.Game(root);
        var results=Discovery.Scan(true,null,w);
        var matches=live.Concat(new[]{first}).Concat(results).Where(c=>c!=null).Distinct(StringComparer.OrdinalIgnoreCase);
        return standard?Discovery.Alternatives(game,matches,w,labels,authPort):matches.ToArray();
      });
      w.Check();
      if(standard&&all.Length==0){
        Info("다른 일반판을 찾지 못했습니다. 기존 연결을 유지합니다.\n\n빌드 18414의 32비트 Wow.exe가 있다면 ‘파일 선택’을 누르세요. 새 한국어판은 ‘간편 설치 → 클라이언트 설치’에서 별도 폴더에 설치할 수 있습니다. 로그인 호환 여부는 게임에서 확인하세요.");
        Status("기존 게임 연결을 유지합니다.");return;
      }
      string p=PickList(all,standard?"다른 게임 선택  ·  로그인 호환 여부는 접속 후 확인":"빌드 18414 게임 선택",standard,labels);
      if(p!=null){
        GameChosen(p);
        if(page==4)clientCheckPending=true;
        if(standard)Status("다른 게임을 선택했습니다. 경로 확인 후 ‘연결 저장’을 누르세요.");
      }else Status("선택을 취소했습니다. 기존 게임을 유지합니다.");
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
      if(dlg.KeptClient){
        Status("한국어판 설치 완료  ·  기존 게임 연결 유지",100);
        Info("한국어 게임과 애드온 3종을 설치했습니다. 기존 게임으로 계속 실행합니다.\n\n새 게임을 사용하려면 ‘폴더 선택’에서 아래 폴더를 선택하세요.\n"+Path.GetDirectoryName(dlg.Installed));
        PlanCheck();return;
      }
      GameChosen(dlg.Installed);
      home.ResetView();
      Status(Language.Installed(Path.GetDirectoryName(game))?"한국어 게임과 애드온 3종 설치 완료":Core.MissingLanguage,100);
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
    string path,profileNote=null;
    try{
      Status("폴더와 빌드 버전을 확인합니다.",-1);
      path=await ResolveFolder(server,folder,w);
      if(path==null)return;
      if(!server){
        if(InstallState.CheckGameFiles(path,false)!=Present.Yes)throw new IOException("빌드 18414의 32비트 Wow.exe와 게임 공통 자료가 있는 폴더를 선택하세요.");
        profileNote=await Task.Run(()=>Core.LinkProfile(root,path,w,true,0,null,()=>Invoke(new Action(NoCancel))));
        home.ResetView();
      }
    }finally{Unlock();}
    if(!server){
      GameChosen(path);Status(profileNote??"한국어와 이 PC의 접속 주소를 확인했습니다.",100);return;
    }
    if(ServerFiles.SamePath(path,root)){Sync();Status("현재 서버 폴더를 확인했습니다.",100);return;}
    SwitchRoot=path;SwitchWorld=Discovery.WorldSource(path);Close();
  }
  void Sync(){
    if(!joined)return;
    if(gameFull!=null){
    bool ok=HasGame;
    SetPath(gameFull,game,"Wow.exe를 찾지 못했습니다. 자동 찾기 또는 파일 선택을 이용하세요.");
    string connection="";
    bool remote=false;
    if(ok)try{
      remote=ServerChoice.Selected(root,game)!="";
      connection=remote?"다른 서버 선택 · 홈의 ‘접속 서버’에서 변경":GameConnection.Read(game).Summary(rt.Auth.Port);
    }catch(Exception){connection="접속 설정 확인 불가";}
    if(local!=null){
      if(remote&&local.Checked)local.Checked=false;
      if(!remote&&!local.Enabled)local.Checked=true;
      local.Enabled=!remote;
    }
    gameMeta.Text=ok?connection:"연결 대기";
    gameMeta.ForeColor=ok&&connection.StartsWith("로컬 주소")?Ui.Teal:Ui.Gold;
    Tips.SetToolTip(gameMeta,gameMeta.Text);
    }
    // The file finder can finish while the activity pane still owns the page.
    if(page==4&&Busy)clientCheckPending=true;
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
    if(page==3&&botsOnly)BotHead();
    Text="판다리아  ·  "+heading.Text;
    if(!TopLevel)home.PageTitle(this,page);
    footerOptions.Visible=preview.Visible=!easy&&page!=5;
    run.Visible=false;
    selectionInfo.Left=page==3?1:203;selectionInfo.Width=page==3?780:579;
    selectionInfo.TextAlign=page==3?ContentAlignment.MiddleLeft:ContentAlignment.MiddleRight;
    ResumeLayout(false);
    if(index==4){ClientLanguagePending();Sync();}else UpdateButtons();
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
    selectionInfo.Text=page==4?"‘연결 저장’에서 적용 내용을 먼저 확인할 수 있습니다.":"";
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
    if((page==4&&clientCheckPending)||(versionCheck&&(easy||page==6)))PlanCheck();
  }
}
