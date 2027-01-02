using System;
using System.Windows.Forms;

partial class Main {
  void OpenTools(){
    if(currentPage is Management||!Navigate())return;
    var dialog=new Management();
    dialog.Participation(OpenParticipation,()=>reports.Mode);
    dialog.ArtSettings(System.IO.File.Exists(bgFile),Landscape,SceneMoves);
    ShowTab(dialog,bCheck,()=>{if(dialog.Selected>=0)OpenTool(dialog.Selected);});
  }
  void OpenIsland(){
    if(!Navigate())return;
    if(!Discovery.IsServer(root)){Inform("먼저 간편 설치에서 서버를 설치하거나 연결하세요.");return;}
    runtime.Reload(false);RefreshStatus();
    ShowTab(new GmIslandPage(this),bCheck,()=>{runtime.Reload(false);RefreshStatus();});
  }
  void OpenTool(int action){
    switch(action){
      case 7:OpenDiagnostics(true);break;
      case 8:OpenDiagnostics(false);break;
      case 9:Run(root,root);break;
      case 10:SwitchArt();break;
      case 11:ToggleMotion();break;
      case 12:OpenIsland();break;
      default:if(action>=0)OpenHub(action);break;
    }
  }
}

sealed class Management:Studio{
  internal int Selected=-1;
  internal Management():base("판다리아  ·  설정 및 관리",594,451){
    L(this,"설정 및 관리",27,16,519,45,27,Ui.White,true);
    L(this,"AI 대화는 월드 설정에서, 봇 수는 메인의 봇 설정에서 조정하세요.",28,61,540,34,14,Ui.Quiet);
    Item("월드 설정","conf",3,28,113);
    Item("서버 점검","check",8,303,113);
    Item("서버 로그","log",7,28,174);
    Item("서버 폴더","folder",9,303,174);
    Item("GM의 섬 꾸미기","crown",12,28,235);
    Box(this,28,361,538,1,Design.Line);
    B(this,"사용 안내","info",2,25,377,123,44,()=>Choose(5),14);
    CloseButton=B(this,"닫기","back",3,452,377,114,44,Close);
    CancelButton=CloseButton;
  }
  internal void Participation(Action open,Func<UsageReports.Choice> mode){
    var button=B(this,"진단 참여","",2,165,377,222,44,open,14);
    Action update=()=>{
      var state=mode();
      button.Text="진단 참여  ·  "+(state==UsageReports.Choice.Launch?"실행 수만":state==UsageReports.Choice.Diagnosis?"오류 포함":state==UsageReports.Choice.Erase?"삭제 확인":"꺼짐");
      button.AccessibleName=button.Text;
    };
    button.Click+=(s,e)=>update();
    update();
  }
  internal void ArtSettings(bool custom,bool scene,bool moving){
    if(custom)Link(this,scene?"기존 배경으로 변경":"교대 배경으로 변경",28,300,262,()=>Choose(10));
    else L(this,"전당 · 공성전 교대",30,300,248,42,15,Ui.Accent,true);
    if(scene)Link(this,moving?"배경 움직임 끄기":"배경 움직임 켜기",303,300,262,()=>Choose(11));
    else L(this,"기존 배경은 정지 화면입니다.",303,300,261,42,14,Ui.Quiet);
  }
  void Item(string label,string icon,int page,int x,int y){
    B(this,label,icon,2,x,y,262,49,()=>Choose(page),16);
  }
  void Choose(int action){Selected=action;Close();}
}
