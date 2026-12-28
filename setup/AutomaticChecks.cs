using System;
using System.Linq;
using System.IO;
using System.Windows.Forms;
using System.Threading.Tasks;

// Automatic inspection is read-only. Cancellation or menu changes never commit a selection.
sealed partial class Hub {
  WorkReport previewWork;
  int revision;
  void InvalidateCheck() {
    revision++;
    if(previewWork!=null){previewWork.Cancel=true;previewWork=null;}
  }
  void CheckWithSelection() {
    foreach(var option in new[]{quickKo,quickAi,quickExtras,quickClient,aiEnabled,gm,chat,language,local}.Concat(parts.Values))
      option.CheckedChanged+=(s,e)=>PlanCheck();
    Shown+=(s,e)=>PlanCheck();
    FormClosed+=(s,e)=>InvalidateCheck();
  }
  async void PlanCheck() {
    if(!joined||Busy||IsDisposed||Disposing||!Visible)return;
    InvalidateCheck();
    if(page==5||page==6||page==3)return;
    int key=revision;
    if(page==4&&!Discovery.ValidExe(game)){Status("클라이언트를 연결하면 자동으로 점검합니다.");return;}
    if(easy){easyCurrent=false;UpdateEasy();}
    Status(easy?"서버와 게임을 확인하고 있습니다.":"선택한 항목 자동 점검 중",-1);
    try{
      await Task.Delay(550);
      if(IsDisposed||key!=revision||Busy)return;
      var data=await home.EnsureReleases(false);
      if(IsDisposed||key!=revision||Busy)return;
      var c=Selection(false);
      c.CacheOnly=true;c.Journal=delegate{};
      previewWork=c.Work;
      await Task.Run(()=>c.Inspect());
      if(IsDisposed||key!=revision||Busy)return;
      string msg=c.Skips.Count>0?"건너뛴 항목 "+c.Skips.Count+"개":
        c.Todo.Count>0?"확인할 항목 "+c.Todo.Count+"개":"추가 변경 없음";
      if(data!=null&&data.Any(s=>s.Pending))msg="업데이트 대기 · 설치 창을 닫으면 자동 적용";
      else if(data==null||data.Any(s=>s.Info==null||s.Origin!=null&&s.Origin.StartsWith("연결 대기")))msg+=" · 오프라인";
      EasyResult(c,data!=null&&data.Any(s=>s.Pending));
      Status("자동 점검 완료   ·   "+msg,100);
      Tips.SetToolTip(MessageLine,Summary(c,false));
    }catch(OperationCanceledException){}
    catch(Exception x){if(!IsDisposed&&key==revision&&!Busy){Status("자동 점검   ·   "+x.Message.Split('\n')[0]);Tips.SetToolTip(MessageLine,x.Message);}}
    finally{if(key==revision)previewWork=null;}
  }
  internal void NewReleases(ReleaseStatus[] info){
    if(IsDisposed||Disposing||Busy||!Visible||!joined||info==null)return;
    if(page==6&&states!=null){
      if(!ServerFiles.SamePath(game,home.SelectedGame)&&!(game==null&&home.SelectedGame==null))return;
      // Preserve user choices when a background scan completes with this page open.
      UseStatus(info,true);
      DisplayResult(info);
    }
  }
}
partial class Main {
  internal const int RefreshMinutes=10;
  bool opening,readingStatus;
  bool recoveryRequired,startDeferred;
  Hub currentHub;
  WorkReport auditWork;
  Task<ReleaseStatus[]> releaseTask;
  DateTime auditAfter=DateTime.MinValue;
  internal async Task<ReleaseStatus[]> EnsureReleases(bool force) {
    if(releasePolling&&releaseTask!=null)return await releaseTask;
    if(!force&&available!=null&&DateTime.UtcNow<nextReleaseCheck)return available;
    releasePolling=true;pollWork.Cancel=false;
    nextReleaseCheck=DateTime.UtcNow.AddMinutes(2);
    RenderUpdates();
    try{
      string file=client;
      releaseTask=Task.Run(()=>ReleaseStatus.Check(root,file,pollWork,true));
      var data=await releaseTask;
      if(IsDisposed||pollWork.Cancel)return null;
      if(!string.Equals(file,client,StringComparison.OrdinalIgnoreCase)){
        available=null;
        nextReleaseCheck=DateTime.MinValue;
        return null;
      }
      Receive(data);
      var warn=data.Where(s=>s.Issue!=null&&s.Issue!="클라이언트 연결 필요").Select(s=>s.Channel.Title+" "+s.Issue).ToArray();
      if(warn.Length>0)runtime.Log("GitHub 확인 대기   "+string.Join(" / ",warn));
      else runtime.Log("GitHub 정식 배포 확인   "+string.Join(" / ",data.Select(s=>s.Channel.Id+" "+s.To)));
      if(!data.Any(x=>x.Pending||x.Deferred)&&!recoveryRequired)ReleaseIssue="";
      if(currentHub!=null)currentHub.NewReleases(data);
      return data;
    }catch(OperationCanceledException){return null;}
    catch(Exception ex){if(!IsDisposed)runtime.Log("GitHub 확인 보류   "+ex.Message);return null;}
    finally{releasePolling=false;releaseTask=null;if(!IsDisposed)RenderUpdates();}
  }
  void CancelAudit(){if(auditWork!=null)auditWork.Cancel=true;}
  async void DefaultAudit(){
    if(readingStatus||!runtime.Ready||runtime.Issue!=null||!UpdateIdle()||opening)return;
    readingStatus=true;
    auditAfter=DateTime.UtcNow.AddHours(1);
    try {
      var job=new Core{Root=root,ClientExe=client,CheckOnly=true,CacheOnly=true};
      auditWork=job.Work;
      job.On.UnionWith(new[]{"world","ko","names","botfix","zones","guild","ah","ai"});
      if(Discovery.ValidExe(client)){
        job.On.UnionWith(new[]{"gm","chat","remember","local"});
        if(Language.Installed(Path.GetDirectoryName(client)))job.On.Add("locale");
      }
      await Task.Run(()=>job.Inspect());
      if(IsDisposed||job.Work.Cancel)return;
      string s=job.Todo.Count==0&&job.Skips.Count==0?"추가 변경 없음":"확인할 항목 "+job.Todo.Count+"개 · 보류 "+job.Skips.Count+"개";
      runtime.Log("간편 설치 자동 점검   "+s);
      if(!noteBad&&UpdateIdle())Say("자동 점검 완료   ·   "+s);
    }catch(OperationCanceledException){auditAfter=DateTime.UtcNow.AddSeconds(12);}
    catch(Exception x){if(!IsDisposed)runtime.Log("간편 설치 자동 점검 대기   "+x.Message);}
    finally{readingStatus=false;auditWork=null;}
  }
  async void UpdateTick(){
    if(IsDisposed||switching||releaseWriting||releasePolling||opening)return;
    try{
      if(DateTime.UtcNow>=nextReleaseCheck)await EnsureReleases(false);
      if(IsDisposed||!UpdateIdle()||opening||available==null)return;
      if(DateTime.UtcNow>=nextReleaseAttempt) {
        nextReleaseAttempt=DateTime.UtcNow.AddSeconds(6);
        await ApplyIdleUpdates(false);
      }
      if(!IsDisposed&&DateTime.UtcNow>=auditAfter&&UpdateIdle()&&!available.Any(s=>s.Pending&&!held.Contains(s.Channel.Id)))DefaultAudit();
    }catch(Exception x){if(!IsDisposed)runtime.Log("자동 점검 재시도 대기   "+x.Message);}
  }
  // Let installed packages catch up before a user-requested start, without trapping an offline user.
  async void OpenAfterCheck(bool game){
    if(opening||phase!=0||prompting||switching||hubOpen||releaseWriting)return;
    opening=true;startDeferred=false;CancelAudit();
    try{
      Buttons();
      Say("실행 전 GitHub 업데이트를 확인합니다.");
      var scan=EnsureReleases(false);
      if(await Task.WhenAny(scan,Task.Delay(10000))==scan && !IsDisposed && UpdateIdle()){
        await scan;
        await ApplyIdleUpdates(true);
      }
    }catch(Exception x){if(!IsDisposed)runtime.Log("시작 전 확인 대기   "+x.Message);}
    finally{opening=false;if(!IsDisposed)Buttons();}
    if(IsDisposed||switching||phase!=0||hubOpen||releaseWriting||prompting)return;
    if(recoveryRequired){Say("자동 갱신 중단   ·   운영 파일 백업과 적용 기록을 먼저 확인하세요.",true);return;}
    if(startDeferred){Say("DB 복구 완료   ·   기록을 확인한 후 다시 시작하세요.",true);return;}
    if(game)StartGame();else StartServer();
  }
}
