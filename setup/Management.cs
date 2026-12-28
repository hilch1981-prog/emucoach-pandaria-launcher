using System;
using System.Windows.Forms;

partial class Main {
  void OpenTools(){
    if(phase!=0||hubOpen||prompting||opening||switching||releaseWriting||!Enabled)return;
    CancelAudit();
    int action;
    using(var dialog=new Management()){
      hubOpen=true;
      try{dialog.ShowDialog(this);action=dialog.Selected;}
      finally{hubOpen=false;}
    }
    switch(action){
      case 10:OpenHub(7);break;
      case 7:OpenDiagnostics(false);break;
      case 8:OpenDiagnostics(true);break;
      case 9:Run(root,root);break;
      default:if(action>=0)OpenHub(action);break;
    }
  }
}

sealed class Management:Studio{
  internal int Selected=-1;
  internal Management():base("판다리아  ·  설정 및 관리",594,487){
    L(this,"설정 및 관리",27,15,519,48,28,Ui.White,true);
    L(this,"처음 설치할 때는 메인 화면의 ‘간편 설치’를 이용하세요.",29,63,539,27,15,Design.Sub);
    L(this,"게임과 서버 설정",29,105,520,28,15,Ui.Gold,true);
    Item("게임 연결과 애드온","pc",4,28,141);
    Item("월드 설정","conf",3,303,141);
    Item("한글 패치","world",1,28,200);
    Item("AI 대화","ai",2,303,200);
    L(this,"점검과 관리",29,264,520,28,15,Ui.Gold,true);
    Item("서버 점검","check",7,28,298);
    Item("서버 로그","log",8,303,298);
    Item("서버 폴더","folder",9,28,357);
    Item("GitHub 업데이트","get",6,303,357);
    Link(this,"세부 설치 옵션",27,429,134,()=>Choose(10));
    CloseButton=B(this,"닫기","back",3,452,422,114,44,Close);
    CancelButton=CloseButton;
  }
  void Item(string label,string icon,int page,int x,int y){
    B(this,label,icon,2,x,y,262,49,()=>Choose(page),16);
  }
  void Choose(int action){Selected=action;Close();}
}
