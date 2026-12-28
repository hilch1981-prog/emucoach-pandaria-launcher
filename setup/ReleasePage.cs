using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed partial class Hub {
  readonly Dictionary<string,Choice> releaseChoices=new Dictionary<string,Choice>();
  readonly Dictionary<string,Label> releaseBadges=new Dictionary<string,Label>();
  CheckBox automatic,repair;
  Label selfLine,networkHint;
  Btn selfButton;
  ReleaseStatus[] states;
  internal E81Info RequestedUpdate;
  int fetched;
  void ReleasePage(Panel p){
    var top=Box(p,0,0,780,59,Design.Bar);
    automatic=Put(top,new CheckBox{Checked=ReleaseStatus.Auto(root),Text="자동 확인 및 갱신",ForeColor=Ui.White,
      Font=Ui.F(15,true),Cursor=Cursors.Hand},17,7,188,43);
    automatic.CheckedChanged+=(s,e)=>{
      try{home.ChangeAutomatic(automatic.Checked);RenderPage();Status(automatic.Checked?"실행 시와 매시간 정식 릴리즈를 확인합니다.":"자동 갱신을 껐습니다. 새로고침으로 직접 확인할 수 있습니다.");}
      catch(Exception x){Error(x);}
    };
    networkHint=L(top,"",216,6,546,46,14,Design.Sub);
    networkHint.TextAlign=ContentAlignment.MiddleRight;
    for(int i=0;i<4;i++){
      var c=E81Channel.All[i];int y=71+76*i;
      var row=Box(p,0,y,780,68,Design.Card);
      if(i==0){
        L(row,c.Title,16,5,210,30,16,Ui.White,true);
        selfLine=L(row,"",16,33,360,26,14,Design.Sub);
        selfButton=B(row,"갱신","get",2,379,12,93,43,SelfUpdate,14);
      }else{
        var choice=C(row,c.Title,"버전을 조회합니다.",false,0,0,474,68);
        choice.CheckedChanged+=(s,e)=>{if(page==6)UpdateButtons();};
        releaseChoices[c.Id]=choice;
      }
      var badge=L(row,"",480,7,174,54,14,Ui.Teal,true);badge.TextAlign=ContentAlignment.MiddleCenter;
      releaseBadges.Add(c.Id,badge);
      Link(row,"릴리즈 보기",656,17,117,()=>Browse(c.Releases+"/latest"));
    }
    repair=Put(p,new CheckBox{Text="같은 버전의 애드온도 복구",ForeColor=Design.Clear,Font=Ui.F(14),Cursor=Cursors.Hand},2,379,240,44);
    Tips.SetToolTip(repair,"선택한 애드온의 변경된 파일을 백업한 후 원래 버전으로 복구합니다. 개인 수정이 있으면 주의하세요.");
    L(p,"서명과 SHA-256을 확인한 자료만 적용합니다.",252,382,376,38,14,Design.Sub);
    Link(p,"백업 열기",650,385,125,OpenBackup);
  }
  void RenderPage(){
    if(states==null)return;
    bool offline=states.Any(s=>s.Info==null||s.Origin!=null&&s.Origin.StartsWith("연결 대기"));
    networkHint.Text=offline?"네트워크를 확인하고 새로고침을 눌러 주세요.":automatic.Checked?
      "설치된 항목만 자동 갱신합니다. 게임과 서버를 강제로 끄지 않습니다.":"자동 갱신이 꺼져 있습니다. 새로고침으로 최신 버전을 확인하세요.";
    foreach(var s in states){
      var c=s.Channel;
      var badge=releaseBadges[c.Id];
      bool waiting=s.Newer&&c.Id!="launcher"&&(c.Id=="ko"?rt.Busy:game!=null&&Language.Running(Path.GetDirectoryName(game)));
      string status=waiting?(c.Id=="ko"?"서버 종료 후":"게임 종료 후"):s.Summary;
      badge.Text=status;badge.ForeColor=s.Issue!=null?Ui.Gold:s.Newer?Ui.Gold:s.Available?Ui.Teal:Ui.Quiet;
      Tips.SetToolTip(badge,s.Origin??status);
      bool cached=s.Origin!=null&&s.Origin.StartsWith("연결 대기");
      string versions="설치   "+s.From+(cached?"      →      보관   ":"      →      최신   ")+(s.Info==null?"—":s.To);
      if(c.Id=="launcher"){
        selfLine.Text=versions;selfButton.Enabled=s.Newer;selfButton.Text=s.Newer?"갱신":"최신";
        if(s.Info==null||s.Installed>s.Info.Version)selfButton.Text="대기";
      }else{
        var choice=releaseChoices[c.Id];
        choice.Enabled=s.Available;
        choice.Detail=versions;
        choice.AccessibleDescription=versions+"   "+status;
        choice.Invalidate();
      }
    }
  }
  void UseStatus(ReleaseStatus[] data){
    states=data;
    foreach(var s in states.Where(x=>x.Channel.Id!="launcher")){
      var choice=releaseChoices[s.Channel.Id];
      choice.Checked=s.Available&&(s.Newer||s.Installed==null||s.Legacy);
    }
    RenderPage();UpdateButtons();
  }
  void ShowUpdates(){
    UseStatus(ReleaseStatus.Check(root,game,new WorkReport(),false));
    Status("새로고침으로 GitHub 최신 버전을 확인하세요.");
    if(fetched==0) {
      fetched=1;
      if(IsHandleCreated)BeginInvoke(new Action(RefreshReleases));
      else Shown+=(s,e)=>{if(page==6)BeginInvoke(new Action(RefreshReleases));};
    }
  }
  async void RefreshReleases(){
    if(Busy||IsDisposed||page!=6)return;
    var w=new WorkReport();SetBusy(w);
    try {
      Status("GitHub 정식 릴리즈를 확인합니다.",-1);
      var data=await Task.Run(()=>ReleaseStatus.Check(root,game,w,true));
      w.Check();
      UseStatus(data);
      if(ServerFiles.SamePath(game,home.SelectedGame)||game==null&&home.SelectedGame==null)home.Receive(data);
      bool failed=data.Any(x=>x.Info==null);
      string message=failed?"연결 보류 또는 검증 실패 · 상태에 마우스를 올려 보세요.":
        DateTime.Now.ToString("HH:mm")+" 확인   ·   "+data.Count(x=>x.Newer)+"개 새 버전";
      if(!string.IsNullOrEmpty(home.ReleaseIssue))message="자동 적용 보류  ·  "+home.ReleaseIssue;
      Status(message,failed?0:100);Tips.SetToolTip(MessageLine,message);
    }catch(Exception x){Error(x);}finally{Unlock();}
  }
  void SelfUpdate(){
    if(Busy||states==null)return;
    var s=states.First(x=>x.Channel.Id=="launcher");
    if(!s.Newer)return;
    if(!Confirm("통합 런처 "+s.From+" → "+s.To+"\n\n현재 런처를 백업하고 새 버전으로 다시 엽니다. 서버와 게임은 계속 실행됩니다.\n저장하지 않은 설정은 닫힙니다. 지금 갱신할까요?"))return;
    RequestedUpdate=s.Info;Close();
  }
}
