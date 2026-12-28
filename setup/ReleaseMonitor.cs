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
  internal bool Legacy;
  internal bool Newer {get{return Info!=null&&Installed!=null&&Info.Version>Installed;}}
  internal bool Available {get{return Info!=null&&Issue==null&&(Installed==null||Info.Version>=Installed);}}
  internal string From {get{return Installed==null?"미설치":Installed.ToString();}}
  internal string To {get{return Info==null?"확인 중":Info.Version.ToString();}}
  internal string Summary {
    get{
      if(Issue!=null)return Issue;
      if(Info==null)return "연결 대기";
      if(Origin!=null&&Origin.StartsWith("연결 대기"))return "오프라인 보관본";
      if(Legacy&&!Newer)return "기존 설치 · 점검";
      if(Installed==null)return "설치 가능";
      if(Installed>Info.Version)return "현재 버전 유지";
      return Newer?"새 버전":"최신";
    }
  }
  internal static bool Auto(string root){
    try{
      string p=E81Feed.Local(root,"automatic.txt");
      return !File.Exists(p)||(new FileInfo(p).Length<=8 && File.ReadAllText(p).Trim()=="on");
    }catch{return false;}
  }
  internal static void SetAuto(string root,bool on){SafeFiles.Atomic(E81Feed.Local(root,"automatic.txt"),Encoding.ASCII.GetBytes(on?"on":"off"));}
  internal void Local(string root,string game) {
    Installed=null;
    try{
      if(Channel.Id=="launcher"){
        Installed=LauncherUpdate.Current;
        if(Info!=null&&Newer&&LauncherUpdate.Blocked(root,Info))Issue="자동 교체 보류 · 다시 시도 가능";
      }else if(Channel.Id=="ko"){
        var done=Core.Receipt(root);
        Legacy=false;
        if(done!=null)Installed=done.Version;
        else if(Core.LegacyKo(root)){Installed=Channel.Floor;Legacy=true;}
      }else{
        if(!Discovery.ValidExe(game)){Issue="클라이언트 연결 필요";return;}
        string toc=Channel.Toc(game);
        SafeFiles.NoLinks(Path.GetDirectoryName(game),toc);
        if(File.Exists(toc)){
          if(new FileInfo(toc).Length>65536)throw new IOException();
          string t=File.ReadAllText(toc,Encoding.UTF8);
          if(!Core.OwnAddon(Channel,t)||(Installed=E81Channel.ReadToc(t))==null)Issue="다른 애드온 · 폴더 확인";
        }
      }
    }catch{Issue="설치 기록 확인 필요";}
  }
  internal static ReleaseStatus[] Check(string root,string game,WorkReport w,bool fetch) {
    var results=new List<ReleaseStatus>();
    foreach(var c in E81Channel.All){
      var s=new ReleaseStatus{Channel=c};
      try{
        if(fetch){
          var b=E81Feed.Get(root,c,w);
          if(b==null)s.Issue="연결 대기";
          else{s.Info=b.Info;s.Origin=b.Origin;}
        }else s.Info=E81Feed.Known(root,c);
      }catch(OperationCanceledException){throw;}
      catch(InvalidDataException ex){s.Issue="검증 실패";s.Origin=ex.Message;}
      catch(Exception ex){s.Issue="확인 필요";s.Origin=ex.Message;}
      s.Local(root,game);results.Add(s);
    }
    return results.ToArray();
  }
}
partial class Core {
  internal static bool LegacyKo(string root) {
    try{
      var settings=ServerFiles.Settings(Path.Combine(root,@"Repack\worldserver.conf"));
      return ServerFiles.Value(settings,"DBC.Locale","")=="1" && ServerFiles.Value(settings,"RealmZone","")=="6" &&
        Dbc.All(n=>ServerFiles.Hash(Path.Combine(root,@"Repack\dbc",n[0]))==E81Bundle.Digest(BuiltIn(n[1])));
    }catch{return false;}
  }
}
partial class Main {
  internal static bool InitialUpdates;
  static EventWaitHandle updateRequest;
  internal string ReleaseIssue="";
  bool releasePolling,releaseWriting,switching,autoMode;
  int releaseDelay;
  readonly WorkReport pollWork=new WorkReport();
  readonly HashSet<string> held=new HashSet<string>();
  DateTime nextReleaseCheck=DateTime.MinValue,nextReleaseAttempt=DateTime.MinValue;
  ReleaseStatus[] available;
  void StartReleaseChecks(){
    autoMode=ReleaseStatus.Auto(root);
    nextReleaseCheck=DateTime.UtcNow.AddSeconds(LauncherUpdate.Restarted?4:1);
    if(LauncherUpdate.Minimized)WindowState=FormWindowState.Minimized;
    LauncherUpdate.Opened();
  }
  internal void ChangeAutomatic(bool value){
    ReleaseStatus.SetAuto(root,value);
    autoMode=value;
    if(value){nextReleaseCheck=DateTime.MinValue;held.Clear();}
    else pollWork.Cancel=true;
    RenderUpdates();
  }
  internal void Receive(ReleaseStatus[] data){
    available=data;
    nextReleaseCheck=DateTime.UtcNow.AddHours(1);
    nextReleaseAttempt=DateTime.UtcNow.AddSeconds(3);
    RenderUpdates();
  }
  void RenderUpdates(){
    if(IsDisposed||bUpdates==null)return;
    int count=available==null?0:available.Count(s=>s.Newer);
    bool failed=available!=null && available.Any(s=>s.Issue!=null&&s.Issue!="클라이언트 연결 필요");
    string label=releaseWriting?"적용 중":releasePolling?"버전 확인 중":count>0?"업데이트  "+count:"업데이트";
    if(label!=bUpdates.Text)bUpdates.Text=label;
    bUpdates.Kind=count>0&&!releaseWriting?0:2;
    bUpdates.Invalidate();
    tips.SetToolTip(bUpdates,(autoMode?"자동 갱신 켜짐":"자동 갱신 꺼짐")+"  ·  "+(failed?"일부 배포 정보 확인 필요":"GitHub 정식 릴리즈")+"    Ctrl+U");
  }
  bool UpdateIdle(){
    return !IsDisposed&&!Disposing&&IsHandleCreated&&!switching&&Enabled&&phase==0&&!prompting&&!hubOpen&&!releaseWriting&&
           (mapWin==null||mapWin.IsDisposed||!mapWin.Visible)&&(diagnostics==null||diagnostics.IsDisposed||!diagnostics.Visible)
           &&Application.OpenForms.Count==1;
  }
  void UpdateTick(){
    if(!autoMode||releasePolling||!UpdateIdle())return;
    if(DateTime.UtcNow>=nextReleaseCheck){CheckReleases();return;}
    if(available!=null && DateTime.UtcNow>=nextReleaseAttempt) {
      nextReleaseAttempt=DateTime.UtcNow.AddSeconds(12);
      ApplyIdleUpdates();
    }
  }
  async void CheckReleases(){
    releasePolling=true;pollWork.Cancel=false;
    nextReleaseCheck=DateTime.UtcNow.AddHours(1);
    RenderUpdates();
    try{
      string file=client;
      var data=await Task.Run(()=>ReleaseStatus.Check(root,file,pollWork,true));
      if(IsDisposed||!autoMode||pollWork.Cancel)return;
      Receive(data);
      var warn=data.Where(s=>s.Issue!=null&&s.Issue!="클라이언트 연결 필요").Select(s=>s.Channel.Title+" "+s.Issue).ToArray();
      if(warn.Length>0)runtime.Log("GitHub   "+string.Join(" / ",warn));
      else runtime.Log("GitHub 정식 배포 확인   "+string.Join(" / ",data.Select(s=>s.Channel.Id+" "+s.To)));
    }catch(OperationCanceledException){}
    catch(Exception ex){if(!IsDisposed)runtime.Log("GitHub 확인 보류   "+ex.Message);}
    finally{releasePolling=false;if(!IsDisposed)RenderUpdates();}
  }
  internal void SwitchToRelease(E81Info info){
    if(phase!=0||switching||releaseWriting||prompting||hubOpen||IsDisposed)return;
    bool small=WindowState==FormWindowState.Minimized;
    try{
      switching=true;
      LauncherUpdate.Begin(root,info,small);
      Close();
    }catch(Exception x){
      switching=false;
      held.Add("launcher");runtime.Log("런처 갱신 보류   "+x.Message);Say("런처 교체 보류   "+x.Message,true);RenderUpdates();
    }
  }
  async void ApplyIdleUpdates(){
    if(!UpdateIdle()||!autoMode||available==null)return;
    try{
      var todo=available.Where(s=>s.Newer&&s.Available&&!held.Contains(s.Channel.Id)).ToList();
      if(todo.Count==0)return;
      var self=todo.FirstOrDefault(s=>s.Channel.Id=="launcher");
      if(self!=null){
        if(++releaseDelay<2){Say("새 런처 "+self.Info.Version+"   ·   잠시 후 런처 창만 다시 엽니다.");return;}
        SwitchToRelease(self.Info);return;
      }
      bool closed=!Discovery.ValidExe(client)||!Language.Running(Path.GetDirectoryName(client));
      if(!closed)return;
      runtime.Poll();
      var ids=todo.Where(s=>s.Channel.Id=="ko"?
          !runtime.Busy&&!runtime.Conflict&&runtime.Issue==null&&(Core.Receipt(root)!=null||Core.LegacyKo(root)) :
          Discovery.ValidExe(client)).Select(s=>s.Channel.Id).ToArray();
      if(ids.Length==0)return;
      releaseWriting=true;Enabled=false;RenderUpdates();
      var file=client;
      var job=new Core{Root=root,ClientExe=file,CacheOnly=true,ReleaseOnly=true};
      job.On.UnionWith(ids);
      Say("GitHub 최신 버전 적용 중   ·   기존 파일을 백업합니다.");
      try{
        await Task.Run(()=>{
          job.Inspect();
          if(job.NeedsServer&&job.Rt.Busy)throw new IOException("서버가 켜져 있습니다. 종료 후 다시 확인하세요.");
          if(job.NeedsWorld)throw new IOException("통합 설치에서 서버 원본을 먼저 확인하세요.");
          if(job.Skips.Count>0)throw new IOException(string.Join(" / ",job.Skips));
          job.Prepare();
          if(Discovery.ValidExe(file)&&Language.Running(Path.GetDirectoryName(file)))throw new IOException("게임이 실행 중입니다.");
          job.Commit();
        });
        if(IsDisposed)return;
        foreach(var s in available)s.Local(root,client);
        ResetView();
        Say("업데이트 완료   ·   "+string.Join(", ",ids.Select(i=>E81Channel.For(i).Title)));
        runtime.Log("자동 갱신 완료   "+string.Join(", ",ids));
      }catch(Exception ex){
        foreach(var id in ids)held.Add(id);
        ReleaseIssue=ex.Message;
        if(!IsDisposed){Say("업데이트 보류   ·   GitHub 업데이트에서 확인하세요.",true);runtime.Log("자동 갱신 보류   "+ex.Message);}
      }finally{
        releaseWriting=false;
        if(!IsDisposed){Enabled=true;RenderUpdates();}
      }
    }catch(Exception ex){if(!IsDisposed)runtime.Log("업데이트 대기   "+ex.Message);}
  }
}
