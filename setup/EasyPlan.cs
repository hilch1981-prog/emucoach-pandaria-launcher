using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;

// One-click setup has a stricter gate than manually running an already installed
// server offline. A failed lookup is never an empty list of required updates.
sealed class EasyPlan {
  internal readonly List<string> Items=new List<string>();
  internal string Problem;
  internal bool RestoreEdits,MandatoryKo;
  internal bool CanRun{get{return Problem==null&&Items.Count==0;}}
  internal string Names{get{return string.Join(", ",Items.Select(x=>x=="ai"?"카나나":x=="world"?"월드 실행 파일":E81Channel.For(x).Title));}}
  internal static EasyPlan Check(InstallState v,ReleaseStatus[] releases){
    var plan=new EasyPlan();
    if(v==null||v.Server==Present.Checking||v.Korean==Present.Checking||v.Model==Present.Checking||v.Game==Present.Checking){
      plan.Problem="설치 상태를 확인 중입니다.";return plan;
    }
    if(v.Server!=Present.Yes&&!v.RepairWorld){
      plan.Problem=v.Server==Present.No?"서버가 설치되어 있지 않습니다. 서버를 설치하세요":"서버 파일 또는 설정을 확인할 수 없습니다. 서버 점검을 확인하세요.";return plan;
    }
    if(v.RepairWorld)plan.Items.Add("world");
    plan.MandatoryKo=v.Korean==Present.No||v.RepairWorld;
    if(v.Korean==Present.Failed){plan.Problem="한글/디비오류 패치 적용 여부를 확인하지 못했습니다. "+v.Detail;return plan;}
    if(v.Model==Present.Failed){plan.Problem="AI 대화 설정이나 모델을 확인할 수 없습니다. 월드 설정을 확인하세요.";return plan;}
    if(v.Game==Present.Failed){plan.Problem="선택한 게임을 확인할 수 없습니다. 기존 게임 폴더를 확인하세요.";return plan;}
    foreach(var ch in E81Channel.All){
      bool addon=ch.IsAddon;
      if(addon&&v.Game!=Present.Yes)continue;
      var s=releases==null?null:releases.FirstOrDefault(x=>x.Channel==ch);
      if(s==null||!s.Confirmed||s.Info==null||s.Issue!=null||s.Deferred){
        plan.Problem=ch.Title+(s!=null&&s.Deferred?" 자동 적용이 보류되었습니다. 선택 적용에서 확인하세요.":" 최신 버전 확인 실패. 연결과 설치 상태를 확인한 뒤 다시 시도하세요.");return plan;
      }
      if(s.Installed==null||s.Newer||s.Missing||s.Modified||ch.Id=="ko"&&(v.Korean==Present.No||v.RepairWorld)){
        if(!s.Available){plan.Problem=ch.Title+" 설치 버전을 확인하세요. 이전 버전으로 덮어쓰지 않았습니다.";return plan;}
        plan.Items.Add(ch.Id);
        if(s.Modified)plan.RestoreEdits=true;
      }
    }
    if((v.EnabledAI||v.FreshAI)&&!v.Ai)plan.Items.Add("ai");
    return plan;
  }
  internal void ValidateSelection(HashSet<string> ignored,bool repair){
    if(Problem!=null)throw new IOException(Problem);
    if(Items.Any(id=>ignored.Contains(id)&&!(id=="ko"&&MandatoryKo)&&id!="ai"&&id!="world"))
      throw new IOException("미선택 항목에 설치나 업데이트가 필요합니다. 선택 후 다시 시도하세요.\n"+Names);
    if(RestoreEdits&&!repair)throw new IOException("변경된 애드온은 그대로 두었습니다. 복구를 선택하거나 애드온 파일을 확인하세요.");
  }
}

partial class Core {
  // Run only at the user's explicit install-and-start request. Opening setup
  // never starts a database. The maintenance instance is always stopped here.
  internal void GuardStart(InstallState local,ReleaseStatus[] statuses){
    Work.Check();
    var current=new ServerRuntime(Root);current.Poll();
    string expected=NeedsServer?NewConf("worldserver",setupWorld):setupWorld;
    if(current.Issue!=null||WorldOptions.Read(current.WorldConf)!=expected||
       InstallState.CheckServer(Root)!=Present.Yes||InstallState.CheckKorean(Root,Work)!=Present.Yes)
      throw new IOException("시작 직전의 서버 파일 또는 한글 설정이 다릅니다. 자동 시작을 중단했습니다.");
    if(local.EnabledAI!=(current.Get(Kanana.Flag)=="1")||local.EnabledAI&&!Kanana.Configured(current))
      throw new IOException("AI 대화 설정이 변경되었습니다. 다시 확인하세요.");
    if(local.Game==Present.Yes&&(InstallState.CheckGame(ClientExe)!=Present.Yes||
       statuses.Any(x=>x.Channel.IsAddon&&(!x.Confirmed||x.Modified||x.Missing||x.Issue!=null))))
      throw new IOException("게임 또는 애드온 파일이 바뀌었습니다. 다시 확인하세요.");
    Work.Check();
  }
  internal bool CheckReadyDatabase(){
    Snapshot.CheckInterrupted(Root);
    Rt=new ServerRuntime(Root);Rt.Poll();
    if(Rt.Sql.Blocked)throw new IOException(Rt.Issue);
    if(Rt.Issue!=null||!Rt.Auth.Off&&!Rt.Sql.Ready||!Rt.World.Off&&!Rt.Sql.Ready)
      throw new IOException("한글 패치용 DB를 확인할 수 없습니다. 서버 점검을 확인하세요.");
    On.UnionWith(new[]{"ko","names","botfix","zones","guild","ah"});
    bool closed=Rt.Sql.Off;
    try{
      if(closed)StartDb();else UseDb();
      Work.Check();VerifySql();
      foreach(var s in Steps.Where(x=>x.Files!=null&&Includes(x))){
        Work.Check();
        if(Pending(s))return false;
        if(skipped.Contains("ko"))throw new IOException("필수 한글 자료를 확인할 수 없습니다.");
      }
      VerifySql();return true;
    }finally{if(closed)EndDb();}
  }
}
