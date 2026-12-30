using System;
using System.Linq;
using System.IO;
using System.Text;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed class TuningPage:Studio {
  readonly Main owner;
  readonly string root;
  readonly Label hardware,reading,reason,profileNote,fileNote,logInfo,logDetail;
  readonly Panel proposal,log;
  readonly SettingsGrid grid;
  readonly Btn refresh,history,criteria,save,folder,mapAuto;
  Btn inspectBudget;
  readonly Btn[] profiles=new Btn[3];
  readonly GoldCheck[] use=new GoldCheck[TuningState.Count];
  readonly Label[] current=new Label[TuningState.Count],target=new Label[TuningState.Count],note=new Label[TuningState.Count];
  readonly Timer poll=new Timer{Interval=2000};
  TuningState data;
  string[] records=new string[0];
  TuningProfile profile,appliedProfile;
  FieldReport savedCountReport;
  int suggested=-1;
  bool choosing,loading,touched,automatic;
  internal TuningPage(Main main):base("판다리아  ·  PC 진단 및 추천 설정",1000,606){
    owner=main;root=owner.Server.Root;
    L(this,"PC 진단 및 추천 설정",19,0,335,45,24,Interior.Gold,true);
    mapAuto=B(this,"맵 스레드 확인 중","conf",2,357,4,198,36,ToggleMapAuto,14);
    mapAuto.Enabled=false;
    Tips.SetToolTip(mapAuto,"서버 시작 직전에 CPU와 봇 설정으로 맵 스레드를 정합니다. 눌러서 예상값을 확인하거나 해제하세요.");
    criteria=B(this,"추천 기준","info",2,563,4,125,36,Criteria,14);
    history=B(this,"부하 기록","log",2,696,4,138,36,SwitchLog,14);
    refresh=B(this,"다시 진단","refresh",2,842,4,139,36,()=>Diagnose(false),14);
    var hw=Box(this,19,50,962,62,Design.Bar);
    hardware=L(hw,"장치 확인 중",14,0,934,30,15,Ui.White,true);
    reading=L(hw,"",14,29,934,27,14,Interior.Soft);
    proposal=Box(this,19,118,962,420,Design.Canvas);
    for(int j=0;j<3;j++){
      int k=j;
      profiles[j]=B(proposal,TuningProfile.Choices[j].Name,"",3,j*143,0,137,36,()=>{touched=true;SelectProfile(k);},15);
      profiles[j].TabFace=true;
    }
    reason=L(proposal,"",442,0,519,36,13,Interior.Gold);
    profileNote=L(proposal,"",2,38,958,27,14,Ui.White,true);
    var head=Box(proposal,0,69,962,28,Design.Shade);
    L(head,"선택     변경할 항목",10,0,205,28,13,Design.Sub);
    L(head,"현재 / 저장값",259,0,130,28,13,Design.Sub);
    L(head,"제안값",422,0,115,28,13,Design.Sub);
    L(head,"적용 범위",566,0,355,28,13,Design.Sub);
    var names=new[]{"접속 봇 총인원","로컬 AI 대화"}.Concat(TuningKeys.Labels).Concat(new[]{"로컬 AI 스레드","맵 스레드"}).ToArray();
    for(int i=0;i<use.Length;i++){
      int index=i;
      var row=Box(proposal,0,100+i*35,962,33,Design.Card);
      use[i]=Put(row,new GoldCheck{Text="     "+names[i],ForeColor=Ui.White,Font=Ui.F(15,true),AccessibleName=names[i],Enabled=false},13,0,233,33);
      use[i].CheckedChanged+=(s,e)=>{
        if(choosing)return;
        touched=true;
        if(index<2)ThreadRows(false);
        Buttons();
      };
      current[i]=L(row,"확인 중",259,0,135,33,15,Interior.Soft);
      L(row,"→",386,0,31,33,16,Interior.Soft);
      target[i]=L(row,"—",422,0,130,33,16,Interior.Gold,true);
      note[i]=L(row,"",566,0,386,33,13,Design.Sub);
      if(index==0){
        inspectBudget=B(row,"배치 조회","refresh",1,826,1,126,31,InspectBudget,13);
        inspectBudget.Visible=false;
      }
    }
    fileNote=L(proposal,"",2,380,958,39,13,Interior.Soft);
    log=Box(this,19,118,962,420,Design.Canvas);
    logInfo=L(log,"",2,1,799,38,14,Interior.Gold,true);
    folder=B(log,"기록 폴더","folder",2,815,0,147,38,()=>{
      var dir=PerformanceJournal.Folder(root);SafeFiles.NoLinks(root,dir);
      if(!Directory.Exists(dir))throw new IOException("저장된 기록이 없습니다.");Browse(dir);
    },14);
    grid=Put(log,new SettingsGrid(),0,47,962,269);
    grid.Columns.Clear();
    string[] titles={"측정 시각","CPU","RAM","GPU","VRAM","월드","게임","접속 봇","봇 구동값","AI"};
    int[] widths={178,85,85,85,85,85,85,83,80,70};
    for(int i=0;i<titles.Length;i++)grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=titles[i],ReadOnly=true,Width=widths[i],SortMode=DataGridViewColumnSortMode.NotSortable});
    grid.AccessibleName="측정 기록. 행을 고르면 당시 저장된 서버와 게임 설정이 표시됩니다.";
    grid.RowTemplate.Height=27;grid.ColumnHeadersHeight=26;
    grid.CellValueNeeded+=(s,e)=>{
      if(e.RowIndex<0||e.RowIndex>=records.Length||e.ColumnIndex<0)return;
      var f=records[e.RowIndex].Split('\t');
      int k=new[]{0,1,2,3,4,7,8,10,19,20}[e.ColumnIndex];
      e.Value=k==20?TuningState.Show(1,f[k]):f[k]+(k>=1&&k<=4&&TuningKeys.Number(f[k])!="—"?"%":"");
    };
    grid.CurrentCellChanged+=(s,e)=>Detail();
    logDetail=L(log,"",4,320,954,96,14,Ui.White);
    log.Visible=false;
    Footer(21,557,607);
    save=B(this,"선택 적용","ok",0,650,547,198,48,ApplyProfile,16);save.Enabled=false;
    CloseButton=B(this,"닫기","back",3,860,547,121,48,StopOrClose,15);
    Shown+=(s,e)=>{Reading();Diagnose(true);poll.Start();};
    poll.Tick+=(s,e)=>{Reading();if(log.Visible)UpdateLogText();};
    Disposed+=(s,e)=>poll.Dispose();
  }
  void ShowMapAuto(){
    bool valid=data!=null&&data.WorldIssue==null&&data.Allowed[TuningState.MapSlot];
    automatic=false;
    try{
      if(valid)automatic=MapWorkers.Automatic(root,data.Values[TuningState.MapSlot]);
    }catch(Exception){valid=false;}
    mapAuto.Enabled=valid&&!Busy&&!loading;
    mapAuto.Text=mapAuto.AccessibleName=!valid?"맵 스레드 확인 불가":automatic?"맵 스레드 자동 · 켜짐":"맵 스레드 자동 · 꺼짐";
    if(valid)ThreadRows(false);
  }
  void ToggleMapAuto(){
    if(Busy||loading||data==null||data.WorldIssue!=null||!mapAuto.Enabled)return;
    try{
      var rt=new ServerRuntime(root);
      data.Doc.EnsureSame(rt.WorldConf);
      string n=rt.Get(MapWorkers.Key),reason;
      bool was=MapWorkers.Automatic(root,n);
      int proposed=MapWorkers.Suggest(rt,out reason);
      if(!was&&proposed==0){Status(reason);return;}
      string action=was?"자동 끄기":"자동 켜기";
      string detail=was?"맵 스레드 "+n+"개를 그대로 두고 다음 실행부터 자동 조절을 중지합니다.":
        reason+"\r\n현재 "+n+"개  →  다음 시작 예상 "+proposed+"개\r\n\r\n"+
        "서버를 켜기 전에 실제 설정을 다시 확인하고, 값이 다르면 원본을 백업한 뒤 맵 스레드만 바꿉니다.\r\n"+
        "봇 사용 중 여러 스레드에서 멈춘 사례가 있어 1개로 제한합니다.\r\n"+
        "봇 구동값이 0이면 사용 가능한 물리 코어가 4개 미만이면 1개, 4~7개면 2개, 8개 이상이면 4개입니다.\r\n"+
        "월드 설정에서 맵 스레드를 직접 바꾸면 자동 조절을 중단합니다.";
      using(var review=new Review("맵 스레드 자동 조절",was?"자동 조절을 끌까요?":"다음 월드 시작부터 자동으로 맞출까요?",
        detail+"\r\n\r\n봇 수와 AI 설정, 실행 중인 월드는 바꾸지 않습니다.",action,null)){
        if(review.ShowDialog(this)!=DialogResult.OK)return;
      }
      data.Doc.EnsureSame(rt.WorldConf);
      if(MapWorkers.Automatic(root,n)!=was)throw new IOException("맵 자동 설정이 바뀌었습니다. 다시 진단하세요.");
      MapWorkers.SetAutomatic(root,n,!was);
      ShowMapAuto();
      Status(was?"자동 조절을 껐습니다. 저장된 값을 유지합니다.":"맵 스레드 자동 조절을 켰습니다. 다음 월드 시작 전에 다시 계산합니다.");
    }catch(Exception ex){Error(ex);}
  }
  void Reading(){
    var h=owner.Measures;var s=h.Data;
    bool startup=s.At<=0&&(s.CpuPending||s.GpuPending);
    string ram=s.RamTotal>0?Health.Bytes(s.RamTotal):startup?"확인 중":"확인 불가";
    string vram=s.VramTotal>0?Health.Bytes(s.VramTotal):startup?"확인 중":"확인 불가";
    string cores=data==null?"확인 중":data.Cores>0?data.Cores+"코어":"확인 불가";
    hardware.Text="CPU 물리 "+cores+"  ·  논리 "+Environment.ProcessorCount+"개     ·     RAM "+ram+"     ·     "+(String.IsNullOrEmpty(s.Card)?(startup?"그래픽 장치 확인 중":"그래픽 장치 확인 불가"):s.Card)+"     ·     전용 VRAM "+vram;
    Tips.SetToolTip(hardware,hardware.Text);
    reading.Text=h.Headline+"      CPU "+Health.Percent(s.Cpu,s.CpuPending)+"     RAM "+Health.Percent(s.Ram,startup)+"     GPU "+Health.Percent(s.Gpu,s.GpuPending)+"     VRAM "+Health.Percent(s.Vram,startup)+"      ·      "+h.ModelLine;
    Tips.SetToolTip(reading,h.Evidence+"\n공유 GPU 메모리 사용량  "+Health.Bytes(s.SharedUsed)+"   ·   전용 VRAM과 구분합니다.");
    if(!touched&&data!=null&&!Busy&&!loading&&!log.Visible){
      string msg;int n=TuningProfile.Suggest(h,Environment.ProcessorCount,out msg);
      if(n!=suggested||reason.Text!=msg){
        suggested=n;reason.Text=msg;Tips.SetToolTip(reason,msg);SelectProfile(n);
      }
    }
  }
  async void Diagnose(bool first){
    if(Busy||loading)return;
    if(log.Visible){ReloadLog();return;}
    var recent=savedCountReport;var recentTier=appliedProfile;
    savedCountReport=null;appliedProfile=null;
    loading=true;mapAuto.Enabled=refresh.Enabled=proposal.Enabled=save.Enabled=history.Enabled=false;
    try{
      Status("설정 파일과 실행 상태를 확인합니다.");
      string game=owner.SelectedGame;
      var state=await Task.Run(()=>new TuningState(root,game));
      if(IsDisposed||Disposing)return;
      if(state.WorldOn){
        try{
          var placement=await owner.OnlineZones(true);
          if(IsDisposed||Disposing)return;
          state.Attach(placement,owner.FieldSample);
        }catch{state.Attach(null,owner.FieldSample);state.PlacementIssue="배치 확인 실패 · 다시 진단";}
      }
      else if(state.CanReadOffline&&recent!=null&&recent.Population!=null&&!state.Reserved&&state.WorldIssue==null)
        state.Attach(recent,null);
      data=state;touched=recentTier!=null;Reading();
      string explanation;
      suggested=TuningProfile.Suggest(owner.Measures,Environment.ProcessorCount,out explanation);
      reason.Text=explanation;Tips.SetToolTip(reason,explanation);
      SelectProfile(recentTier!=null?Array.IndexOf(TuningProfile.Choices,recentTier):suggested);
    }catch(Exception ex){
      data=null;profile=null;
      if(!IsDisposed&&!Disposing)Error(ex);
    }
    finally{
      loading=false;
      if(!IsDisposed&&!Disposing){refresh.Enabled=history.Enabled=true;proposal.Enabled=data!=null;ShowMapAuto();Buttons();}
    }
  }
  async void InspectBudget(){
    if(Busy||loading||data==null||!data.CanReadOffline||!Confirm("현재 배치를 확인하려고 이 서버의 DB만 잠시 켰다가 종료합니다.\n월드와 게임은 실행하지 않습니다. 계속할까요?"))return;
    var state=data;var work=new WorkReport();
    var prior=use.Select(b=>b.Checked).ToArray();var selected=profile;
    try{
      loading=true;BeginWork(work,true);mapAuto.Enabled=save.Enabled=proposal.Enabled=history.Enabled=refresh.Enabled=criteria.Enabled=false;
      Status("저장된 배치와 결투·도시 지점을 확인합니다.",-1);
      var fields=await Task.Run(()=>new Core(work){Root=root}.QueryFields(true));
      work.Check();state.Doc.EnsureSame(new ServerRuntime(root).WorldConf);
      state.Attach(fields,null);
    }catch(Exception ex){state.PlacementIssue="배치 조회 실패 · 다시 확인";Error(ex);}
    finally{
      EndWork();loading=false;refresh.Enabled=history.Enabled=criteria.Enabled=proposal.Enabled=true;
      SelectAfterInspect(selected,prior);
      ShowMapAuto();Buttons();
    }
  }
  void SelectAfterInspect(TuningProfile selected,bool[] prior){
    if(Busy)return;
    SelectProfile(Array.IndexOf(TuningProfile.Choices,selected));
    choosing=true;
    try{for(int i=1;i<use.Length;i++)if(use[i].Enabled)use[i].Checked=prior[i];}
    finally{choosing=false;}
    ThreadRows(false);
  }
  void BudgetRow(){
    var goal=data.Proposal(profile);
    var now=data.Budget;
    bool request=data.CanReadOffline&&now==null&&!data.Reserved&&data.WorldIssue==null;
    inspectBudget.Visible=request;
    note[0].Width=request?250:386;
    string message;
    if(data.Reserved)message="예약 대기 · 봇 설정에서 확인";
    else if(request)message=data.PlacementIssue??"DB에서 저장 배치 확인";
    else if(data.PlacementIssue!=null)message=data.PlacementIssue;
    else if(profile==null)message="사양을 선택하세요.";
    else if(goal==null&&data.Live!=null&&data.Live.Other>=BotBudget.Number(profile.Values[0]))message="기타 봇만으로 목표 이상 · 직접 확인 필요";
    else if(goal==null)message="배치 조건 또는 접속 현황 확인 필요";
    else{
      message=(goal.Follow?"필드당 ":"필드 ")+goal.Field+"   결투 "+goal.Duel+"   도시 "+goal.City+
        (data.Live!=null?"   + 기타 "+data.Live.Other:"   ·   기타 미측정");
      if(data.Values[0]=="0")message+="   ·   체크 시 켜짐";
      else if(!use[0].Enabled)message+="   ·   동일";
    }
    current[0].Text=data.Live!=null?"실측 "+data.Live.Total+"명":data.WorldOn||!data.CanReadOffline?"확인 불가":now==null?"서버 꺼짐":now.Follow?"필드당 "+now.Field+"명":"배치 "+now.Total+"명";
    target[0].Text=profile==null?"—":"목표 "+profile.Values[0]+"명";
    note[0].Text=message;
    var help=(now==null?"":now.Summary+"\n")+(data.Live==null?"서버가 꺼진 경우 기본 배치만 비교합니다.":data.Live.Text)+
      "\n"+message+"\n기타 인원과 활성 지역 수에 따라 접속 총원은 달라집니다.";
    Tips.SetToolTip(use[0],help);Tips.SetToolTip(current[0],help);Tips.SetToolTip(note[0],help);use[0].AccessibleDescription=help;
    if(profile!=null){
      var expected=data.Projection(goal);
      profileNote.Text=(data.Live!=null?data.Live.Text:"실제 접속 수 "+(data.WorldOn?"확인 불가":"미측정"))+
        (expected!=null?"   ·   유저 필드 "+expected.Zones+"곳   ·   변경 시 "+(expected.Expected+data.Live.Other)+"명 예상":
        data.WorldOn?"   ·   진단 시점 기준":now!=null&&now.Follow?"   ·   유저 필드 1곳과 결투 전 지점 가정":"   ·   서버가 꺼져 있으면 기본 배치로 비교합니다.");
    }
  }
  void SelectProfile(int n){
    if(data==null||Busy)return;
    choosing=true;
    try{
      profile=n>=0?TuningProfile.Choices[n]:null;
      for(int i=0;i<3;i++){
        var b=profiles[i];
        b.Kind=i==n?1:3;
        b.Text=b.AccessibleName=TuningProfile.Choices[i].Name+(i==suggested?"  · 추천":"");b.Invalidate();
      }
      profileNote.Text=n<0?"원하는 사양을 직접 선택해 비교할 수 있습니다.":"선택한 "+profile.Name+" 비교안   ·   "+(suggested<0?"직접 선택":n==suggested?"진단 후보":"직접 선택")+"   ·   실제 FPS와 접속 봇 수는 달라질 수 있습니다.";
      for(int i=0;i<6;i++){
        string v=data.Values[i];bool ok=profile!=null&&data.Possible(i,profile);
        current[i].Text=TuningState.Show(i,v);
        target[i].Text=profile==null?"—":TuningState.Show(i,profile.Values[i]);
        bool optIn=i==0&&v=="0"||i==1&&profile!=null&&profile.AI&&(v=="0"||data.Whisper!="1"||data.Chat!="1");
        use[i].Enabled=ok;use[i].Checked=ok&&!optIn;
        string text=profile==null?"비교안 선택 대기":!data.Allowed[i]?i>=2&&data.Active?"게임 종료 후 다시 진단":"기존 파일 또는 값 확인 필요":
          i==1&&profile.AI&&data.OtherModel?"별도 모델 보호 · 월드 설정에서 확인":i==1&&profile.AI&&!data.ModelPresent?"간편 설치에서 모델 먼저 확인":!ok&&i==1&&profile.AI&&(data.Chat==null||data.Whisper==null)?"대화 설정 확인 필요":
          !ok?"동일 · 유지":optIn?"현재 꺼짐 · 직접 체크해야 켜집니다":i==0?"접속 총인원 목표":
          i==1?profile.AI?"일반 대화·귓속말 응답 포함":"로컬 AI만 끔 · 기존 모델 유지":TuningKeys.Graphics[i-2]+"   ·   다음 게임 실행";
        note[i].Text=text;Tips.SetToolTip(use[i],text);Tips.SetToolTip(note[i],text);
      }
      BudgetRow();
      ThreadRows(true);
      fileNote.Text=(data.WorldIssue??"서버는 월드 설정과 같은 검증·백업을 거칩니다.")+"    "+(data.GameIssue??"그래픽은 한국어·접속 주소와 별도로 저장합니다.")+
        "\r\n"+(data.Values[1]=="0"?"기존 AI 끄기를 유지합니다. 켜려면 직접 체크하세요.":"직접 고른 사양과 체크 상태는 다시 진단하기 전까지 유지합니다.");
    }finally{choosing=false;}
    Buttons();
  }
  void ThreadRows(bool reset){
    if(data==null)return;
    bool before=choosing;
    choosing=true;
    try{
      for(int i=TuningState.AiSlot;i<TuningState.Count;i++){
        bool ai=i==TuningState.AiSlot;
        int candidate=data.Threads(i,profile,use[0].Checked,use[1].Checked);
        string v=data.Values[i],next=candidate>0?candidate.ToString():"—";
        current[i].Text=TuningState.Show(i,v);
        target[i].Text=TuningState.Show(i,next);
        use[i].Enabled=candidate>0&&next!=v;
        if(reset||!use[i].Enabled)use[i].Checked=false;
        string details=profile==null?"비교안 선택 대기":!data.Allowed[i]||data.WorldIssue!=null?"현재 설정 유지 · 값 확인 필요":
          ai&&data.OtherModel?"별도 모델 설정 유지":ai&&!data.ModelPresent?"로컬 AI 모델 확인 필요":
          ai&&(data.Cores<=0||data.Cores>Environment.ProcessorCount)?"물리 코어 확인 불가 · 현재값 유지":
          candidate<=0?(ai?"AI 꺼짐 또는 설정 미확인 · 유지":"CPU 또는 설정 미확인 · 유지"):
          ai?"물리 "+data.Cores+"코어 기준 · AI 처리"+(next==v?" · 동일":" · 직접 선택"):
          (use[0].Checked?profile.Values[0]:data.Values[0])!="0"?"봇 사용 시 1개로 제한":"사용 가능 "+data.MapBudget+"코어 기준";
        if(!ai&&candidate>0)details+=automatic?(next==v?" · 시작 시 자동":" · 시작 시 자동, 직접 저장 시 자동 해제"):(next==v?" · 동일":" · 직접 선택");
        note[i].Text=details;
        Tips.SetToolTip(use[i],details);Tips.SetToolTip(note[i],details);
        use[i].AccessibleDescription=details;
      }
    }finally{choosing=before;}
  }
  void Buttons(){
    if(Busy||loading||log.Visible)return;
    if(data==null){save.Enabled=false;Status("진단 결과를 확인할 수 없습니다. 다시 진단하세요.");return;}
    int count=use.Count(c=>c.Checked&&c.Enabled);
    save.Enabled=count>0;
    Status(count>0?count+"개 선택   ·   적용 전에 변경값과 반영 시점을 확인합니다.":"값을 바꾸려면 사양과 적용할 항목을 선택하세요.");
  }
  void Criteria(){
    const string text="실제 성능을 보장하는 등급이 아닙니다. 게임과 서버를 함께 쓸 때 비교를 시작할 기준입니다.\r\n\r\n"+
      "저사양   ·   봇 100명, 로컬 AI 끄기, 그래픽 400 / 10 / 25 / 512\r\n"+
      "중사양   ·   논리 CPU 6개, RAM 15 GiB, 전용 VRAM 3.5 GiB 이상\r\n"+
      "                 봇 200명, 로컬 AI 켜기, 그래픽 600 / 20 / 40 / 1024\r\n"+
      "고사양   ·   논리 CPU 12개, RAM 30 GiB, 전용 VRAM 7.5 GiB 이상\r\n"+
      "                 봇 300명, 로컬 AI 켜기, 그래픽 800 / 40 / 60 / 2048\r\n"+
      "그래픽 순서   시야 거리 / 입자 밀도 / 환경 세부 묘사 / 그림자 해상도\r\n\r\n"+
      "세 조건을 모두 만족하는 가장 높은 단계에서 시작합니다. 중사양 조건에 못 미치면 저사양입니다. 공유 메모리는 전용 용량에 더하지 않습니다. 부하가 보통이면 한 단계 내리고 과부하나 모델 메모리 오류가 확인되면 낮은 단계부터 비교합니다. 짧은 순간의 사용률로 과부하를 판정하지 않습니다.\r\n\r\n"+
      "선택 적용은 체크한 항목만 바꿉니다. 맵 자동은 별도로 켜고 끌 수 있습니다.\r\n"+
      "로컬 AI는 8.1 설정 설명에 따라 물리 코어 수의 절반을 비교값으로 사용합니다. 홀수는 내림, 최소 1개입니다. 코어 수 미확인, AI 꺼짐 또는 별도 모델이면 제안하지 않습니다.\r\n"+
      "맵은 물리 코어와 사용 가능한 CPU 중 작은 값이 4 미만이면 1개, 4~7이면 2개, 8 이상이면 4개를 제안합니다. 봇 사용 중에는 4개에서 응답이 멈춘 사례를 고려해 1개로 제한합니다. 사양을 확인하지 못하면 유지합니다.\r\n\r\n"+
      "봇 수는 접속 총원 비교 목표입니다. 실측 기타 인원을 빼고 필드·결투·도시에 7 대 2 대 1로 나눕니다. 꺼 둔 종류는 제외합니다. 유저 위치 우선은 현재 유저가 있는 필드 수로 나눕니다. 서버가 꺼져 있으면 기타 인원은 미측정입니다. 유저 필드가 없거나 서버가 꺼져 있으면 필드 한 곳 기준으로 비교합니다. 여러 지역과 대기열의 변화로 총원이 달라질 수 있습니다. 서버가 켜져 있으면 다음 시작에 적용을 예약합니다.";
    using(var review=new Review("추천 기준","판다리아 통합 런처의 비교 기준입니다.",text,null,null))review.ShowDialog(this);
  }
  void SwitchLog(){
    if(Busy||loading)return;
    log.Visible=!log.Visible;proposal.Visible=!log.Visible;save.Visible=!log.Visible;
    history.Text=history.AccessibleName=log.Visible?"추천 설정":"부하 기록";
    refresh.Text=refresh.AccessibleName=log.Visible?"기록 새로고침":"다시 진단";
    if(log.Visible)ReloadLog();else Buttons();
  }
  void UpdateLogText(){
    logInfo.Text=(owner.Journal==null?"기록 대기":owner.Journal.Status)+"   ·   2초 주기   ·   최근 "+records.Length+"회 표시   ·   이 PC에만 보관";
  }
  async void ReloadLog(){
    if(loading||Busy)return;
    loading=true;history.Enabled=refresh.Enabled=false;
    try{
      string[] rows=await Task.Run(()=>PerformanceJournal.Tail(root,360).Reverse().ToArray());
      if(IsDisposed||Disposing)return;
      records=rows;grid.RowCount=records.Length;
      if(records.Length>0){grid.CurrentCell=grid.Rows[0].Cells[0];grid.FirstDisplayedScrollingRowIndex=0;}
      grid.Invalidate();UpdateLogText();Detail();
      Status("system.tsv   ·   파일당 약 4 MiB, 직전 파일까지 보관합니다.");
    }catch{
      if(!IsDisposed){records=new string[0];grid.RowCount=0;logDetail.Text="기록 확인 실패 · 폴더와 파일 형식을 확인하세요.";}
    }finally{loading=false;if(!IsDisposed)history.Enabled=refresh.Enabled=true;}
  }
  void Detail(){
    int i=grid.CurrentCell==null?-1:grid.CurrentCell.RowIndex;
    if(i<0||i>=records.Length){logDetail.Text="표시할 측정 기록이 없습니다.";return;}
    var v=records[i].Split('\t');
    logDetail.Text="월드 "+v[7]+"  ·  "+v[9]+"  ·  접속 유저 "+v[11]+"  ·  동적 관리 "+TuningState.Show(1,v[23])+"  ·  배치 "+v[18]+"  ·  맵 스레드 "+v[26]+"  ·  AI 스레드 "+v[28]+
      "\r\n봇 구동값 "+v[19]+"  ·  AI "+TuningState.Show(1,v[20])+"  ·  일반 대화 "+TuningState.Show(1,v[21])+"  ·  귓속말 "+TuningState.Show(1,v[22])+"  ·  런처 절약 "+v[13]+
      "\r\n게임 저장값    시야 거리 "+v[33]+"    입자 밀도 "+v[34]+"    환경 세부 묘사 "+v[35]+"    그림자 해상도 "+v[36]+
      "\r\nPC "+v[37]+"   ·   월드 "+v[38]+"   ·   저장값과 실행 중인 값이 다를 수 있습니다.";
  }
  async void ApplyProfile(){
    if(Busy||profile==null||loading||data==null)return;
    var w=new WorkReport();
    bool[] selected=use.Select(c=>c.Enabled&&c.Checked).ToArray();
    var state=data;var pick=profile;
    bool applied=false;
    try{
      BeginWork(w,true);mapAuto.Enabled=save.Enabled=proposal.Enabled=history.Enabled=refresh.Enabled=criteria.Enabled=false;
      Status("변경 전 파일과 상태를 다시 확인합니다.",-1);
      if(selected[0])state.ConfirmSample(owner.FieldSample);
      var plan=await Task.Run(()=>new TuningPlan(state,pick,selected));
      w.Check();
      using(var review=new Review("추천 설정 확인","이 값을 적용하시겠습니까?",plan.Preview,"선택 적용",null)){
        if(review.ShowDialog(this)!=DialogResult.OK){Status("취소했습니다. 설정은 바뀌지 않았습니다.");return;}
      }
      await Task.Run(()=>plan.Prepare(w));w.Check();
      if(selected[0])state.ConfirmSample(owner.FieldSample);
      NoCancel();
      string result=await Task.Run(()=>plan.Commit(w));
      applied=true;appliedProfile=pick;savedCountReport=plan.Persisted;
      bool unverified=plan.Server!=null&&plan.Server.Reload&&!plan.Server.Verified;
      string note=unverified?"저장 완료 · 리로드 확인 필요":plan.PopulationQueued?"봇 배치 예약 완료 · 다음 월드 시작 전 적용":plan.PopulationApplied||plan.Server!=null&&plan.Server.Waiting.Count>0?"다음 서버 재실행 시 적용됩니다":"선택한 설정의 저장을 확인했습니다.";
      Status(note,unverified?0:100);
      using(var done=new Review("추천 설정 결과",note,result,null,Path.Combine(root,@"KO_Patch\backup")))done.ShowDialog(this);
    }catch(Exception ex){Error(ex);}
    finally{
      EndWork();ShowMapAuto();proposal.Enabled=history.Enabled=refresh.Enabled=criteria.Enabled=true;
      if(applied)Diagnose(false);else save.Enabled=true;
    }
  }
}
