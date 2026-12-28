using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

sealed partial class Hub {
  bool easy;
  Panel easyPage,divider;
  InstallRow serverRow,clientRow;
  Button serverLink,settingsLink;
  void MakeEasyPage(){
    easyPage=Box(this,32,81,780,506,Design.Canvas);easyPage.Visible=false;
    serverRow=Card(easyPage,0,true,()=>NewInstall(true,null,null),()=>ExistingFolder(true));
    clientRow=Card(easyPage,102,false,()=>NewInstall(false,null,null),()=>ExistingFolder(false));
    serverLink=Link(serverRow.Panel,"월드 파일 선택",254,7,153,WorldFile);
    settingsLink=Link(clientRow.Panel,"게임 설정",250,7,96,()=>ShowPage(4));
    MakeUpdates(Box(easyPage,0,204,780,299,Design.Canvas));
    easyStart=B(this,"서버 켜기","power",0,539,602,156,50,StartEasy,16);
  }
  bool HasGame {get{return Discovery.ValidExe(game);}}
  void UpdateEasy(){
    if(!easy||easyPage==null)return;
    ShowPresence(serverRow,presence.Server);
    RenderFolder(serverRow.Path,root,"서버 설치 또는 폴더 선택을 눌러 주세요.");
    serverLink.Visible=rt.WorldProblem!=null;
    ShowPresence(clientRow,presence.Game);
    bool gameOk=HasGame;
    RenderFolder(clientRow.Path,gameOk?Path.GetDirectoryName(game):null,"클라이언트를 설치하면 GM 미니바와 봇 대화도 함께 설치됩니다.");
    settingsLink.Visible=gameOk;
    koSummary.Text=InstallState.Text(presence.Korean);
    koSummary.ForeColor=InstallState.Ink(presence.Korean);
    bool ai=presence.EnabledAI||presence.FreshAI;
    quickSummary.Text=presence.Korean==Present.Checking?"서버 자료와 설치 기록 확인 중…":
      presence.Korean==Present.Failed?"한글 자료 확인 실패  ·  다시 확인하세요":
      presence.Model==Present.Failed?"AI 대화 설정 확인 필요":
      !ai?"AI 대화 꺼짐  ·  모델 유지":presence.Ai?"✓  로컬 AI 모델 확인 완료":"로컬 AI 모델 설치 필요  ·  약 1.5 GB";
    quickSummary.ForeColor=presence.Korean==Present.Failed||presence.Model==Present.Failed?Ui.Gold:ai&&presence.Ai?Interior.On:Design.Sub;
    Tips.SetToolTip(quickSummary,!string.IsNullOrEmpty(presence.Detail)?presence.Detail:"한글 자료는 설치 기록과 파일을 확인합니다. 꺼진 DB의 실제 데이터는 서버를 켜기 전에 다시 확인합니다.");
    BindChoices();
    if(Busy)return;
    var ids=SelectionIds();
    var plan=EasyPlan.Check(presence,states);
    bool waiting=plan.Items.Count!=0,failed=plan.Problem!=null&&!versionCheck;
    apply.glyph="tick";apply.Text="선택 적용";apply.AccessibleName=apply.Text;
    apply.Enabled=!versionCheck&&ids.Length>0&&(!RequiredKo||ids.Contains("ko"));
    apply.Kind=rt.Ready&&waiting?0:2;apply.Invalidate();
    easyStart.Text=versionCheck?"확인 중":rt.Ready?"완료":failed?"다시 확인":waiting?"설치 후 시작":"서버 켜기";
    easyStart.AccessibleName=easyStart.Text;
    easyStart.Enabled=!versionCheck;
    easyStart.Kind=0;easyStart.Invalidate();
    Tips.SetToolTip(easyStart,versionCheck?"설치와 최신 버전 확인 중":rt.Ready?"서버가 실행 중입니다.":failed?plan.Problem:waiting?
      "아직 필요한 항목만 적용하고 검증한 뒤 서버를 켭니다.\n"+plan.Names:"서버 상태와 DB 적용 결과를 확인하고 시작합니다.");
  }
  void SizeHub(bool working){
    int h=667;
    var size=new Size(844,h);
    if(ClientSize!=size){
      Point center=new Point(Left+Width/2,Top+Height/2);
      ClientSize=size;
      if(Visible){
        var area=Screen.FromPoint(center).WorkingArea;
        Location=new Point(Math.Max(area.Left,Math.Min(area.Right-Width,center.X-Width/2)),
                           Math.Max(area.Top,Math.Min(area.Bottom-Height,center.Y-Height/2)));
      }
    }
    int x=32,y=easy?591:545;
    heading.Location=new Point(x-2,easy?5:18);subhead.Location=new Point(x,easy?48:65);subhead.Width=640;
    guide.Location=new Point(x+649,easy?13:26);
    guide.glyph=page==4||page==5?"get":"info";
    guide.Text=page==4||page==5?"간편 설치":"사용 안내";guide.AccessibleName=guide.Text;
    divider.Location=new Point(x,y);
    Activity.Location=new Point(x,easy?95:104);
    MessageLine.Location=new Point(x,y+(easy?22:59));MessageLine.Width=easy?(working?620:335):370;
    Meter.Location=new Point(x,MessageLine.Top+31);Meter.Width=MessageLine.Width;
    apply.Bounds=new Rectangle(x+(easy?342:494),y+(easy?12:51),easy?151:174,easy?51:53);
    if(easyStart!=null)easyStart.Location=new Point(x+505,y+12);
    preview.Location=new Point(x+378,598);
    CloseButton.Location=new Point(x+677,y+(easy?13:53));
    if(easyPage!=null)easyPage.Visible=easyStart.Visible=easy&&!working;
    apply.Visible=!working;
    if(easy)easyPage.BringToFront();
    if(working)Activity.BringToFront();
  }
  internal async void StartEasy(){
    if(Busy||!easy||versionCheck||!easyStart.Enabled)return;
    rt.Poll();
    if(rt.Ready){Close();return;}
    var plan=EasyPlan.Check(presence,states);
    if(plan.Problem!=null){Status(plan.Problem);Info(plan.Problem);PlanCheck(true);return;}
    await InstallSelected(true);
  }
  bool EasyConfirm(Core job){
    return !job.NeedsChanges||Confirm("접속 설정을 백업하고 적용한 뒤 서버를 켭니다. 계속할까요?");
  }
  void Primary(){
    if(easy||page==6){ApplyReleases();return;}
    Do(true);
  }
}
