using System;
using System.Windows.Forms;

partial class Main {
  void OpenTools(){
    if(phase!=0||hubOpen||prompting||opening||switching||releaseWriting||!Enabled)return;
    CancelAudit();
    int action;
    using(var dialog=new Management()){
      dialog.ArtSettings(System.IO.File.Exists(bgFile),Landscape,SceneMoves);
      hubOpen=true;
      try{dialog.ShowDialog(this);action=dialog.Selected;}
      finally{hubOpen=false;}
    }
    switch(action){
      case 7:OpenDiagnostics(false);break;
      case 8:OpenDiagnostics(true);break;
      case 9:Run(root,root);break;
      case 10:SwitchArt();break;
      case 11:ToggleMotion();break;
      default:if(action>=0)OpenHub(action);break;
    }
  }
}

sealed class Management:Studio{
  internal int Selected=-1;
  internal Management():base("판다리아  ·  설정 및 관리",594,390){
    L(this,"설정 및 관리",27,16,519,45,27,Ui.White,true);
    L(this,"AI 대화는 월드 설정에서, 게임 설치와 한글화는 간편 설치에서 관리합니다.",28,61,540,34,14,Ui.Quiet);
    Item("월드 설정","conf",3,28,113);
    Item("서버 점검","check",8,303,113);
    Item("서버 로그","log",7,28,174);
    Item("서버 폴더","folder",9,303,174);
    Box(this,28,300,538,1,Design.Line);
    Link(this,"사용 안내",25,320,116,()=>Choose(5));
    CloseButton=B(this,"닫기","back",3,452,316,114,44,Close);
    CancelButton=CloseButton;
  }
  internal void ArtSettings(bool custom,bool scene,bool moving){
    if(custom)Link(this,scene?"기존 배경으로 변경":"전당 배경으로 변경",28,239,262,()=>Choose(10));
    else L(this,"고대 전당",30,239,248,42,15,Ui.Accent,true);
    if(scene)Link(this,moving?"배경 움직임 끄기":"배경 움직임 켜기",303,239,262,()=>Choose(11));
    else L(this,"기존 배경은 정지 화면입니다.",303,239,261,42,14,Ui.Quiet);
  }
  void Item(string label,string icon,int page,int x,int y){
    B(this,label,icon,2,x,y,262,49,()=>Choose(page),16);
  }
  void Choose(int action){Selected=action;Close();}
}
