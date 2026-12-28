using System;
using System.Globalization;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows.Forms;
using System.Threading.Tasks;

sealed partial class Hub : Studio {
  internal string SwitchRoot,SwitchWorld;
  readonly Main home;
  readonly ServerRuntime rt;
  readonly string root;
  string game,model,source,world;
  readonly Panel[] panels=new Panel[7];
  readonly NavItem[] nav=new NavItem[7];
  const int PageWidth=780;
  readonly string[] titles={"빠른 설치","한글 패치","AI 대화","월드 설정","클라이언트","사용 안내","GitHub 업데이트"};
  readonly string[] labels={"빠른 설치","한글 패치","KANANA 한국어 대화","월드 설정","게임 설치와 연결","처음부터 게임 접속까지","GitHub 업데이트"};
  readonly string[] glyphs={"ok","world","ai","conf","pc","log","get"};
  readonly string[] prompts={
    "설치 위치를 확인하고 필요한 기능을 고르세요. 이미 적용된 항목은 건너뜁니다.",
    "GitHub에서 최신 8.1용 자료를 받습니다. DB를 변경하기 전에 원본을 백업합니다.",
    "서버 PC에서 실행되는 봇 대화 모델입니다. 게임에서 봇에게 한국어로 귓속말을 보내세요.",
    "직접 바꾼 값만 저장합니다. 적용 전에 변경 내용을 확인할 수 있습니다.",
    "판다리아 5.4.8 빌드 18414 전용입니다. 게임을 종료한 뒤 설정을 적용하세요.",
    "처음 설치하거나 기존 서버를 연결할 때 필요한 내용을 모았습니다.",
    "EmuCoach 8.1 전용 정식 릴리즈입니다. 적용할 항목을 선택하거나 런처의 갱신을 누르세요."
  };
  Label heading,subhead,serverPath,gameBrief,worldBrief,gameFull,gameMeta,koPath,modelStatus,modelLocation,selectionInfo,modelBadge;
  Panel rail,footerOptions;
  Btn apply,preview,guide;
  Choice quickKo,quickAi,quickExtras,quickClient,aiEnabled,language,local,gm,chat;
  CheckBox run;
  int page;
  bool initial,joined;
  Bitmap art;
  readonly Dictionary<string,Choice> parts=new Dictionary<string,Choice>();
  readonly Dictionary<string,Control> editors=new Dictionary<string,Control>();
  readonly Dictionary<string,string> originals=new Dictionary<string,string>();
  readonly Dictionary<string,string> draft=new Dictionary<string,string>();
  string[] koParts={"ko","names","botfix","zones","guild","ah"};
  string[] extraParts={"zones","guild","ah"};
  internal Hub(Main owner,int index):base("판다리아  ·  통합 설치와 설정",1060,666){
    home=owner;rt=owner.Server;root=rt.Root;game=owner.SelectedGame;
    initial=owner.LooksNew();world=Main.InitialWorld??Discovery.WorldSource(root);
    if(!Package.Model.Size(Kanana.Target(root)))model=Discovery.Archive(Package.Model,root);
    rail=Box(this,0,0,216,666,Design.Nav);
    art=new Bitmap(216,155);
    using(var g=Graphics.FromImage(art)){
      g.Clear(Design.Nav);Design.Art(g,new Rectangle(0,0,216,155));
      Ui.T(g,"판다리아",21,58,174,53,36,Ui.White,true,TextFormatFlags.Left,"Batang");
      Ui.T(g,"통합 런처    /    "+LauncherUpdate.Label,25,107,180,26,14,Ui.Gold,true);
    }
    rail.BackgroundImage=art;rail.BackgroundImageLayout=ImageLayout.None;
    Disposed+=(s,e)=>art.Dispose();
    for(int i=0;i<nav.Length;i++){
      int k=i;
      nav[i]=Put(rail,new NavItem(titles[i],glyphs[i]),11,155+49*(i==6?5:i==5?6:i),194,44);
      nav[i].Click+=(s,e)=>ShowPage(k);
      panels[i]=Box(this,248,104,PageWidth,434,Design.Canvas);panels[i].Visible=false;
    }
    Box(rail,22,509,172,1,Design.Line);
    L(rail,"EMUCOACH  8.1",24,526,179,26,14,Ui.Gold,true);
    L(rail,"5.4.8     /     18414",24,552,180,26,14,Ui.Quiet);
    B(rail,"설치 위치 변경","folder",3,17,597,182,44,Switch,14);
    heading=L(this,"",246,18,601,46,29,Ui.White,true);
    subhead=L(this,"",248,65,794,27,15,Ui.Quiet);
    guide=B(this,"사용 안내","log",3,897,26,130,40,()=>ShowPage(5),14);
    Box(this,248,545,780,1,Design.Line);
    footerOptions=Box(this,245,549,786,46,Design.Canvas);
    run=Put(footerOptions,new CheckBox{Text="적용 후 서버 켜기",Checked=true,ForeColor=Design.Clear,Font=Ui.F(15,true),Cursor=Cursors.Hand},4,4,195,37);
    run.CheckedChanged+=(s,e)=>UpdateButtons();
    selectionInfo=L(footerOptions,"",203,5,579,34,14,Design.Sub);
    selectionInfo.TextAlign=ContentAlignment.MiddleRight;
    Footer(248,604,370);
    preview=B(this,"점검","check",2,626,598,107,49,()=>Do(false),15);
    apply=B(this,"적용하기","ok",0,742,596,174,53,()=>Do(true),16);
    CloseButton=B(this,"닫기","back",3,925,598,103,49,StopOrClose);
    Quick(panels[0]);Korean(panels[1]);Ai(panels[2]);World(panels[3]);Client(panels[4]);Help(panels[5]);ReleasePage(panels[6]);
    Activity=Put(this,new ActivityView{Visible=false},248,104,PageWidth,434);
    joined=true;
    Sync(); ShowPage(index);
    KeyDown+=(s,e)=>{
      if(e.KeyCode==Keys.F1 && !Busy)ShowPage(5);
      else if(e.Control&&e.KeyCode==Keys.U&&!Busy)ShowPage(6);
      else if(e.KeyCode==Keys.F5 && !Busy && page!=5)Do(false);
    };
    AllowDrop=true;DragEnter+=(s,e)=>{if(!Busy&&e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
    DragDrop+=(s,e)=>{
      if(Busy)return;
      try {
        foreach(string f in (string[])e.Data.GetData(DataFormats.FileDrop)){
          if(Discovery.ValidExe(f)){GameChosen(f);ShowPage(4);}
          else if(Directory.Exists(f)&&Discovery.ClientAt(f)!=null){GameChosen(Discovery.ClientAt(f));ShowPage(4);}
          else if(Directory.Exists(f)&&Language.Source(f)!=null){ChooseKo(f);ShowPage(4);}
          else if(Package.Client.Size(f)){ShowPage(4);InstallZip(f);return;}
          else if(Package.Model.Size(f)){model=f;aiEnabled.Checked=true;ShowPage(2);}
          else if(Package.World.Size(f)||Path.GetFileName(f).Equals(ServerFiles.World,SafeFiles.Ci)){world=f;ShowPage(0);}
          else Info("서버용 월드 파일, 게임 ZIP 또는 실행 파일, koKR 폴더나 KANANA 모델을 끌어 놓으세요.");
        }
        Sync();
      }catch(Exception x){Error(x);}
    };
  }
  void Quick(Panel p) {
    var folder=Box(p,0,0,PageWidth,126,Design.Card);
    L(folder,"서버",17,7,75,33,15,Ui.Gold,true);
    serverPath=PathLabel(folder,root,"",90,7,557,33);
    Link(folder,"폴더 열기",653,7,109,()=>Browse(root));
    L(folder,"월드",17,46,75,33,15,Ui.Gold,true);
    worldBrief=PathLabel(folder,null,"",90,46,540,33);
    Link(folder,"파일 선택",653,46,109,WorldFile);
    L(folder,"게임",17,85,75,33,15,Ui.Gold,true);
    gameBrief=PathLabel(folder,game,"게임을 연결하면 한글 설정과 애드온을 적용할 수 있습니다.",90,85,542,33);
    Link(folder,"게임 연결",653,85,109,()=>ShowPage(4));
    L(p,"한 번에 설치할 항목",0,136,330,35,18,Ui.White,true);
    Link(p,"서버 파일 받기",500,136,137,()=>Browse(Package.ServerUrl));
    Link(p,"게임 다운로드",639,136,139,()=>Browse(Package.ClientUrl));
    quickKo=C(p,"서버 한글 패치","퀘스트 · NPC · 아이템 · 봇 이름 · 봇 기술",true,0,182,383,76);
    quickAi=C(p,"KANANA 한국어 AI","모델 설치와 귓속말 설정  ·  약 1.5 GB",true,397,182,383,76);
    quickExtras=C(p,"봇 활동 확장","지역 분산 · 길드 28개 · 경매장 거래",initial,0,270,383,76);
    quickClient=C(p,"게임 연결과 애드온","한국어 자료 확인 · 로컬 접속 · 애드온 2종",game!=null,397,270,383,76);
    quickClient.CheckedChanged+=(s,e)=>{if(joined&&quickClient.Checked&&!Discovery.ValidExe(game)){quickClient.Checked=false;ShowPage(4);}};
    var rail=Box(p,0,363,780,67,Design.Bar);
    L(rail,"기본 포함",17,13,96,40,15,Ui.Teal,true);
    L(rail,"GitHub 최신 버전  ·  월드 종료 수정본 r1  ·  변경 전 백업",121,6,648,29,15,Ui.White,true);
    L(rail,"자동 갱신과 릴리즈 정보는 GitHub 업데이트에서 확인하세요.",121,33,641,25,14,Ui.Quiet);
  }
  void Korean(Panel p) {
    string[] name={"서버 전체 번역","한국어 봇 이름","봇 기술 수정","전 지역 봇 배치","한글 길드 28개","경매장 봇"};
    string[] desc={"퀘스트 · NPC · 아이템 · 도움말 · 지역 · 펫","새로 생성되는 봇의 이름 약 1만 개","주술사 치유와 성기사 기술 4건","레벨에 맞는 지역으로 봇을 분산","기존 길드와 충돌하면 안전하게 건너뜀","판매와 입찰 · 진영마다 물품 600~800개"};
    for(int i=0;i<koParts.Length;i++)parts.Add(koParts[i],C(p,name[i],desc[i],initial||i<3,(i%2)*397,(i/2)*84,383,74));
    var note=Box(p,0,257,780,117,Design.Card);
    L(note,"한글화 범위",18,8,340,31,16,Ui.Gold,true);
    L(note,"기본 번역부터 2.1과 2.2 추가 번역, 상점, 시전 막대, 보상 문구, DBC와 설정까지 확인합니다.",18,40,749,29,14,Design.Clear);
    L(note,"기존 설정값은 보존합니다. 원본 설정 파일이면 설명도 한글로 바꿉니다.",18,70,744,30,14,Design.Clear);
    Link(p,"전체 선택",0,388,113,()=>{foreach(var c in parts.Values)c.Checked=true;});
    Link(p,"번역과 이름만",119,388,143,()=>{foreach(var kv in parts)kv.Value.Checked=kv.Key=="ko"||kv.Key=="names";});
    Link(p,"게임 한글화와 애드온",586,388,192,()=>ShowPage(4));
  }
  void Ai(Panel p) {
    var a=Box(p,0,0,780,125,Design.Card);
    L(a,"KANANA  1.5",21,10,349,43,26,Ui.White,true);
    L(a,"2.1B Instruct    /    Q4_K_M    /    GGUF",22,55,401,26,15,Ui.Gold,true);
    modelBadge=L(a,"",433,17,322,31,16,Ui.Teal,true);modelBadge.TextAlign=ContentAlignment.MiddleRight;
    modelStatus=L(a,"",22,87,735,27,14,Ui.Quiet);
    aiEnabled=C(p,"봇의 한국어 귓속말 답변","켜면 모델을 설치하고 대화 설정을 적용합니다. 끄면 모델 파일은 그대로 둡니다.",true,0,141,780,79);
    L(p,"모델 설치 방법",0,232,230,32,17,Ui.White,true);
    Link(p,"모델 페이지",647,232,131,()=>Browse(Package.ModelUrl));
    var line=Box(p,0,270,780,53,Design.Bar);
    modelLocation=PathLabel(line,null,"자동 다운로드",15,8,482,35);
    B(line,"파일 선택","folder",3,511,6,127,41,ModelFile,14);
    B(line,"자동 선택","get",3,645,6,127,41,()=>{model=null;Sync();},14);
    L(p,"정상 모델이 있으면 그대로 사용합니다. 다운로드가 중단되면 다음 실행 때 이어받습니다.",0,338,778,28,14,Ui.Quiet);
    L(p,"SHA-256 확인 후에만 활성화합니다. 모델이 처음 로드될 때 월드 시작에 시간이 걸립니다.",0,370,778,28,14,Ui.Quiet);
    L(p,"설치 위치    Repack  /  ai_models  /  "+Core.Model,0,402,778,28,14,Ui.Gold);
    aiEnabled.CheckedChanged+=(s,e)=>UpdateButtons();
  }
  void World(Panel p){
    int n=0;
    foreach(Option f in WorldOptions.Fields){
      int x=n%2*397,y=n/2*63;
      var row=Box(p,x,y,383,56,Design.Card);
      L(row,f.Label,13,3,197,27,15,Ui.White,true);
      L(row,f.Hint,13,28,198,23,12,Ui.Quiet);
      if(f.Names!=null){
        var combo=Put(row,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,Font=Ui.F(14,true),ForeColor=Ui.White,
          BackColor=Design.Shade,IntegralHeight=true,DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=26},213,12,157,32);
        combo.Items.AddRange(f.Names);
        combo.DrawItem+=(s,e)=>{
          if(e.Index<0)return;
          using(var brush=new SolidBrush((e.State&DrawItemState.Selected)!=0?Design.Line:Design.Shade))e.Graphics.FillRectangle(brush,e.Bounds);
          TextRenderer.DrawText(e.Graphics,combo.Items[e.Index].ToString(),combo.Font,e.Bounds,Ui.White,TextFormatFlags.VerticalCenter|TextFormatFlags.Left);
        };
        editors.Add(f.Key,combo);
        combo.SelectedIndexChanged+=(s,e)=>UpdateButtons();
      }else{
        var strip=Box(row,225,10,144,36,Design.Shade);
        var input=Put(strip,new TextBox{TextAlign=HorizontalAlignment.Center,BorderStyle=BorderStyle.None,Font=Ui.F(17,true),ForeColor=Ui.Gold,
          BackColor=Design.Shade,MaxLength=10},4,5,135,26);
        editors.Add(f.Key,input);input.TextChanged+=(s,e)=>UpdateButtons();
      }
      editors[f.Key].Name=f.Key;editors[f.Key].AccessibleName=f.Label;
      Tips.SetToolTip(row,f.Key);Tips.SetToolTip(editors[f.Key],f.Key+(f.Values==null?"   ·   "+f.Min+" ~ "+f.Max:""));
      n++;
    }
    L(p,"빠른 설정",0,319,112,43,15,Ui.Gold,true);
    B(p,"배율 1배","world",3,111,320,134,42,()=>Rates("1"),14);
    B(p,"경험치 3배","play",3,254,320,145,42,()=>{foreach(var k in editors.Keys.Where(x=>x.StartsWith("Rate.XP.")))editors[k].Text="3";},14);
    B(p,"봇 100명","gm",3,408,320,143,42,()=>editors["PlayerBots.PlayerbotAmount"].Text="100",14);
    B(p,"현재 값 다시 읽기","check",3,560,320,220,42,LoadValues,14);
    L(p,"소수는 2.5처럼 입력하세요. 0에서 100배까지 조절합니다.",0,386,460,30,13,Ui.Quiet);
    Link(p,"원본 파일 열기",470,386,150,()=>ViewText(rt.WorldConf));
    Link(p,"백업 폴더",639,386,141,OpenBackup);
    LoadValues();
  }
  void Rates(string v){foreach(var k in editors.Keys.Where(x=>x.StartsWith("Rate.")))editors[k].Text=v;}
  void LoadValues(){
    bool old=joined;joined=false;
    try{
      rt.Reload(false);
      if(rt.Problem!=null)throw new IOException(rt.Problem);
      originals.Clear();
      foreach(Option f in WorldOptions.Fields){
        var v=rt.Get(f.Key);originals[f.Key]=v;
        var cb=editors[f.Key] as ComboBox;
        if(cb!=null){
          cb.Items.Clear();cb.Items.AddRange(f.Names);
          int i=Array.IndexOf(f.Values,v);
          if(i<0){cb.Items.Add("유지 ("+v+")");i=f.Values.Length;}
          cb.SelectedIndex=i;
        }else editors[f.Key].Text=v;
      }
    }catch(Exception x){Status(x.Message);}
    finally{joined=old;UpdateButtons();}
  }
  void ReadValues(bool validate) {
    draft.Clear();
    foreach(var f in WorldOptions.Fields){
      var ctl=editors[f.Key];var cb=ctl as ComboBox;
      string prev;if(!originals.TryGetValue(f.Key,out prev))continue;
      string value=cb==null?ctl.Text.Trim():cb.SelectedIndex<0||cb.SelectedIndex>=f.Values.Length?prev:f.Values[cb.SelectedIndex];
      if(value==prev)continue;
      if(validate&&!f.Valid(value))throw new InvalidDataException(f.Label+" 값을 확인하세요. 허용 범위는 "+f.Min+" ~ "+f.Max+"입니다.");
      draft[f.Key]=value;
    }
    if(validate && draft.Count>0){
      var saved=ServerFiles.Settings(rt.WorldConf);
      foreach(var name in draft.Keys)if(ServerFiles.Value(saved,name,"—")!=originals[name])
        throw new IOException("다른 곳에서 월드 설정이 변경되었습니다. 현재 값을 다시 읽고 적용하세요.");
      WorldOptions.Change(WorldOptions.Read(rt.WorldConf),draft);
    }
  }
}
