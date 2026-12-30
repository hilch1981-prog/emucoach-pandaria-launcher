using System;
using System.Linq;
using System.IO;
using System.Windows.Forms;
using System.Threading.Tasks;

// Automatic inspection is read-only. Cancellation or menu changes never commit a selection.
sealed partial class Hub {
  WorkReport previewWork;
  internal bool AfterSwap;
  int revision;
  void InvalidateCheck() {
    revision++;
    if(previewWork!=null){previewWork.Cancel=true;previewWork=null;}
  }
  void CheckWithSelection() {
    Shown+=(s,e)=>PlanCheck();
    FormClosed+=(s,e)=>InvalidateCheck();
  }
  bool Outdated(int key){return IsDisposed||Disposing||key!=revision||Busy;}
  async void PlanCheck(bool force=false) {
    if(!joined||Busy||IsDisposed||Disposing||!Visible)return;
    InvalidateCheck();
    if(page==5||page==3)return;
    int key=revision;
    if(page==4){
      ClientLanguagePending();
      if(!HasGame){Status("클라이언트를 연결하면 자동으로 점검합니다.");return;}
    }
    bool updates=easy||page==6;
    if(updates){
      versionCheck=true;states=null;presence=new InstallState();
      BindChoices();RenderPage();UpdateButtons();
      retryEasy.Enabled=false;
    }
    Status(updates?"설치 상태와 최신 버전을 확인합니다.":"게임 설정 자동 점검 중",-1);
    try{
      await Task.Delay(updates?70:350);
      if(Outdated(key))return;
      if(updates){
        var w=previewWork=new WorkReport();
        string file=game;
        var scan=home.EnsureReleases(force);
        var found=await Task.Run(()=>InstallState.InspectLocal(root,file,w,!force));
        if(Outdated(key))return;
        if(home.KoreanRepair&&found.Korean==Present.Yes){
          found.Korean=Present.No;
          found.Detail="서버 시작 전 DB 검사에서 누락된 패치가 확인됐습니다.";
        }
        presence=found;UpdateButtons();
        var info=await scan;
        if(Outdated(key))return;
        var data=await Task.Run(()=>ReleaseStatus.Recheck(info,root,file,w));
        if(Outdated(key))return;
        UseStatus(data);DisplayResult(data);
        if(AfterSwap){
          AfterSwap=false;
          if(easy&&EasyPlan.Check(presence,states).CanRun)BeginInvoke(new Action(StartEasy));
          else Status("런처 갱신 완료  ·  설치 상태를 확인하세요.");
        }
      }else{
        var c=Selection(false);c.CacheOnly=true;c.Journal=delegate{};
        previewWork=c.Work;
        // A full language check can read over a gigabyte. Give the user
        // the executable identity first without declaring the locale valid.
        var edition=await Task.Run(()=>GameBinary.Inspect(c.ClientExe));
        if(Outdated(key))return;
        if(page==4){
          ClientSource(edition);
          IProgress<string> languageProgress=new Progress<string>(label=>{
            if(!Outdated(key)&&page==4&&clientCheckPending&&previewWork==c.Work)
              koDetail.Text=label;
          });
          c.Work.Progress=(label,percent)=>{
            if(label.StartsWith("한국어 게임 자료 확인",StringComparison.Ordinal))languageProgress.Report(label);
          };
        }
        await Task.Run(()=>c.Inspect());
        if(Outdated(key))return;
        if(page==4)ClientLanguageResult(c);
        Status(c.KoreanCustom>0?"기존 한국어 파일 확인 필요  ·  복구 전 변경 내용을 확인하세요.":
          "자동 점검 완료   ·   "+(c.Skips.Count>0?"보류 "+c.Skips.Count+"개":
          c.Todo.Count>0?"변경할 항목 "+c.Todo.Count+"개":"추가 변경 없음"),100);
        Tips.SetToolTip(MessageLine,Summary(c,false));
      }
    }catch(OperationCanceledException){}
    catch(Exception x){
      if(Outdated(key))return;
      if(updates){
        if(presence.Server==Present.Checking)presence.Server=presence.Game=presence.Korean=Present.Failed;
        UseStatus(null);
      }
      AfterSwap=false;
      if(page==4)ClientLanguageFailed(x);
      Status("확인 실패  ·  다시 확인하세요.");
      Tips.SetToolTip(MessageLine,x.Message);
    }finally{
      if(key==revision){
        previewWork=null;
        // The game page can open before the easy-install controls are created.
        if(updates&&retryEasy!=null&&!retryEasy.IsDisposed)retryEasy.Enabled=true;
      }
    }
  }
  internal void NewReleases(ReleaseStatus[] info){
    if(IsDisposed||Disposing||Busy||!Visible||!joined||info==null||versionCheck)return;
    if(easy||page==6)PlanCheck();
  }
}
partial class Main {
  internal const int RefreshMinutes=10;
  bool opening,readingStatus;
  bool recoveryRequired;
  Hub currentHub;
  WorkReport auditWork;
  Task<ReleaseStatus[]> releaseTask;
  DateTime auditAfter=DateTime.MinValue;
  internal async Task<ReleaseStatus[]> EnsureReleases(bool force) {
    if(releasePolling&&releaseTask!=null)return await releaseTask;
    if(!force&&!releaseCheckFailed&&available!=null&&DateTime.UtcNow<nextReleaseCheck)return available;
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
      if(warn.Length>0)runtime.Log("업데이트 확인 대기   "+string.Join(" / ",warn));
      else runtime.Log("정식 배포 확인   "+string.Join(" / ",data.Select(s=>s.Channel.Id+" "+s.To)));
      if(!data.Any(x=>x.Pending||x.Deferred)&&!recoveryRequired)ReleaseIssue="";
      if(currentHub!=null)currentHub.NewReleases(data);
      return data;
    }catch(OperationCanceledException){return null;}
    catch(Exception ex){releaseCheckFailed=true;if(!IsDisposed)runtime.Log("업데이트 확인 보류   "+ex.Message);return null;}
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
      job.On.UnionWith(new[]{"world","ko","names","botfix","zones","guild","ah"});
      if(Kanana.DefaultOn(runtime))job.On.Add("ai");
      if(Discovery.ValidExe(client)){
        job.On.UnionWith(E81Channel.AddonIds);job.On.UnionWith(new[]{"remember","local"});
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
}
