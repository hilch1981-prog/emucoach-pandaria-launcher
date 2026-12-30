using System;
using System.Windows.Forms;

// This dialog is opened only by the participant. The default focus closes
// it. Opening F5, copying a support note, Esc and window close never opt in.
sealed class ParticipationPage:Studio {
  readonly UsageReports reports;
  readonly Label mode,info,status,reply;
  readonly Btn launch,full,erase,yes,no,close;
  readonly Timer repaint=new Timer{Interval=350};
  internal ParticipationPage(UsageReports source):base("판다리아  ·  진단 참여",784,542){
    reports=source;
    L(this,"진단 참여",26,15,315,43,27,Ui.White,true);
    mode=L(this,"",326,18,423,40,16,Ui.Gold,true);
    mode.TextAlign=System.Drawing.ContentAlignment.MiddleRight;
    L(this,"공유하지 않아도 설치, 자동 업데이트와 접속을 그대로 이용할 수 있습니다.",28,60,728,30,15,Ui.White);
    var choices=Box(this,24,104,736,204,Design.Shade);
    L(choices,"실행 수만 공유",19,8,685,26,16,Ui.Gold,true);
    L(choices,"임의 설치 번호와 버전, 실행 표시만 보냅니다. 날짜는 한국 시간으로 기록합니다.",19,35,704,27,14,Ui.White);
    L(choices,"오류 진단도 공유",19,72,688,26,16,Ui.Gold,true);
    L(choices,"위 항목에 서버 준비, 설치본과의 일치 여부, 접속 단계, 오류 분류가 추가됩니다.",19,100,691,26,14,Ui.White);
    L(choices,"게임 실행 후 15분간 접속을 확인합니다. 계정, 비밀번호, 경로, 원본 로그는 보내지 않습니다.",19,133,702,27,14,Ui.Quiet);
    L(choices,"운영자만 합계를 봅니다. 최근 30일을 집계하고 지난 자료는 다음 조회나 수신 때 삭제합니다.",19,162,702,27,14,Ui.Quiet);
    info=L(this,"",28,322,726,30,15,Ui.White,true);
    launch=B(this,"실행 수만 공유","",2,26,360,204,44,()=>Choose(UsageReports.Choice.Launch));
    full=B(this,"오류 진단도 공유","",2,245,360,206,44,()=>Choose(UsageReports.Choice.Diagnosis));
    erase=B(this,"공유 중지 및 자료 삭제","",2,26,360,217,44,()=>{reports.StopAndErase();RefreshChoice();});
    yes=B(this,"게임 입장 성공","check",2,350,360,187,44,()=>Result(true));
    no=B(this,"게임 입장 실패","",2,550,360,206,44,()=>Result(false));
    reply=L(this,"",28,358,714,47,15,Ui.Quiet);
    status=L(this,"",28,417,730,30,14,Ui.Gold);
    B(this,"수집 및 삭제 안내","info",2,26,472,185,44,()=>Browse(UsageReports.Notice),14);
    close=B(this,"닫기","back",2,624,472,132,44,Close);
    close.TabIndex=0;launch.TabIndex=1;full.TabIndex=2;erase.TabIndex=3;yes.TabIndex=4;no.TabIndex=5;
    Shown+=(s,e)=>{close.Focus();repaint.Start();};
    repaint.Tick+=(s,e)=>RefreshChoice();
    Disposed+=(s,e)=>repaint.Dispose();
    RefreshChoice();
  }
  void Choose(UsageReports.Choice next){
    if(reports.Enable(next))close.Focus();
    RefreshChoice();
  }
  void Result(bool success){
    if(!reports.Detailed||reports.ReplyPending)return;
    if(!success){
      using(var dialog=new EntryProblem()){
        if(dialog.ShowDialog(this)==DialogResult.OK)reports.Offer(dialog.Choice);
      }
    }else if(MessageBox.Show(this,"캐릭터로 게임 안에 들어갔다고 운영자에게 알릴까요?\n선택한 결과가 이전 입장 응답을 대신합니다.",
      Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes)
      reports.Offer("entered");
    RefreshChoice();
  }
  void RefreshChoice(){
    var m=reports.Mode;
    bool off=m==UsageReports.Choice.Off,fullMode=m==UsageReports.Choice.Diagnosis,
      deleting=m==UsageReports.Choice.Erase,other=m==UsageReports.Choice.Unreadable;
    mode.Text=off?"현재 공유 꺼짐":deleting?(reports.Removing?"공유 중지 · 삭제 중":"공유 중지 · 삭제 확인 필요"):other?"공유 중지 · 설정 확인 필요":fullMode?"실행 수와 오류 진단 공유 중":"실행 수만 공유 중";
    info.Text=off?"공유하려면 아래에서 범위를 선택하세요.":fullMode?"캐릭터로 입장했는지 알려 주세요. 실패한 단계는 선택 사항입니다.":deleting?"이전 자료를 삭제할 때까지 새 기록을 보내지 않습니다.":other?"참여 설정에 접근할 수 없습니다.":"서버와 게임의 접속 단계 및 오류는 수집하지 않습니다.";
    launch.Visible=full.Visible=off;yes.Visible=no.Visible=fullMode;
    erase.Visible=!off&&!other;erase.Enabled=!reports.Removing;
    erase.Text=deleting?(reports.Removing?"삭제 중…":"자료 삭제 다시 요청"):"공유 중지 및 자료 삭제";
    erase.AccessibleName=erase.Text;
    reply.Visible=other;reply.Text="설정 파일이나 폴더 권한을 확인하세요.";
    yes.Enabled=no.Enabled=!reports.ReplyPending;
    string receipt=reports.ReplyState;
    status.Text=fullMode&&receipt!=""?receipt:reports.Status;
  }
}

// Optional, enumerated report. There is deliberately no text box, file or log upload.
sealed class EntryProblem:Studio {
  internal static readonly string[] Codes={"cannot_enter","blocked_server","blocked_game","blocked_login","blocked_realm","blocked_character"};
  internal string Choice {get;private set;}
  internal EntryProblem():base("판다리아  ·  게임 입장 실패",528,270){
    L(this,"어디에서 막혔나요?",25,17,473,41,24,Ui.Gold,true);
    L(this,"실패한 단계를 모르면 ‘잘 모르겠어요’로 보내세요.",26,63,474,28,15,Ui.White);
    var step=Put(this,new FieldCombo{Warm=true,DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,
      BackColor=Design.Shade,ForeColor=Ui.White,AccessibleName="게임 입장 실패 단계",Font=Ui.F(16,true)},26,105,475,34);
    step.Items.AddRange(new object[]{"잘 모르겠어요","서버 켜기 · 월드 준비","게임 실행","계정 로그인","서버 선택 · 월드 연결","캐릭터 선택 · 게임 입장"});
    step.SelectedIndex=0;
    L(this,"선택한 실패 단계만 보냅니다. 로그와 계정 정보는 포함되지 않습니다.",26,146,477,34,13,Ui.Quiet);
    var send=B(this,"실패 결과 보내기","check",1,181,201,193,44,()=>{
      if(step.SelectedIndex<0||step.SelectedIndex>=Codes.Length)return;
      Choice=Codes[step.SelectedIndex];DialogResult=DialogResult.OK;
    });
    var cancel=B(this,"취소","back",2,386,201,115,44,Close);
    cancel.TabIndex=0;step.TabIndex=1;send.TabIndex=2;
    Shown+=(s,e)=>cancel.Focus();
  }
}
