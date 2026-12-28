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
  CheckBox repair;
  Label selfLine,networkHint;
  Btn selfButton;
  ReleaseStatus[] states;
  internal E81Info RequestedUpdate;
  int fetched;
  void ReleasePage(Panel p){
    var top=Box(p,0,0,780,59,Design.Bar);
    L(top,"●  자동 갱신 항상 켜짐",16,7,209,43,15,Ui.Teal,true);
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
        var choice=C(row,c.Title,"버전을 조회합니다.",true,0,0,474,68);
        choice.CheckedChanged+=(s,e)=>{if(page==6)UpdateButtons();};
        releaseChoices[c.Id]=choice;
      }
      var badge=L(row,"",480,7,174,54,14,Ui.Teal,true);badge.TextAlign=ContentAlignment.MiddleCenter;
      releaseBadges.Add(c.Id,badge);
      Link(row,"릴리즈 보기",656,17,117,()=>Browse(c.Releases+"/latest"));
    }
    repair=Put(p,new CheckBox{Checked=true,Text="같은 버전의 애드온도 복구",ForeColor=Design.Clear,Font=Ui.F(14),Cursor=Cursors.Hand},2,379,240,44);
    Tips.SetToolTip(repair,"선택한 애드온의 변경된 파일을 백업한 후 원래 버전으로 복구합니다. 개인 수정이 있으면 주의하세요.");
    L(p,"서명과 SHA-256을 확인한 자료만 적용합니다.",252,382,376,38,14,Design.Sub);
    Link(p,"백업 열기",650,385,125,OpenBackup);
  }
  void RenderPage(){
    if(states==null)return;
    bool offline=states.Any(s=>s.Info==null||s.Origin!=null&&s.Origin.StartsWith("연결 대기"));
    networkHint.Text=offline?"연결 후 자동으로 다시 확인합니다.":states.Any(x=>x.Pending)?
      "설정을 마치고 창을 닫으면 사용 중인 파일을 제외하고 자동 적용합니다.":
      "시작할 때와 10분마다 확인합니다. 설치된 항목만 자동으로 갱신합니다.";
    foreach(var s in states){
      var c=s.Channel;
      var badge=releaseBadges[c.Id];
      bool waiting=s.Pending&&c.Id!="launcher"&&(c.Id=="ko"?rt.Busy:game!=null&&Language.Running(Path.GetDirectoryName(game)));
      string status=waiting?(c.Id=="ko"?"서버 종료 후":"게임 종료 후"):s.Summary;
      badge.Text=status;badge.ForeColor=s.Issue!=null||s.Deferred||s.Pending?Ui.Gold:s.Available?Ui.Teal:Ui.Quiet;
      Tips.SetToolTip(badge,s.Deferred?"DB 수정 전으로 복구했습니다. 기록 확인 후 직접 다시 적용하거나 다음 버전을 기다리세요.":s.Origin??status);
      bool cached=s.Origin!=null&&s.Origin.StartsWith("연결 대기");
      string versions="설치   "+s.From+(cached?"      →      보관   ":"      →      최신   ")+(s.Info==null?"—":s.To);
      if(c.Id=="launcher"){
        selfLine.Text=versions;selfButton.Enabled=selfButton.Visible=s.Newer;selfButton.Text="갱신";
      }else{
        var choice=releaseChoices[c.Id];
        choice.Enabled=s.Available;
        if(s.FixCount>0)versions+="    ·    DB 수정 "+s.FixCount+"건 포함";
        choice.Detail=versions;
        choice.AccessibleDescription=versions+"   "+status;
        choice.Invalidate();
      }
    }
  }
  void UseStatus(ReleaseStatus[] data,bool preserve=false){
    var prior=states;
    states=data;
    foreach(var s in states.Where(x=>x.Channel.Id!="launcher")){
      var choice=releaseChoices[s.Channel.Id];
      bool wasAvailable=prior!=null&&prior.Any(x=>x.Channel.Id==s.Channel.Id&&x.Available);
      if(!preserve||!wasAvailable||!s.Available)choice.Checked=s.Available;
    }
    RenderPage();UpdateButtons();
  }
  void DisplayResult(ReleaseStatus[] data){
    bool failed=data.Any(x=>x.Info==null);
    bool offline=data.Any(x=>x.Origin!=null&&x.Origin.StartsWith("연결 대기"));
    string message=failed?"연결 보류 또는 검증 실패 · 상태에 마우스를 올려 보세요.":
      offline?"오프라인 보관본 확인   ·   연결 후 자동 재시도":
      DateTime.Now.ToString("HH:mm")+" 확인   ·   "+data.Count(x=>x.Newer)+"개 새 버전";
    int missing=data.Count(x=>x.Missing);
    if(missing>0)message+="   ·   복구 "+missing+"개";
    if(!string.IsNullOrEmpty(home.ReleaseIssue))message="자동 적용 보류  ·  "+home.ReleaseIssue.Split('\n')[0];
    Status(message,failed?0:100);Tips.SetToolTip(MessageLine,message);
  }
  void ShowUpdates(){
    if(fetched!=0&&states!=null){
      RenderPage();UpdateButtons();Status("설치 상태 확인 완료   ·   자동 갱신 항상 켜짐",100);return;
    }
    UseStatus(ReleaseStatus.Check(root,game,new WorkReport(),false));
    Status("GitHub 최신 버전을 자동으로 확인합니다.");
    fetched=1;
    if(IsHandleCreated)BeginInvoke(new Action(RefreshReleases));
    else Shown+=(s,e)=>{if(page==6)BeginInvoke(new Action(RefreshReleases));};
  }
  async void RefreshReleases(){
    if(Busy||IsDisposed||page!=6)return;
    var w=new WorkReport();SetBusy(w);
    try {
      Status("GitHub 정식 릴리즈를 확인합니다.",-1);
      var data=await home.EnsureReleases(true);
      if(data==null)throw new IOException("네트워크를 확인하세요. 자동으로 다시 시도합니다.");
      if(!ServerFiles.SamePath(game,home.SelectedGame)&&!(game==null&&home.SelectedGame==null)){
        data=await Task.Run(()=>ReleaseStatus.Check(root,game,w,false));
      }
      w.Check();
      UseStatus(data,true);
      DisplayResult(data);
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
