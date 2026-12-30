using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

// Keep the population draft independent of the advanced world.conf editor.
// No SQL or archive work on a paint, keystroke or monitor tick.
sealed partial class Hub {
  bool countView=true,bindingCounts;
  Panel countPane,countSummary;
  readonly Panel[] countCards=new Panel[3];
  readonly Label[] countTypes=new Label[3],countCurrent=new Label[3],countOnline=new Label[3];
  readonly TextBox[] botNumbers=new TextBox[3];
  readonly string[] countKinds={"필드봇","결투봇","대도시봇"};
  Btn useLocations,useDistribution;
  bool followField;
  Label countLive,countHelp,countTotal,countEffect,countWarning,countWhen;
  Btn refreshCounts,saveCounts,resetCounts,cancelReservation;
  string[] byMode=new string[2];
  BotPopulation countSource;
  PendingBots reservation;
  string reservationStamp,reservationIssue;
  bool HasCountReservation{get{return reservationStamp!=null||reservationIssue!=null;}}
  void ChooseLocation(bool follow){
    if(followField==follow||countSource==null||Busy)return;
    byMode[followField?1:0]=botNumbers[0].Text;
    followField=follow;
    botNumbers[0].Text=byMode[follow?1:0]??"";
    PulseFields();
    botNumbers[0].Focus();botNumbers[0].SelectAll();
  }
  void LocationButton(Btn b,bool selected,bool editable){
    b.Enabled=editable;
    int style=selected&&editable?1:3;
    if(b.Kind!=style){b.Kind=style;b.Invalidate();}
    b.AccessibleDescription=!editable?"배치 조회 및 예약 상태 확인 필요":selected?"선택됨":"이 방식으로 편집";
  }
  bool EditConflict{get{return draft.Keys.Any(k=>k==MapWorkers.Bots||k=="PlayerBots.DynamicManagement"||k=="PlayerBots.ForceActive"||k=="PlayerBots.PlayerbotEnableWorld");}}
  bool DirtyCounts{
    get{
      if(countSource==null||bindingCounts)return false;
      string error;var goal=InputBudget(out error);
      return goal==null||!goal.Same(countSource.Current);
    }
  }
  void MakeCounts(){
    countPane=Box(panels[3],0,45,780,389,Design.Canvas);
    countLive=L(countPane,"실제 접속 확인 중",2,0,607,34,15,Ui.White,true);
    refreshCounts=B(countPane,"배치 조회","refresh",2,635,0,145,34,()=>LoadFieldReport(true),14);
    Tips.SetToolTip(refreshCounts,"저장된 필드 74곳과 결투·도시 13개 지점을 확인합니다. 월드가 꺼져 있으면 DB를 잠시 켤지 먼저 묻습니다.   F5");
    useDistribution=B(countPane,"전체 필드 분산","world",1,1,43,151,37,()=>ChooseLocation(false),14);
    useLocations=B(countPane,"유저 위치 우선","map",2,159,43,157,37,()=>ChooseLocation(true),14);
    useDistribution.TabFace=useLocations.TabFace=true;
    Tips.SetToolTip(useDistribution,"전체 필드에 지정한 인원을 나눕니다. 편집한 뒤 배치 저장 또는 예약을 눌러야 반영됩니다.");
    Tips.SetToolTip(useLocations,"유저가 있는 필드 한 곳당 배치할 인원을 직접 입력하세요. 서버가 지역 활성화와 회수를 담당합니다.");
    countHelp=L(countPane,"",333,40,443,43,14,Design.Sub);
    for(int i=0;i<3;i++){
      var card=countCards[i]=Box(countPane,0,94,244,106,Design.Card);
      countTypes[i]=L(card,countKinds[i],15,4,210,29,17,Interior.Gold,true);
      countCurrent[i]=L(card,"저장값 확인 전",15,36,118,32,14,Ui.White);
      var input=botNumbers[i]=ValueInput(card,130,35,100,countKinds[i]+" 배치 인원",9);
      input.TabIndex=i;input.ShortcutsEnabled=true;
      input.TextChanged+=(s,e)=>{if(!bindingCounts)PulseFields();};
      input.KeyDown+=(s,e)=>{if(!e.Control&&e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;if(saveCounts.Enabled)SaveCounts();}};
      countOnline[i]=L(card,"접속 확인 중",15,71,216,28,13,Design.Sub);
      Tips.SetToolTip(input,new[]{"분산은 필드 전체 합계입니다. 유저 위치 우선은 유저가 있는 각 필드의 최대 인원입니다.",
        "결투 지점 7곳에 기존 가중치로 나눕니다. 결투 지역이 활성화될 때 생성됩니다.",
        "스톰윈드와 오그리마 6개 지점에 나눕니다. 홀수일 때는 한 명 차이가 납니다."}[i]+"\n0을 입력하면 그 종류의 배치 인원을 0명으로 저장합니다.");
    }
    countSummary=Box(countPane,0,211,780,76,Design.Card);
    countTotal=L(countSummary,"",15,4,750,34,19,Interior.Gold,true);
    countEffect=L(countSummary,"",15,38,750,32,14,Ui.White);
    countWarning=L(countPane,"",2,292,777,40,13,Design.Sub);
    countWhen=L(countPane,"",2,337,390,42,13,Design.Sub);
    resetCounts=B(countPane,"입력 되돌리기","back",2,410,337,155,42,ResetCounts,14);
    cancelReservation=B(countPane,"예약 취소","back",2,410,337,155,42,CancelCounts,14);
    saveCounts=B(countPane,"배치 저장","check",0,580,337,200,42,SaveCounts,15);
    Tips.SetToolTip(saveCounts,"변경 전후와 적용 시점을 먼저 확인합니다.   Ctrl + S");
    saveCounts.Enabled=false;cancelReservation.Visible=false;
    useDistribution.Enabled=useLocations.Enabled=false;foreach(var t in botNumbers)t.Enabled=false;
    CheckCountReservation();
  }
  void FitCounts(int w,int h){
    if(countPane==null||w<770||h<330)return;
    countPane.Size=new Size(w,h);
    int gap=Math.Max(10,Math.Min(18,w/70)),cw=(w-2*gap)/3;
    int pad=Math.Min(18,Math.Max(0,(h-380)/9));
    int top=90+pad*2,ch=105+2*pad;
    int summary=top+ch+gap,actions=h-49;
    int band=Math.Min(112,Math.Max(66,actions-summary-46-pad));
    countLive.SetBounds(2,0,w-161,34);
    refreshCounts.Left=w-refreshCounts.Width;
    useDistribution.Top=useLocations.Top=43+pad;
    countHelp.SetBounds(333,39+pad,w-335,43);
    for(int i=0;i<3;i++){
      int x=(cw+gap)*i,wide=i==2?w-x:cw;
      countCards[i].SetBounds(x,top,wide,ch);
      countTypes[i].SetBounds(15,4+pad/2,wide-30,29);
      var frame=botNumbers[i].Parent.Parent;
      frame.Location=new Point(wide-115,(ch-33)/2);
      countCurrent[i].SetBounds(15,frame.Top,frame.Left-19,33);
      countOnline[i].SetBounds(15,ch-34-pad/2,wide-28,28);
    }
    countSummary.SetBounds(0,summary,w,band);
    countTotal.SetBounds(15,band/2-33,w-30,34);
    countEffect.SetBounds(15,band/2+1,w-30,32);
    countWarning.SetBounds(2,summary+band+2,w-4,Math.Max(24,actions-summary-band-4));
    countWhen.SetBounds(2,actions,w-389,42);
    saveCounts.SetBounds(w-201,actions,201,42);
    resetCounts.SetBounds(w-369,actions,155,42);cancelReservation.Bounds=resetCounts.Bounds;
  }
  void BindCounts(){
    if(countPane==null||readZones==null||readZones.Population==null||DirtyCounts)return;
    if(countSource==null||countSource.Fingerprint!=readZones.Population.Fingerprint)ResetCounts();
  }
  void ResetCounts(){
    if(readZones==null||readZones.Population==null)return;
    countSource=readZones.Population;
    var b=countSource.Current;
    bindingCounts=true;
    try{
      // Don't copy a whole-server budget into every zone when switching.
      byMode[0]=b.Follow?(b.Field==0?"0":""):b.Field.ToString();
      byMode[1]=b.Follow?b.Field.ToString():(b.Field==0?"0":"12");
      followField=b.Follow;
      botNumbers[0].Text=b.Field.ToString();
      botNumbers[1].Text=b.Duel.ToString();
      botNumbers[2].Text=b.City.ToString();
    }finally{bindingCounts=false;}
    PulseFields();
  }
  BotBudget InputBudget(out string error){
    error=null;
    if(countSource==null)return null;
    try{return new BotBudget(followField,BotBudget.Number(botNumbers[0].Text),BotBudget.Number(botNumbers[1].Text),BotBudget.Number(botNumbers[2].Text));}
    catch(InvalidDataException x){error=x.Message;return null;}
  }
  void CheckCountReservation(){
    reservation=null;reservationStamp=null;reservationIssue=null;
    try{
      reservationStamp=PendingBots.Stamp(root);
      if(reservationStamp!=null){
        reservation=PendingBots.Read(root);
        if(reservation==null||reservationStamp!=PendingBots.Stamp(root))throw new IOException("예약이 달라졌습니다. 다시 조회하세요.");
      }
    }catch(Exception){reservationIssue="예약 파일 확인 실패  ·  다시 조회하거나 기존 예약을 확인하세요.";}
  }
  bool BotLoopOn(){
    WorldRow n,w;int amount;
    return document!=null&&document.Single.TryGetValue(MapWorkers.Bots,out n)&&int.TryParse(n.Value,out amount)&&amount>0&&
      document.Single.TryGetValue("PlayerBots.PlayerbotEnableWorld",out w)&&w.Value=="1";
  }
  bool CountOnline{get{return rt.World.Ready&&rt.Sql.Ready;}}
  string CountIssue(BotBudget goal,string inputIssue){
    if(readingFields)return "배치 확인 중입니다.";
    if(HasCountReservation)return reservationIssue??"다음 시작 예약   ·   "+reservation.Goal.Summary+(reservation.Goal.Follow?"":"   ·   총 "+reservation.Goal.Total+"명");
    if(fieldFailure!=null)return "배치 조회 실패  ·  ‘배치 조회’를 눌러 다시 확인하세요.";
    if(readZones==null)return "‘배치 조회’를 누르면 이 서버에 저장된 인원을 불러옵니다.";
    if(readZones.Population==null||countSource==null)return readZones.PopulationIssue??"현재 배치 확인 불가";
    if(countSource.Fingerprint!=readZones.Population.Fingerprint)return "조회 후 배치가 달라졌습니다. ‘입력 되돌리기’를 눌러 최신 배치를 불러오세요.";
    if(document==null||rt.Issue!=null)return "월드 설정이나 서버 경로를 다시 확인하세요.";
    if(EditConflict)return "세부 설정의 봇 관련 변경을 먼저 저장하거나 취소하세요.";
    if(rt.Busy&&!CountOnline)return "서버의 시작 또는 종료가 끝나면 다시 조회하세요.";
    if(goal==null)return inputIssue??"인원을 확인하세요.";
    if(goal.Follow&&!BotLayout.ReadyForDynamic(document))return "유저 위치 우선에는 필드 봇 켜기, 동적 관리 켜기, 강제 활성화 끄기가 필요합니다.";
    return null;
  }
  BotPopulation previewCounts;
  void PulseCounts(Snap s){
    var now=DateTime.UtcNow;
    var live=BotLive.From(s,now);
    countLive.Text=live==null?"실제 접속   ·   "+FieldReport.State(s,now):live.Text;
    countLive.ForeColor=live==null?Design.Sub:Ui.White;
    string problem;
    var goal=InputBudget(out problem);
    var issue=CountIssue(goal,problem);
    var db=readZones==null?null:readZones.Population;
    var curr=db==null?null:db.Current;
    bool readable=curr!=null&&countSource!=null;
    bool edit=readable&&!HasCountReservation;
    bool follow=followField;
    LocationButton(useDistribution,!follow,edit);LocationButton(useLocations,follow,edit);
    countHelp.Text=!readable?"배치를 확인한 뒤 두 방식 중 하나를 선택하세요.":follow?
      "유저가 있는 필드마다 배치합니다. 같은 필드는 한 번만 셉니다.":
      "지정한 필드봇을 74곳에 나눕니다. 결투와 대도시는 별도입니다.";
    for(int i=0;i<3;i++){
      botNumbers[i].Enabled=edit;
      countTypes[i].Text=i==0?(follow?"필드봇  ·  지역당":"필드봇  ·  전체"):countKinds[i];
      countCurrent[i].Text=!readable?(readingFields?"확인 중":readZones==null&&fieldFailure==null?"조회 전":"확인 불가"):
        (i==0?(curr.Follow?"지역당 ":"전체 "):"저장 ")+(i==0?curr.Field:i==1?curr.Duel:curr.City)+"명";
      var number=i==0&&follow?"지역당 필드봇":countKinds[i];
      botNumbers[i].AccessibleName=number+" 인원";
      countOnline[i].Text=live==null?"접속   ·   "+FieldReport.State(s,now):
        live.Unknown==live.Total&&live.Unknown>0?"접속 역할 확인 불가":
        (live.Unknown==0?"실제 접속 ":"역할 확인 ")+(i==0?live.Field:i==1?live.Duel:live.City)+"명";
      countOnline[i].ForeColor=live==null||live.Unknown!=0?Design.Sub:Ui.Teal;
    }
    bool current=readable&&countSource.Fingerprint==db.Fingerprint;
    bool changed=current&&goal!=null&&!goal.Same(curr);
    countTotal.Text=!current?"배치 합계   ·   "+(readingFields?"확인 중":countSource==null&&readZones==null&&fieldFailure==null?"조회 전":"확인 불가"):
      goal==null?"입력한 인원을 확인하세요":(changed?"변경 후   ":"")+goal.TotalLabel;
    countTotal.ForeColor=current&&goal==null?Ui.Red:Interior.Gold;
    if(!current||goal==null)countEffect.Text="필드·결투·대도시의 배치 인원과 실제 접속 수를 구분해 표시합니다.";
    else if(!BotLoopOn())countEffect.Text="봇 구동값 또는 필드 봇 설정을 확인하세요. 인원만 저장하면 봇이 자동으로 켜지지 않습니다.";
    else if(follow){
      if(previewCounts==null||!previewCounts.Current.Same(goal))previewCounts=countSource.Build(goal);
      var loc=previewCounts.Active(readZones,s,now);
      if(loc!=null){
        countTotal.Text=(changed?"변경 후   ":"")+"현재 위치 기준 배치 예상  "+loc.Expected+"명  ·  유저 필드 "+loc.Zones+"곳";
        countEffect.Text=loc.Summary+"   ·   기타 별도"+(loc.Zones>0?"   ·   "+loc.Areas:"   ·   대도시만 상시 배치");
      }else countEffect.Text="유저 위치 기준 예상 합계   ·   "+(live==null?FieldReport.State(s,now):"위치 확인 불가");
    }else countEffect.Text="필드 "+goal.Field+"명    +    결투 "+goal.Duel+"명    +    대도시 "+goal.City+"명"+
      (live==null?"":"      ·      현재 접속 전체 "+live.Total+"명");
    countWarning.Text=issue??(follow?"여러 필드가 활성화되면 인원이 늘어납니다. 결투봇은 해당 지역이 활성화될 때 배치됩니다.":
      "숫자 칸에 인원을 입력하세요. 0은 해당 배치 끄기입니다. 이동·대기열·기타 봇에 따라 실제 인원은 달라집니다.");
    countWarning.ForeColor=issue==null?Design.Sub:fieldFailure!=null||reservationIssue!=null||problem!=null?Ui.Red:Interior.Gold;
    countWhen.Text=HasCountReservation?"원본 DB는 적용 직전에 백업합니다.":
      !readable?"배치 조회만으로는 값이 바뀌지 않습니다.":CountOnline?"월드는 계속 실행됩니다. 다음 시작에 반영합니다.":"저장 후 다음 월드 시작부터 반영합니다.";
    cancelReservation.Visible=HasCountReservation;
    cancelReservation.Enabled=reservationStamp!=null&&!readingFields&&(rt.World.Off||CountOnline);
    resetCounts.Visible=!HasCountReservation;resetCounts.Enabled=readable&&(!current||DirtyCounts)&&!readingFields;
    saveCounts.Text=saveCounts.AccessibleName=CountOnline?"다음 시작에 예약":"배치 저장";
    saveCounts.Enabled=changed&&issue==null;
  }
  void CancelCounts(){
    if(Busy||readingFields||reservationStamp==null)return;
    string stamp=reservationStamp;
    if(!Confirm((reservation==null?"확인할 수 없는 예약 파일을 백업 폴더로 옮길까요?":reservation.Goal.Summary+"\n다음 시작에 적용할 예약을 취소할까요?")+"\n저장된 DB는 바뀌지 않습니다."))return;
    try{
      var status=new ServerRuntime(root);status.Poll();
      if(!status.World.Off&&(!status.Sql.Ready||!status.World.Ready))throw new IOException("서버 시작 또는 종료가 끝난 뒤 다시 확인하세요.");
      PendingBots.Cancel(root,stamp);Status("예약을 취소했습니다. 원래 배치를 유지합니다.");
    }finally{CheckCountReservation();PulseFields();}
  }
  async void SaveCounts(){
    if(Busy||readingFields||!saveCounts.Enabled||!countView||showCatalogue||page!=3)return;
    Core job=null;
    try{
      ReadValues(false);
      var source=countSource;
      string why;var target=InputBudget(out why);var issue=CountIssue(target,why);
      if(issue!=null||target==null||source==null||target.Same(source.Current)){Status(issue??"현재 인원과 같습니다.");return;}
      var now=DateTime.UtcNow;
      var sample=home.FieldSample;
      bool online=CountOnline;
      var preview=source.Build(target);
      var placement=target.Follow?preview.Active(readZones,sample,now):null;
      var body=BotAdvisor.Explain(source,target,BotLive.From(sample,now),online,BotLoopOn());
      if(placement!=null)body+="\r\n현재 유저 필드 "+placement.Zones+"곳 기준 배치 예상   "+placement.Expected+"명  ·  기타 봇 제외";
      using(var review=new Review("봇 배치 미리보기",online?"현재 월드는 유지합니다. 다음 시작에 적용할까요?":"원본을 백업하고 변경한 배치를 저장할까요?",body,online?"배치 예약":"배치 저장",null)){
        if(review.ShowDialog(this)!=DialogResult.OK){Status("확인을 취소했습니다. 입력값만 유지합니다.");return;}
      }
      if(online!=CountOnline||readZones==null||readZones.Population==null||readZones.Population.Fingerprint!=source.Fingerprint)
        throw new IOException("서버 또는 배치가 달라졌습니다. 다시 확인하세요.");
      var progress=new WorkReport();var doc=document;
      SetBusy(progress);NoCancel();
      job=new Core(progress){Root=root};
      Status(online?"변경 전 배치를 검증하고 예약합니다.":"현재 배치와 백업을 확인합니다.",-1);
      var result=await Task.Run(()=>job.SaveBotBudget(doc,source,target,online));
      if(IsDisposed||Disposing)return;
      if(result==null||result.Population==null||(!job.BotReserved&&(!job.ZoneVerified||result.Population.Fingerprint!=preview.Fingerprint)))
        throw new IOException("저장 결과를 다시 조회해 주세요.");
      readZones=result;fieldFailure=null;fieldsRefresh=DateTime.MinValue;densityPicked=false;
      home.ActiveLayout=result.Profile.Name;
      SyncFieldPreset();
      ResetCounts();CheckCountReservation();
      Status(job.BotReserved?"다음 월드 시작에 배치를 적용합니다.":"배치 저장 확인   ·   다음 월드 시작부터 적용",100);
      using(var done=new Review(job.BotReserved?"다음 시작에 예약했습니다":"배치를 저장하고 확인했습니다",
        job.BotReserved?"월드와 접속 중인 캐릭터는 그대로입니다.":"다음 서버 재실행 시 적용됩니다.",
        target.Summary+"\r\n"+target.TotalLabel+"\r\n\r\n"+(job.BotReserved?
        "런처에서 다음에 서버를 켤 때 DB의 원래 배치를 대조하고 백업한 뒤 적용합니다. 그 전에 ‘인원 설정’에서 예약을 취소할 수 있습니다.":
        "원래 배치는 백업 폴더에 보관했습니다. 서버를 켠 뒤 ‘인원 설정’에서 실제 접속 인원을 확인하세요."),null,job.BotReserved?null:job.Backup.Where))
        done.ShowDialog(this);
    }catch(Exception x){
      if(IsDisposed||Disposing)return;
      if(job!=null&&job.Backup!=null&&job.Backup.Used){
        readZones=null;fieldFailure="저장 후 배치 확인 필요";
        Error(new IOException(x.Message+"\n현재 배치를 다시 조회하세요.\n백업   "+job.Backup.Where));
      }else Error(x);
      Status("배치를 다시 확인하세요.");
    }finally{
      if(!IsDisposed&&!Disposing){
        if(Busy)Unlock();
        CheckCountReservation();PulseFields();
      }
    }
  }
}
