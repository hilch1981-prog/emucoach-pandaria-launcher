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
  const int PageWidth=780;
  readonly string[] titles={"간편 설치","","","월드 설정","게임 설정","사용 안내","자동 업데이트"};
  readonly string[] prompts={
    "새로 설치하거나 기존 폴더를 선택하세요.","","",
    "변경한 값과 적용 방식은 저장 전에 확인할 수 있습니다.",
    "기존 게임의 접속 주소와 언어를 관리합니다. 설치와 업데이트는 간편 설치에서 진행하세요.",
    "간편 설치부터 게임 접속과 종료까지 필요한 내용을 모았습니다.",
    "선택 항목을 적용하기 전에 원본을 백업합니다."
  };
  Label heading,subhead,gameFull,gameMeta,koPath,selectionInfo;
  Panel footerOptions;
  Btn apply,preview,guide;
  WorldSwitch aiEnabled;
  Choice language,local;
  CheckBox run;
  int page;
  bool joined,manualModel;
  readonly Dictionary<string,Control> editors=new Dictionary<string,Control>();
  readonly Dictionary<string,string> originals=new Dictionary<string,string>();
  readonly Dictionary<string,string> draft=new Dictionary<string,string>();
  protected override void OnPaintBackground(PaintEventArgs e){
    base.OnPaintBackground(e);
    if(e.ClipRectangle.Top<84)e.Graphics.DrawImageUnscaled(Design.Banner,0,0);
  }
  internal Hub(Main owner,int index):base("판다리아  ·  간편 설치",844,667){
    home=owner;rt=owner.Server;root=rt.Root;game=owner.SelectedGame;
    world=Main.InitialWorld??Discovery.WorldSource(root);
    if(!Package.Model.Size(Kanana.Target(root)))model=Discovery.Archive(Package.Model,root);
    for(int i=0;i<panels.Length;i++){
      panels[i]=Box(this,32,104,PageWidth,434,Design.Canvas);panels[i].Visible=false;
    }
    heading=L(this,"",246,18,601,46,29,Ui.White,true);
    subhead=L(this,"",248,65,794,27,15,Ui.Quiet);
    heading.BackColor=subhead.BackColor=Color.Transparent;
    guide=B(this,"사용 안내","log",3,897,26,130,40,()=>ShowPage(page==4||page==5?0:5),14);
    divider=Box(this,248,545,780,1,Design.Line);
    footerOptions=Box(this,29,549,786,46,Design.Canvas);
    run=Put(footerOptions,new CheckBox{Text="적용 후 서버 켜기",Checked=rt.Ready,ForeColor=Design.Clear,Font=Ui.F(15,true),Cursor=Cursors.Hand},4,4,195,37);
    run.CheckedChanged+=(s,e)=>UpdateButtons();
    selectionInfo=L(footerOptions,"",203,5,579,34,14,Design.Sub);
    selectionInfo.TextAlign=ContentAlignment.MiddleRight;
    Footer(248,604,370);
    preview=B(this,"점검","check",2,626,598,107,49,()=>Do(false),15);
    apply=B(this,"적용하기","ok",0,742,596,174,53,Primary,16);
    CloseButton=B(this,"닫기","back",3,925,598,103,49,StopOrClose);
    Activity=Put(this,new ActivityView{Visible=false},248,104,PageWidth,434);
    joined=true;
    ShowPage(index);CheckWithSelection();
    KeyDown+=(s,e)=>{
      if(page==3&&e.Control&&e.KeyCode==Keys.F&&!Busy){e.SuppressKeyPress=true;WorldTab(true);searchWorld.SelectAll();}
      else if(page==3&&e.Control&&e.KeyCode==Keys.S&&!Busy){e.SuppressKeyPress=true;if(apply.Enabled)Do(true);}
      else if(e.KeyCode==Keys.F1 && !Busy)ShowPage(5);
      else if(e.Control&&e.KeyCode==Keys.U&&!Busy)ShowPage(6);
      else if(e.KeyCode==Keys.F5 && !Busy && page!=5)Do(false);
    };
    AllowDrop=true;DragEnter+=(s,e)=>{if(!Busy&&e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
    DragDrop+=(s,e)=>{
      if(Busy)return;
      try {
        foreach(string f in (string[])e.Data.GetData(DataFormats.FileDrop)){
          if(Discovery.ValidExe(f)){GameChosen(f);if(!easy)ShowPage(4);}
          else if(Directory.Exists(f)&&Discovery.ClientAt(f)!=null){GameChosen(Discovery.ClientAt(f));if(!easy)ShowPage(4);}
          else if(Directory.Exists(f)&&Language.Source(f)!=null){ChooseKo(f);if(!easy)ShowPage(4);}
          else if(Package.Server.Size(f)){NewInstall(true,f,null);return;}
          else if(Directory.Exists(f)&&Discovery.Normalize(f)!=null){
            ConnectDroppedServer(f);return;
          }
          else if(Package.Client.Size(f)){if(!easy)ShowPage(4);InstallZip(f);return;}
          else if(Package.Model.Size(f)){ShowPage(3);model=f;manualModel=true;aiEnabled.Checked=true;}
          else if(Package.World.Size(f)||Path.GetFileName(f).Equals(ServerFiles.World,SafeFiles.Ci)){world=f;ShowPage(0);}
          else Info("서버용 월드 파일, 게임 ZIP 또는 실행 파일, koKR 폴더나 KANANA 모델을 끌어 놓으세요.");
        }
        Sync();
      }catch(Exception x){Error(x);}
    };
  }
  internal void FocusField(string key){
    if(page!=3)return;
    Control field;
    if(key==Kanana.Flag)field=aiEnabled;
    else if(!editors.TryGetValue(key,out field))return;
    WorldTab(false);field.Focus();
    if(field is TextBox)((TextBox)field).SelectAll();
    DescribeKey(key);
  }
  void ModelDescription(){
    if(aiEnabled==null)return;
    bool installed=Package.Model.Size(Kanana.Target(root));
    aiEnabled.Detail=!aiEnabled.Known?"원본 설정을 확인하세요.":!aiEnabled.Checked?"꺼도 모델 파일은 보관합니다.":
      manualModel?"선택한 카나나 모델을 검사한 뒤 적용합니다.":
      !installed?"저장할 때 카나나 모델 약 1.5 GB를 준비합니다.":
      ModelLog.Loaded(rt)?"카나나 로드 확인 · 한국어 귓속말":"카나나 모델 파일 있음 · 저장 전 무결성 확인";
    aiEnabled.AccessibleDescription=aiEnabled.Detail;
    aiEnabled.Invalidate();
  }
}
