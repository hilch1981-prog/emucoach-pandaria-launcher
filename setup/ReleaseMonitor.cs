using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Text;

sealed class ReleaseStatus {
  internal E81Channel Channel;
  internal E81Info Info;
  internal Version Installed;
  internal string Origin,Issue;
  internal bool Legacy,Missing,Modified,Deferred,Confirmed;
  internal DateTimeOffset? Published;
  internal int FixCount;
  internal bool Bundled {get{return !Confirmed&&(Issue==null||Issue=="연결 대기")&&
    BotPair.Prefer(Channel,Info==null?null:Info.Version,Core.BundledVersion(Channel));}}
  internal Version Target {get{return Bundled?Core.BundledVersion(Channel):Info==null?null:Info.Version;}}
  internal bool Pending {get{return !Bundled&&!Deferred&&Available&&(Newer||Missing);}}
  internal bool Newer {get{return Target!=null&&Installed!=null&&Target>Installed;}}
  internal bool Available {get{return Target!=null&&(Issue==null||Bundled)&&(Installed==null||Target>=Installed);}}
  internal string From {get{return Installed==null?"미설치":Installed.ToString();}}
  internal string To {get{return Target==null?"확인 중":Target.ToString();}}
  internal static string UpdateHint(ReleaseStatus[] items){
    if(items==null||items.Length==0||items.Any(s=>!s.Confirmed))return "연결 후 자동으로 다시 확인합니다.";
    bool launcher=items.Any(s=>s.Channel.Id=="launcher"&&s.Pending);
    bool addon=items.Any(s=>s.Channel.IsAddon&&s.Pending);
    if(launcher&&addon)return "런처 갱신 전에는 통합 채팅을, 애드온 갱신 전에는 게임을 종료하세요.";
    if(launcher)return "런처 갱신 전 통합 채팅을 종료하세요. 말풍선 우클릭 → 통합 채팅 종료";
    if(addon)return "애드온 갱신 전 게임을 종료하세요. 시작할 때와 10분마다 확인합니다.";
    return "시작할 때와 10분마다 확인합니다. 사용 중인 파일은 기다렸다가 갱신합니다.";
  }
  internal string Summary {
    get{
      if(Bundled)return Available?"내장본 선택 가능":"현재 버전 유지";
      if(Issue!=null)return Issue;
      if(Info==null)return "연결 대기";
      if(Deferred)return "자동 적용 보류";
      if(Missing)return "파일 복구 대기";
      if(Modified)return "파일 변경됨 · 복구 가능";
      if(Origin!=null&&Origin.StartsWith("연결 대기"))return "오프라인 보관본";
      if(Legacy&&!Newer)return "기존 설치 · 점검";
      if(Installed==null)return "설치 가능";
      if(Installed>Info.Version)return "현재 버전 유지";
      return Newer?"새 버전":"최신";
    }
  }
  internal void Local(string root,string game) {
    Installed=null;Missing=Modified=false;Deferred=false;Legacy=false;
    try{
      if(Channel.Id=="launcher"){
        Installed=LauncherUpdate.Current;
        if(Info!=null&&Newer&&LauncherUpdate.Blocked(root,Info))Issue="자동 교체 보류 · 다시 시도 가능";
      }else if(Channel.Id=="ko"){
        var done=Core.Receipt(root);
        Legacy=false;
        if(done!=null)Installed=done.Version;
        else if(Core.LegacyKo(root)){Installed=Channel.Floor;Legacy=true;}
        string held=E81Feed.Local(root,"ko.deferred");
        Deferred=Newer&&File.Exists(held)&&new FileInfo(held).Length==64&&File.ReadAllText(held)==Info.Hash;
      }else{
        if(!Discovery.ValidExe(game)){Issue="클라이언트 연결 필요";return;}
        string toc=Channel.Toc(game);
        SafeFiles.NoLinks(Path.GetDirectoryName(game),toc);
        if(File.Exists(toc)){
          if(new FileInfo(toc).Length>65536)throw new IOException();
          string t=File.ReadAllText(toc,Encoding.UTF8);
          if(!Core.OwnAddon(Channel,t,toc)||(Installed=E81Channel.ReadToc(t))==null)Issue="다른 애드온 · 폴더 확인";
        }
      }
    }catch{Issue="설치 기록 확인 필요";}
  }
  // Only fill holes in a recognized installation. Personal edits require manual confirmation.
  internal void InspectFiles(string game,E81Bundle b) {
    Missing=Modified=false;
    if(Installed==null||!Available||Installed!=Target||!Channel.IsAddon)return;
    if(!Bundled&&(b==null||b.Info.Channel!=Channel||b.Info.Hash!=Info.Hash))return;
    try{
      string client=Path.GetDirectoryName(game);
      string addons=Path.Combine(client,@"Interface\AddOns");
      if(!File.Exists(Channel.Toc(game)))return;
      var files=Bundled?Core.BundledFiles(Channel):b.Files;
      foreach(string key in files.Keys) {
        string file=SafeFiles.Under(addons,key);
        SafeFiles.NoLinks(client,file);
        if(Directory.Exists(file))throw new IOException();
        if(!File.Exists(file))Missing=true;
        else if(new FileInfo(file).Length!=files[key].Length||ServerFiles.Hash(file)!=E81Bundle.Digest(files[key]))Modified=true;
      }
    }catch{Issue="애드온 경로 확인";Missing=false;}
  }
  // Re-evaluate a newly chosen or just updated game against the very same
  // verified manifests. Do not turn a cached or failed fetch into a fresh check.
  internal static ReleaseStatus[] Recheck(ReleaseStatus[] source,string root,string game,WorkReport w){
    if(source==null)return Check(root,game,w,false);
    var result=new List<ReleaseStatus>();
    foreach(var original in source){
      w.Check();
      var s=(ReleaseStatus)original.MemberwiseClone();
      if(s.Info!=null)s.Issue=null;
      s.Local(root,game);
      if(s.Target!=null&&s.Installed!=null&&s.Channel.IsAddon){
        try{s.InspectFiles(game,s.Bundled?null:E81Feed.Cached(root,s.Info,w));}
        catch(OperationCanceledException){throw;}
        catch(Exception){s.Issue="보관 파일 확인 필요";s.Confirmed=false;}
      }
      result.Add(s);
    }
    return result.ToArray();
  }
  internal static ReleaseStatus[] Check(string root,string game,WorkReport w,bool fetch) {
    // Each channel has its own signed manifest, cache and writer lock. Keep UI
    // order stable even if a slow channel finishes last.
    w.Check();
    var results=new ReleaseStatus[E81Channel.All.Length];
    Action<int> check=index=>{
      w.Check();
      var c=E81Channel.All[index];
      var s=new ReleaseStatus{Channel=c};
      E81Bundle b=null;
      try{
        if(fetch){
          b=E81Feed.Get(root,c,w);
          if(b==null)s.Issue="연결 대기";
          else{s.Info=b.Info;s.Origin=b.Origin;s.FixCount=b.FixCount;}
        }else s.Info=E81Feed.Known(root,c);
      }catch(OperationCanceledException){throw;}
      catch(LauncherRequiredException ex){s.Issue="런처 "+ex.Required+" 이상 필요";s.Origin=ex.Message;}
      catch(InvalidDataException ex){s.Issue="검증 실패";s.Origin=ex.Message;}
      catch(Exception ex){s.Issue="확인 필요";s.Origin=ex.Message;}
      s.Confirmed=fetch&&b!=null&&s.Info!=null&&s.Origin!=null&&!s.Origin.StartsWith("연결 대기");
      s.Local(root,game);s.InspectFiles(game,b);
      if(s.Confirmed&&s.Newer)s.Published=ReleaseDates.Published(s.Info,w);
      results[index]=s;
    };
    if(fetch){
      try{Parallel.For(0,results.Length,new ParallelOptions{MaxDegreeOfParallelism=3},check);}
      catch(AggregateException errors){
        if(errors.Flatten().InnerExceptions.All(ex=>ex is OperationCanceledException))throw new OperationCanceledException();
        throw;
      }
    }else for(int i=0;i<results.Length;i++)check(i);
    w.Check();
    return results;
  }
}
partial class Core {
  internal static bool LegacyKo(string root) {
    try{
      var settings=ServerFiles.Settings(Path.Combine(root,@"Repack\worldserver.conf"));
      return ServerFiles.Value(settings,"DBC.Locale","")=="1" && ServerFiles.Value(settings,"RealmZone","")=="6" &&
        Dbc.All(n=>ServerFiles.Hash(ServerDbc.Target(root,n[0]))==E81Bundle.Digest(BuiltIn(n[1])));
    }catch{return false;}
  }
}
partial class Main {
  internal static bool InitialUpdates;
  static EventWaitHandle updateRequest;
  internal string ReleaseIssue="";
  bool releasePolling,releaseWriting,switching,releaseCheckFailed;
  ReleaseNotice updateNotice=new ReleaseNotice("업데이트 확인 중…");
  int releaseDelay;
  readonly WorkReport pollWork=new WorkReport();
  readonly HashSet<string> held=new HashSet<string>();
  DateTime nextReleaseCheck=DateTime.MinValue,nextReleaseAttempt=DateTime.MinValue;
  ReleaseStatus[] available;
  string checkedClient;
  void StartReleaseChecks(){
    nextReleaseCheck=DateTime.UtcNow.AddSeconds(LauncherUpdate.Restarted?4:1);
    if(LauncherUpdate.Minimized)WindowState=FormWindowState.Minimized;
    LauncherUpdate.Opened();
  }
  internal void Receive(ReleaseStatus[] data){
    releaseCheckFailed=false;available=data;checkedClient=client;
    bool retry=data.Any(s=>s.Info==null||s.Origin!=null&&s.Origin.StartsWith("연결 대기"));
    nextReleaseCheck=DateTime.UtcNow.AddMinutes(retry?2:RefreshMinutes);
    if(!recoveryRequired)held.RemoveWhere(id=>id!="launcher");
    nextReleaseAttempt=DateTime.UtcNow.AddSeconds(1);
    RenderUpdates();
  }
  void RenderUpdates(){
    if(IsDisposed||bUpdates==null)return;
    updateNotice=ReleaseNotice.Describe(available,releasePolling,releaseCheckFailed,releaseWriting,ReleaseIssue);
    int count=available==null?0:available.Count(s=>s.Confirmed&&s.Newer);
    string label=updateNotice.Update?"자동 업데이트  "+count:"자동 업데이트";
    if(label!=bUpdates.Text)bUpdates.Text=label;
    bUpdates.Kind=5;
    bUpdates.Invalidate();
    tips.SetToolTip(bUpdates,updateNotice.Text+"   ·   10분마다 확인   ·   Ctrl+U");
    bUpdates.AccessibleDescription=updateNotice.Text;
    Invalidate(BoxAt(930,43,406,60));
  }
  bool UpdateIdle(){
    return !IsDisposed&&!Disposing&&IsHandleCreated&&!switching&&Enabled&&phase==0&&!prompting&&!hubOpen&&!releaseWriting&&
           (mapWin==null||mapWin.IsDisposed||!mapWin.Visible)&&(diagnostics==null||diagnostics.IsDisposed||!diagnostics.Visible)
           &&Application.OpenForms.Count==1;
  }
  internal async void SwitchToRelease(E81Info info,bool setup=false,bool resume=false){
    if(phase!=0||switching||releaseWriting||prompting||hubOpen||IsDisposed)return;
    if(ChatOverlay.Overlay.Running){
      Say("런처 업데이트 대기 · 채팅창의 ×를 누른 뒤 아이콘을 우클릭해 통합 채팅을 종료하세요.");
      return;
    }
    bool small=WindowState==FormWindowState.Minimized;
    try{
      switching=releaseWriting=true;RenderUpdates();Enabled=false;
      Say("런처를 백업하고 새 버전을 준비하고 있습니다.");
      await Task.Run(()=>LauncherUpdate.BeginSwap(root,info,small,setup,resume));
      releaseWriting=false;
      if(!IsDisposed)Close();
    }catch(Exception x){
      switching=releaseWriting=false;if(IsDisposed)return;Enabled=true;
      held.Add("launcher");runtime.Log("런처 갱신 보류   "+x.Message);Say("런처 교체 보류   "+x.Message,true);RenderUpdates();
    }
  }
  async Task ApplyIdleUpdates(bool beforePlay){
    if(!UpdateIdle()||available==null||recoveryRequired)return;
    if(!string.Equals(client,checkedClient,StringComparison.OrdinalIgnoreCase)){
      nextReleaseCheck=DateTime.MinValue;
      return;
    }
    try{
      var todo=available.Where(s=>s.Pending&&!held.Contains(s.Channel.Id)).ToList();
      if(todo.Count==0)return;
      var self=todo.FirstOrDefault(s=>s.Channel.Id=="launcher");
      if(self!=null&&!beforePlay){
        if(++releaseDelay<2){Say("새 런처 "+self.Info.Version+"   ·   잠시 후 런처 창만 다시 엽니다.");return;}
        CancelAudit();SwitchToRelease(self.Info);return;
      }
      todo.RemoveAll(s=>s.Channel.Id=="launcher");
      if(todo.Count==0)return;
      bool closed=!Discovery.ValidExe(client)||!Language.Running(Path.GetDirectoryName(client));
      if(!closed)return;
      runtime.Poll();
      var ids=todo.Where(s=>s.Channel.Id=="ko"?
          !runtime.Busy&&!runtime.Conflict&&runtime.Issue==null&&(Core.Receipt(root)!=null||Core.LegacyKo(root)) :
          Discovery.ValidExe(client)&&File.Exists(s.Channel.Toc(client))).Select(s=>s.Channel.Id).ToArray();
      if(ids.Length==0)return;
      CancelAudit();releaseWriting=true;Enabled=false;RenderUpdates();
      var file=client;
      var job=new Core{Root=root,ClientExe=file,CacheOnly=true,ReleaseOnly=true};
      job.On.UnionWith(ids);
      Say("최신 버전 적용 중   ·   기존 파일을 백업합니다.");
      try{
        await Task.Run(()=>{
          job.Inspect();
          if(job.NeedsServer&&job.Rt.Busy)throw new IOException("서버가 켜져 있습니다. 종료 후 다시 확인하세요.");
          if(job.NeedsWorld)throw new IOException("간편 설치에서 서버 원본을 먼저 확인하세요.");
          if(job.Skips.Count>0)throw new IOException(string.Join(" / ",job.Skips));
          job.Prepare();
          if(Discovery.ValidExe(file)&&Language.Running(Path.GetDirectoryName(file)))throw new IOException("게임이 실행 중입니다.");
          job.Commit();
        });
        if(IsDisposed)return;
        foreach(var s in available.Where(x=>ids.Contains(x.Channel.Id))) {
          s.Local(root,client);
          E81Bundle b;
          if(job.Releases.TryGetValue(s.Channel.Id,out b))s.InspectFiles(client,b);
          if(!s.Available||s.Installed!=s.Info.Version||s.Pending)throw new IOException(s.Channel.Title+" 적용 후 버전 확인 필요");
        }
        ReleaseIssue="";
        ResetView();auditAfter=DateTime.MinValue;
        Say("업데이트 완료   ·   "+string.Join(", ",ids.Select(i=>E81Channel.For(i).Title)));
        runtime.Log("자동 갱신 완료   "+string.Join(", ",ids));
      }catch(Exception ex){
        foreach(var id in ids)held.Add(id);
        if(job.NeedsServer&&job.Backup!=null&&job.Backup.Used){
          if(job.Backup.RolledBack){
            foreach(var s in available.Where(x=>x.Channel.Id=="ko"))s.Local(root,client);
          }
          else recoveryRequired=true;
        }
        ReleaseIssue=ex.Message;
        if(!IsDisposed){Say("업데이트 보류   ·   자동 업데이트에서 확인하세요.",true);runtime.Log("자동 갱신 보류   "+ex.Message);}
      }finally{
        releaseWriting=false;
        if(!IsDisposed){Enabled=true;RenderUpdates();}
      }
    }catch(Exception ex){if(!IsDisposed)runtime.Log("업데이트 대기   "+ex.Message);}
  }
}
