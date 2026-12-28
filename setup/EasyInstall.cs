using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

// A small default view over the same installer. Advanced controls stay on their own pages.
// Any advanced selections are preserved while moving between pages.
sealed partial class Hub {
  bool easy,easyCurrent;
  Panel easyPage,divider;
  Label easyServer,easyServerDetail,easyGame,easyGameDetail,easyTitle,easyNote;
  Button locationLink,serverLink,clientLink,zipLink,scanLink,downloadLink,koreanLink;
  void MakeEasyPage(){
    easyPage=Box(this,32,103,780,341,Design.Canvas);easyPage.Visible=false;
    var serverCard=Box(easyPage,0,0,780,97,Design.Card);
    var clientCard=Box(easyPage,0,108,780,97,Design.Card);
    var autoCard=Box(easyPage,0,216,780,119,Design.Bar);
    L(serverCard,"게임 서버",22,15,137,31,18,Ui.White,true);
    easyServer=L(serverCard,"",162,15,392,31,16,Ui.Teal,true);
    easyServerDetail=PathLabel(serverCard,root,"",22,50,589,29);
    locationLink=Link(serverCard,"위치 변경",619,31,141,Switch);
    serverLink=Link(serverCard,"월드 파일 선택",618,11,145,WorldFile);
    L(clientCard,"게임 클라이언트",22,15,139,31,18,Ui.White,true);
    easyGame=L(clientCard,"",162,15,380,31,16,Ui.Teal,true);
    easyGameDetail=PathLabel(clientCard,game,"",22,50,589,29);
    clientLink=Link(clientCard,"파일 선택",620,31,141,PickGame);
    zipLink=Link(clientCard,"ZIP 설치",651,51,115,()=>InstallZip(null));
    scanLink=Link(clientCard,"자동 찾기",535,9,113,FindGame);
    downloadLink=Link(clientCard,"게임 받기",535,51,113,()=>Browse(Package.ClientUrl));
    koreanLink=Link(clientCard,"한글 자료 선택",611,53,160,()=>ChooseKo(null));
    easyTitle=L(autoCard,"",22,14,738,34,19,Ui.White,true);
    easyNote=L(autoCard,"",22,51,737,52,15,Design.Sub);
  }
  bool HasGame {get{return Discovery.ValidExe(game);}}
  void EasyPath(Label label,string value,string empty){
    SetPath(label,value,empty);
    if(string.IsNullOrEmpty(value)||label.Text==value)return;
    // The folder name is more useful than the middle of a long path.
    string file=Path.GetFileName(value.TrimEnd(Path.DirectorySeparatorChar));
    string parent=Path.GetFileName(Path.GetDirectoryName(value));
    var shortName=Path.GetPathRoot(value)+"…\\"+parent+"\\"+file;
    if(TextRenderer.MeasureText(shortName,label.Font).Width<label.Width-6)label.Text=shortName;
  }
  void UpdateEasy(){
    if(!easy||easyPage==null)return;
    bool serverOk=rt.WorldProblem==null;
    bool localWorld=File.Exists(world)||File.Exists(rt.World.PathName);
    easyServer.Text=serverOk?"서버 확인 완료":localWorld?"설치할 때 월드 파일 확인":"월드 파일이 필요합니다";
    easyServer.ForeColor=serverOk?Ui.Teal:Ui.Gold;
    EasyPath(easyServerDetail,root,"");
    locationLink.Top=serverOk?31:50;
    serverLink.Visible=!serverOk;
    bool gameOk=HasGame;
    bool korean=gameOk&&(Language.Installed(Path.GetDirectoryName(game))||!string.IsNullOrEmpty(source));
    easyGame.Text=gameOk?korean?"한국어 게임 확인 완료":"게임 확인 완료  ·  영문판":"게임을 연결해 주세요";
    easyGame.ForeColor=gameOk?Ui.Teal:Ui.Gold;
    easyGameDetail.Width=gameOk?582:501;
    EasyPath(easyGameDetail,gameOk?game:null,"게임을 나중에 연결하고 서버부터 설치할 수 있습니다.");
    clientLink.Top=gameOk&&korean?31:9;clientLink.Left=gameOk?620:643;clientLink.Width=gameOk?141:123;
    zipLink.Visible=downloadLink.Visible=scanLink.Visible=!gameOk;
    koreanLink.Visible=gameOk&&!korean;
    easyTitle.Text=easyCurrent?"추가로 설치할 항목이 없습니다":gameOk?"한 번에 설치하고 서버까지 켭니다":"서버부터 준비할 수 있습니다";
    easyNote.Text=easyCurrent?"지금 설정을 그대로 사용할 수 있습니다.\n"+(gameOk?"처음이라면 메인 화면의 ‘계정 생성’에서 계정을 만드세요.":"게임을 연결하면 애드온과 접속 설정도 함께 준비합니다."):
      "서버 한글 패치와 한국어 AI 대화를 준비합니다. "+(gameOk?"게임에는 GM 미니바와 봇 대화를 설치합니다.":"게임 연결 후에는 애드온도 설치할 수 있습니다.")+
      "\n"+(!Package.Model.Size(Kanana.Target(root))?"AI 모델은 약 1.5 GB입니다. ":"")+"변경 전에는 원본을 백업하고, 설치된 항목은 건너뜁니다.";
    if(!Busy){
      apply.Enabled=true;
      apply.Text=easyCurrent?(rt.Ready?"완료":"서버 켜기"):gameOk?"설치 후 시작":"서버 설치 후 시작";
      apply.AccessibleName=apply.Text;
    }
  }
  void SizeHub(bool working){
    var size=easy?new Size(844,working?620:532):new Size(1060,666);
    if(ClientSize!=size){
      Point center=new Point(Left+Width/2,Top+Height/2);
      ClientSize=size;
      if(Visible){
        var area=Screen.FromPoint(center).WorkingArea;
        Location=new Point(Math.Max(area.Left,Math.Min(area.Right-Width,center.X-Width/2)),
                           Math.Max(area.Top,Math.Min(area.Bottom-Height,center.Y-Height/2)));
      }
    }
    int x=easy?32:248,y=easy?(working?535:447):545;
    rail.Visible=!easy;
    heading.Left=x-2;subhead.Left=x;
    guide.Left=x+649;guide.Text=easy?"세부 설정":"사용 안내";guide.AccessibleName=guide.Text;
    divider.Location=new Point(x,y);
    Activity.Location=new Point(x,104);
    MessageLine.Location=new Point(x,y+(easy?27:59));MessageLine.Width=easy?468:370;
    Meter.Location=new Point(MessageLine.Left,MessageLine.Top+31);Meter.Width=MessageLine.Width;
    apply.Location=new Point(x+494,y+(easy?14:51));
    CloseButton.Location=new Point(x+677,y+(easy?16:53));
    easyPage.Visible=easy&&!working;
    apply.Visible=!easy||!working;
    if(easy)easyPage.BringToFront();
    if(working)Activity.BringToFront();
  }
  void EasyResult(Core c,bool updatePending){
    if(!easy)return;
    easyCurrent=!c.NeedsChanges&&c.Skips.Count==0&&!updatePending;
    UpdateEasy();
  }
  bool EasyConfirm(Core job){
    if(!job.NeedsChanges)return true;
    string intro=job.NeedsServer&&job.Rt.Busy?"서버를 정상 종료하고 변경 후 다시 켭니다.\n접속 중인 게임이 있으면 먼저 종료해 주세요.":
      "필요한 항목을 설치한 뒤 서버를 켭니다.";
    return Confirm(intro+"\n\n"+(job.NeedsModel?"한국어 AI 모델 약 1.5 GB를 준비합니다.\n":"")+
      (job.NeedsDb?"번역과 봇 자료를 확인하고 DB를 변경하기 전에 백업합니다.\n":"")+
      (job.NeedsClient?"게임의 접속 설정과 애드온을 백업한 뒤 적용합니다.\n":"")+
      "\n계속할까요?");
  }
  void Primary(){
    if(easy&&easyCurrent&&rt.Ready){Close();return;}
    Do(true);
  }
}
