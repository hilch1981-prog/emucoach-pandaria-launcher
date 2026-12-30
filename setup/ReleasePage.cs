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
  Label networkHint;
  ReleaseStatus[] states;
  internal E81Info RequestedUpdate;
  internal bool ResumeStart;
  internal bool ReturnSetup {get{return easy;}}
  void ReleasePage(Panel p){
    var top=Box(p,0,0,780,59,Design.Bar);
    top.Paint+=(s,e)=>Ui.Glyph(e.Graphics,"refresh",15,18,22,Interior.Gold);
    L(top,"자동 갱신 항상 켜짐",45,7,165,43,15,Interior.On,true);
    networkHint=L(top,"",216,6,546,46,14,Design.Sub);
    networkHint.TextAlign=ContentAlignment.MiddleRight;
    for(int i=0;i<E81Channel.All.Length;i++){
      var c=E81Channel.All[i];int y=64+62*i;
      var row=Box(p,0,y,780,59,Design.Bar);
      string icon=new[]{"home","crown","chat","world","bot"}[i];
      row.Paint+=(s,e)=>Ui.Glyph(e.Graphics,icon,14,17,24,Interior.Gold);
      var choice=C(row,c.Title,"설치 버전을 확인합니다.",true,40,1,497,57);
      choice.Name="release_"+c.Id;
      choice.CheckedChanged+=(s,e)=>Mark(c.Id,choice.Checked);
      releaseChoices[c.Id]=choice;
      var badge=Badge(row,548,3,215,52,14);
      badge.TextAlign=ContentAlignment.MiddleCenter;
      releaseBadges.Add(c.Id,badge);
    }
    repair=Put(p,new GoldCheck{Checked=true,Text="같은 버전의 애드온도 복구",ForeColor=Design.Clear,Font=Ui.F(14),Cursor=Cursors.Hand},2,379,240,44);
    Tips.SetToolTip(repair,"선택한 애드온의 변경된 파일을 백업한 후 원래 버전으로 복구합니다. 직접 수정한 파일을 유지하려면 체크를 해제하세요.");
    L(p,"서명과 SHA-256을 확인한 자료만 적용합니다.",252,382,376,38,14,Design.Sub);
    B(p,"백업 열기","folder",2,647,382,131,38,OpenBackup,14);
  }
  void RenderPage(){
    networkHint.Text=versionCheck?"최신 배포 정보와 설치 파일을 확인합니다.":
      states==null||states.Any(s=>!s.Confirmed)?"연결 후 자동으로 다시 확인합니다.":
      "시작할 때와 10분마다 확인합니다. 사용 중인 파일은 기다렸다가 갱신합니다.";
    if(!versionCheck)networkHint.Text+="\n"+BotPair.Guide(states);
    foreach(var c in E81Channel.All){
      var b=compact[c.Id];var a=releaseChoices[c.Id];var label=releaseBadges[c.Id];
      var item=states==null?null:states.FirstOrDefault(s=>s.Channel==c);
      string versions=InstallState.Text(b.State)+"    설치  "+b.From+"    →    받을 버전  "+b.To;
      if(BotPair.Has(c))versions+="    ·    내장  "+b.Included;
      if(!versionCheck&&item!=null&&item.FixCount>0)versions+="    ·    DB 수정 "+item.FixCount+"건";
      a.Detail=versions;a.AccessibleDescription=b.AccessibleDescription;a.Invalidate();
      label.Text=b.Badge;label.ForeColor=b.Ink;
      string help=b.AccessibleDescription+(BotPair.Has(c)?"\n"+BotPair.Detail(c,states):"");
      Tips.SetToolTip(label,help);Tips.SetToolTip(a,help);
    }
  }
  void UseStatus(ReleaseStatus[] data){
    states=data;versionCheck=false;
    BindChoices();RenderPage();UpdateButtons();
  }
  void DisplayResult(ReleaseStatus[] data){
    bool failed=data==null||data.Any(x=>!x.Confirmed||x.Issue!=null&&x.Issue!="클라이언트 연결 필요");
    string msg=failed?"일부 확인 실패  ·  다시 확인하세요.":
      data.Any(x=>x.Deferred)?"DB 복구 후 대기 중  ·  한글 패치 ‘선택 적용’으로 재시도하세요.":
      easy&&RequiredKo?"필수 한글 패치를 적용하세요.":
      data.Any(x=>x.Newer)?data.Count(x=>x.Newer)+"개 새 버전":data.Any(x=>x.Missing)?"파일 복구 필요":"추가 업데이트 없음";
    string label=failed?msg:"자동 점검 완료   ·   "+msg;
    Status(label,failed?0:100);Tips.SetToolTip(MessageLine,label);
  }
  void RefreshReleases(){PlanCheck(true);}
  Core ReleaseJob(string[] ids,WorkReport w){
    var job=new Core(w){Root=root,WorldPath=world,ClientExe=game,KoSource=source,ModelPath=model,
      CacheOnly=true,ReleaseOnly=true,RepairAddons=repair.Checked};
    if(ids.Contains("world"))job.On.Add("world");
    if(ids.Contains("ko"))job.On.UnionWith(new[]{"world","ko","names","botfix","zones","guild","ah"});
    if(ids.Contains("ai")||ids.Contains("ko")&&Kanana.DefaultOn(rt)&&!presence.Ai){
      job.On.Add("ai");job.PreserveEnabledAI=rt.Get(Kanana.Flag)=="1";
      job.FirstDefaultAI=!job.PreserveEnabledAI;
    }
    foreach(var id in E81Channel.AddonIds)if(ids.Contains(id))job.On.Add(id);
    if(job.ClientSelected&&easy)ConnectClient(job);
    job.Journal=line=>{lock(Messages)Messages.Add(line);};
    return job;
  }
  void ConnectClient(Core job){
    job.ClientDefaults(true);
  }
  async Task<EasyPlan> BeforeInstall(WorkReport w){
    string file=game;
    rt.Reload(false);rt.Poll();
    if(rt.Conflict)throw new IOException(rt.Issue);
    var fetch=home.EnsureReleases(true);
    var local=await Task.Run(()=>InstallState.Review(root,file,w));
    var info=await fetch;w.Check();
    if(info==null)throw new IOException("최신 파일 확인이 끝나지 않았습니다. 다시 확인하세요.");
    var verified=await Task.Run(()=>ReleaseStatus.Recheck(info,root,file,w));w.Check();
    if(file!=game)throw new IOException("게임 위치가 변경되었습니다. 다시 확인하세요.");
    presence=local;UseStatus(verified);
    var plan=EasyPlan.Check(local,verified);
    plan.ValidateSelection(ignored,repair.Checked);
    if(plan.RestoreEdits&&!Confirm("직접 수정한 애드온 파일이 있습니다. 백업 후 배포본으로 복구하고 계속할까요?\n"+plan.Names))throw new OperationCanceledException();
    // An offline receipt records a completed installation. Before starting,
    // also test the actual DB, even if files and release numbers already match.
    if(!plan.Items.Contains("ko")&&!plan.Items.Contains("world")){
      w.Send("서버의 한글 데이터와 DB 적용 내역을 확인합니다.",-1);
      bool matches=await Task.Run(()=>{
        var check=new Core(w){Root=root,CacheOnly=true,CheckOnly=true};
        var ko=verified.Single(x=>x.Channel.Id=="ko");
        check.Releases.Add("ko",E81Feed.Cached(root,ko.Info,w));
        return check.CheckReadyDatabase();
      });
      w.Check();
      if(!matches){
        presence.Korean=Present.No;
        plan=EasyPlan.Check(presence,verified);
        plan.ValidateSelection(ignored,repair.Checked);
      }
    }
    return plan;
  }
  async void ApplyReleases(){await InstallSelected(false);}
  async Task<bool> InstallSelected(bool start){
    if(Busy||states==null||versionCheck)return false;
    var ids=SelectionIds();
    if(!start&&(ids.Length==0||RequiredKo&&!ids.Contains("ko")))return false;
    var w=new WorkReport();
    Core job=null;
    bool success=false,close=false,restart=false;
    try{
      Messages.Clear();SetBusy(w);
      Status(start?"설치 파일과 업데이트를 다시 확인합니다.":"선택한 파일과 적용할 버전을 확인합니다.",-1);
      await Task.Yield();
      if(start){
        var plan=await BeforeInstall(w);
        ids=plan.Items.ToArray();
        w.Send(plan.CanRun?"서버를 시작할 준비를 합니다.":plan.Names+" 적용 준비",-1);
      }else{rt.Reload(false);rt.Poll();}
      var retry=states.FirstOrDefault(s=>s.Channel.Id=="ko"&&s.Deferred&&ids.Contains("ko"));
      if(retry!=null&&!Confirm("지난번 DB 수정은 복구 후 자동 적용을 보류했습니다.\n"+
        "런처 "+LauncherUpdate.Current+"에서 한글/디비오류 패치 "+retry.To+" 버전을 다시 적용할까요?\n"+
        "DB를 변경하기 전에 다시 백업합니다. 받은 7z는 그대로 두세요."))throw new OperationCanceledException();
      var self=states.FirstOrDefault(s=>s.Channel.Id=="launcher"&&ids.Contains("launcher")&&s.Newer);
      if(self!=null&&!Confirm("선택한 항목을 먼저 적용한 뒤 런처 "+self.To+" 버전으로 다시 엽니다."+
        (start?" 새 창에서 설치 상태를 다시 확인한 후 서버를 켭니다.":"")+"\n계속할까요?"))throw new OperationCanceledException();
      if((ids.Contains("ai")||ids.Contains("ko"))&&presence.EnabledAI!=(rt.Get(Kanana.Flag)=="1"))
        throw new IOException("AI 대화 설정이 변경되었습니다. 다시 확인하세요.");
      job=ReleaseJob(ids,w);
      if(start){
        job.On.Add("world");
        if(presence.Game==Present.Yes&&HasGame&&!Language.Running(Path.GetDirectoryName(game)))ConnectClient(job);
      }
      var inspected=states;
      await Task.Run(()=>{
        foreach(var s in inspected.Where(x=>ids.Contains(x.Channel.Id))){
          if(!start&&s.Bundled&&s.Available){
            job.EmbeddedChoice.Add(s.Channel.Id);
          }else if(s.Info!=null){
            var bundle=E81Feed.Cached(root,s.Info,w);
            if(s!=self)job.Releases.Add(s.Channel.Id,bundle);
          }else if(!start&&easy&&s.Issue=="연결 대기"&&s.Installed==null)job.ReleaseOnly=false;
          else throw new IOException(s.Channel.Title+" 배포 파일을 확인할 수 없습니다.");
        }
        if(job.On.Contains("world")&&!File.Exists(rt.World.PathName)&&!File.Exists(job.WorldPath)){
          job.WorldPath=Discovery.WorldSource(root);
          if(!File.Exists(job.WorldPath))job.WorldPath=ArchiveSource.Resolve(Package.World,null,root,w);
        }
        if(job.On.Count!=0)job.Inspect();
      });
      w.Check();
      if(job.On.Count!=0){
        restart=!easy&&job.NeedsServer&&job.Rt.Ready;
        if(job.NeedsServer&&job.Rt.Busy&&!Confirm("서버를 정상 종료하고 적용합니다."+(restart||start?" 완료 후 서버를 다시 켭니다.":" 완료 후 ‘서버 켜기’를 누르세요.")+"\n계속할까요?"))throw new OperationCanceledException();
        if(job.skipped.Contains("ko")||E81Channel.AddonIds.Any(job.skipped.Contains))
          throw new IOException(string.Join("\n",job.Skips));
        await Task.Run(()=>job.Prepare());
        w.Check();NoCancel();
        if(job.NeedsClient&&Language.Running(job.Client))throw new IOException("게임을 종료한 뒤 다시 적용하세요.");
        await home.Quiet(job);
        if(job.NeedsChanges||ids.Contains("ko"))await Task.Run(()=>job.Commit());
        if(job.NeedsChanges){home.ResetView();world=Discovery.WorldSource(root);}
        if(job.On.Contains("remember"))game=home.SelectedGame;
        if(job.On.Contains("ai")){model=null;if(aiEnabled!=null)LoadValues();}
      }
      w.Send("실제 설치 파일과 버전을 대조하고 있습니다.",-1);
      var after=await Task.Run(()=>ReleaseStatus.Recheck(inspected,root,game,w));
      if(job.NeedsChanges||!start)presence=await Task.Run(()=>InstallState.Review(root,game,w));
      UseStatus(after);
      if(string.Equals(game,home.SelectedGame,StringComparison.OrdinalIgnoreCase))home.Receive(after);
      foreach(var s in after.Where(s=>s.Channel.Id!="launcher"&&ids.Contains(s.Channel.Id))){
        if(s.Target!=null&&((s.Issue!=null&&!s.Bundled)||s.Installed!=s.Target||s.Missing||s.Modified&&job.RepairAddons))
          throw new IOException(s.Channel.Title+" 설치 후 파일 또는 버전을 확인하지 못했습니다.");
        if(s.Channel.Id=="ko"&&presence.Korean!=Present.Yes)
          throw new IOException("한글/디비오류 패치의 적용 결과를 확인할 수 없습니다.");
      }
      if(job.On.Contains("ko")&&presence.Korean==Present.Yes)home.KoreanRepair=false;
      if(job.On.Contains("ai")&&(!presence.EnabledAI||!presence.Ai||presence.Model!=Present.Yes))
        throw new IOException("AI 대화 모델 또는 설정을 확인할 수 없습니다. 월드 설정을 확인하세요.");
      if(job.Skips.Count>0)Info("일부 항목은 보호를 위해 유지했습니다.\n\n"+string.Join("\n",job.Skips));
      if(self!=null){
        RequestedUpdate=self.Info;ResumeStart=start;close=true;
      }else if(start){
        var final=EasyPlan.Check(presence,after);
        if(!final.CanRun)throw new IOException(final.Problem??"필수 항목이 아직 적용되지 않았습니다. "+final.Names);
        await Task.Run(()=>job.GuardStart(presence,after));
        w.Check();NoCancel();
        await home.Power(w);
        home.InstallComplete();close=true;
      }else if(restart)await home.Power(w);
      home.ReleaseIssue="";
      success=true;
      Status(after.Any(s=>!s.Confirmed)?"적용 완료  ·  최신 버전 재확인 필요":
        easy&&!rt.Ready&&!Waiting(SelectionIds())?"적용 완료   ·   서버를 켤 수 있습니다.":"선택 항목 적용 및 검증 완료",100);
    }catch(Exception ex){
      if(job!=null&&job.InCommit)home.ResetView();
      if(start&&!(ex is OperationCanceledException))versionCheck=true;
      Error(ex);
    }finally{
      if(Busy)Unlock();
      if(success&&close)Close();
      else if(!success&&!versionCheck&&job!=null&&job.InCommit)PlanCheck();
    }
    return success;
  }
}
