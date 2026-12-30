using System;
using System.IO;
using System.Drawing;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Linq;

partial class Main {
  internal static bool InitialSetup;
  internal static string InitialWorld;
  bool hubOpen;
  internal ServerRuntime Server {get{return runtime;}}
  internal string SelectedGame {get{return client;}}
  internal bool LooksNew() {
    try{
      return runtime.WorldProblem!=null || (runtime.Get("DBC.Locale")!="1" && WorldOptions.IsStock("worldserver",WorldOptions.Read(runtime.WorldConf)));
    }catch{return false;}
  }
  void OpenHub(int index){OpenTarget(index,null);}
  internal void OpenBotCounts(){OpenTarget(3,"@bots");}
  void OpenTarget(int index,string focus,bool resume=false){
    if(currentHub!=null&&focus==null&&!resume&&currentHub.CanChangePage(index))return;
    if(!Navigate())return;
    runtime.Reload(false);RefreshStatus();
    if(!Discovery.ValidExe(client))client=FindClient();
    var hub=new Hub(this,index){AfterSwap=resume};
    if(focus=="@bots"||focus=="@placement")hub.BotWorkspace(focus=="@placement");
    else if(focus=="@alternate")hub.Shown+=(s,e)=>hub.FindAlternate();
    else if(focus!=null)hub.Shown+=(s,e)=>hub.FocusField(focus);
    ShowTab(hub,index==3?bCheck:index==5?bGuide:index==6?bUpdates:bHub,()=>{
      if(hub.RequestedUpdate!=null){SwitchToRelease(hub.RequestedUpdate,hub.ReturnSetup,hub.ResumeStart);return;}
      if(hub.SwitchRoot!=null&&!ServerFiles.SamePath(hub.SwitchRoot,root)){
        string args="--setup --root \""+hub.SwitchRoot+"\"";
        if(!string.IsNullOrEmpty(hub.SwitchWorld))args+=" --world \""+hub.SwitchWorld+"\"";
        if(Run(Application.ExecutablePath,hub.SwitchRoot,args)){Close();return;}
      }
      runtime.Reload(false);client=null;LoadIni();nextClientRead=DateTime.MinValue;RefreshStatus();
    });
  }
  internal void InstallComplete(){Say(Discovery.ValidExe(client)?"설치와 접속 준비 확인 완료  ·  게임 시작을 누르세요.":"간편 설치에서 클라이언트를 연결하세요.");}
  internal void ResetView(){
    runtime.Reload(true);client=null;LoadIni();nextClientRead=DateTime.MinValue;
    notice=null;noteBad=false;
    RefreshStatus();
  }
  async Task WaitPhase(WorkReport w,bool on) {
    int previous=-1;
    while(phase!=0) {
      if(previous!=phase || phase==3 || phase==9 || phase==10){
        previous=phase;
        string label=starting?
          phase==1?"데이터베이스 시작":phase==2?"로그인 서버 시작":WorldStage():
          phase==9?SaveStatus:phase==10?"월드 종료 대기  ·  콘솔 창을 닫지 마세요.":phase==11?"로그인 서버 종료":"DB 저장 및 종료";
        w.Send(label+"    "+Clock(DateTime.UtcNow-since),-1);
      }
      await Task.Delay(500);
    }
    runtime.Poll();
    if(noteBad||runtime.Conflict || (on?!runtime.Ready:runtime.Busy))
      throw new IOException(notice??runtime.Issue??"서버 상태가 예상과 다릅니다. 서버 로그를 확인하세요.");
  }
  internal async Task Quiet(Core job){
    if(!job.NeedsServer)return;
    runtime.Reload(true);runtime.Poll();
    if(phase!=0||runtime.Conflict)throw new IOException("현재 서버 상태를 다시 확인하세요.");
    for(int i=0;i<3;i++){
      var live=runtime.All[i];var old=job.Rt.All[i];
      if(live.Pid!=old.Pid||live.Since!=old.Since||live.Port!=old.Port)
        throw new IOException("점검 후 서버가 변경되었습니다. 다시 확인하세요.");
    }
    if(!runtime.Busy)return;
    if(IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpConnections()
      .Any(x=>x.State==TcpState.Established&&(x.LocalEndPoint.Port==runtime.World.Port||x.LocalEndPoint.Port==runtime.Auth.Port)))
      throw new IOException("로그인 또는 월드 접속이 남아 있습니다. 접속이 끝나면 다시 적용하세요.");
    noteBad=false;notice=null;
    StopServer(true);
    await WaitPhase(job.Work,false);
  }
  internal async Task Power(WorkReport w){
    if(phase!=0)throw new IOException("다른 서비스 작업이 진행 중입니다.");
    noteBad=false;notice=null;
    runtime.Reload(true);RefreshStatus();
    if(!runtime.Ready || runtime.Issue!=null) {
      StartServer();await WaitPhase(w,true);
    }
    // Listening sockets alone cannot complete installation. Share the same
    // current-session and advertised-realm check as the Home play button.
    var elapsed=Stopwatch.StartNew();
    while(true){
      if(IsDisposed||Disposing)throw new OperationCanceledException();
      runtime.Poll();ObservePlay();
      if(runtime.Issue!=null||!runtime.Ready)
        throw new IOException(runtime.Issue??"서버 연결이 끊겼습니다. 홈에서 F5로 상태를 확인하세요.");
      if(GameOnline){
        if(playGate.NeedsConsent)throw new IOException("설치 완료 · 월드 응답을 확인할 수 없습니다. 홈에서 실행 여부를 확인하세요.");
        return;
      }
      string status=playGate.Hint??"서버 접속 준비를 확인하고 있습니다.";
      if(playGate.Silent(runtime)||playGate.AdvertisedPort>0&&playGate.AdvertisedPort!=runtime.World.Port||
          elapsed.ElapsedMilliseconds>=(playGate.Warming?WorldWarmup.Limit+16000:16000))
        throw new IOException("파일 적용 후 접속 준비를 확인하지 못했습니다.\n"+status);
      w.Send(status,-1);
      await Task.Delay(300);
    }
  }
}
