using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
[assembly:AssemblyTitle("판다리아 통합 런처")]
[assembly:AssemblyVersion("3.9.12.0")]
[assembly:AssemblyFileVersion("3.9.12.0")]

static class Pal {
  public static readonly Color Ink = Color.FromArgb(14, 26, 28), Panel = Color.FromArgb(205, 17, 33, 35), Line = Color.FromArgb(52, 82, 80), Text = Color.FromArgb(236, 240, 230),
                               Dim = Color.FromArgb(160, 182, 174), Gold = Color.FromArgb(226, 178, 92), GoldHi = Color.FromArgb(240, 198, 120),
                               Jade = Color.FromArgb(94, 200, 150), Amber = Color.FromArgb(240, 186, 80), Off = Color.FromArgb(120, 134, 132);
  public static Font F(float px, bool b = false) { return new Font("Malgun Gothic", px, b ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel); }
  public static GraphicsPath Round(RectangleF r, float d) {
    var p = new GraphicsPath();
    p.AddArc(r.X, r.Y, d, d, 180, 90);
    p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
    p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
    p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
    p.CloseFigure();
    return p;
  }
}

static partial class Native {
  static readonly object ConsoleLock=new object();
  [StructLayout(LayoutKind.Explicit, CharSet = CharSet.Unicode)]
  struct Rec {
    [FieldOffset(0)]
    public ushort Type;
    [FieldOffset(4)]
    public int Down;
    [FieldOffset(8)]
    public ushort Rep;
    [FieldOffset(10)]
    public ushort Vk;
    [FieldOffset(12)]
    public ushort Scan;
    [FieldOffset(14)]
    public char Ch;
    [FieldOffset(16)]
    public uint Ctl;
  }
  [DllImport("kernel32", SetLastError = true)]
  static extern bool AttachConsole(uint pid);
  [DllImport("kernel32")]
  static extern bool FreeConsole();
  [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)]
  static extern IntPtr CreateFile(string n, uint a, uint sh, IntPtr s, uint c, uint f, IntPtr t);
  [DllImport("kernel32")]
  static extern bool CloseHandle(IntPtr h);
  [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)]
  static extern bool WriteConsoleInputW(IntPtr h, Rec[] r, uint n, out uint w);
  [DllImport("kernel32")]
  static extern uint GetConsoleProcessList([Out] uint[] ids, uint len);
  [DllImport("kernel32", SetLastError = true)]
  static extern bool GenerateConsoleCtrlEvent(uint type, uint group);
  [DllImport("kernel32", SetLastError = true)]
  static extern bool SetConsoleCtrlHandler(IntPtr handler, bool add);
  static bool Dedicated(int pid) {
    var ids = new uint[4];
    uint n = GetConsoleProcessList(ids, (uint)ids.Length);
    return n == 2 && ids.Contains((uint)pid);
  }
  public static bool StopAuth(int pid) {
    FreeConsole();
    if (!AttachConsole((uint)pid)) return false;
    bool ignore = false;
    try {
      if (!Dedicated(pid)) return false;
      ignore = SetConsoleCtrlHandler(IntPtr.Zero, true);
      if (!ignore || !GenerateConsoleCtrlEvent(0, 0)) return false;
      // Windows 콘솔의 비동기 신호가 전달되기 전에 무시 플래그를 복구하지 않는다.
      Thread.Sleep(400);
      return true;
    } finally {
      FreeConsole();
      if (ignore) SetConsoleCtrlHandler(IntPtr.Zero, false);
    }
  }
  [StructLayout(LayoutKind.Sequential)]
  struct ConsoleSelection {
    public uint Flags;
    public short AnchorX,AnchorY,Left,Top,Right,Bottom;
  }
  [DllImport("kernel32", SetLastError=true)]
  static extern bool GetConsoleSelectionInfo(out ConsoleSelection info);
  internal static bool SelectionActive(uint flags){return (flags&3)!=0;}
  public static bool TypeLine(int pid,string line){
    bool selected;
    return TryLine(pid,line,out selected);
  }
  // Never dismiss a selection or send a second command to a waiting console.
  internal static bool TryLine(int pid, string line,out bool selected) {
    selected=false;
    lock(ConsoleLock){
      FreeConsole();
      if (!AttachConsole((uint)pid)) return false;
      try { return Dedicated(pid)&&WriteAttached(line,false,out selected); }
      finally { FreeConsole(); }
    }
  }
  static bool WriteAttached(string line,bool quiet,out bool selected){
      selected=false;
      ConsoleSelection info;
      if(!GetConsoleSelectionInfo(out info)){if(quiet)return false;}
      else if(SelectionActive(info.Flags)){selected=true;return false;}
      var h = CreateFile("CONIN$", 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
      if (h == new IntPtr(-1)) return false;
      try {
        uint count;
        if(quiet&&(!GetNumberOfConsoleInputEvents(h,out count)||count!=0))return false;
        var l = new List<Rec>();
        foreach (char c in line + "\r")
          for (int d = 1; d >= 0; d--) l.Add(new Rec { Type = 1, Down = d, Rep = 1, Ch = c, Vk = (ushort)(c == '\r' ? 13 : 0) });
        uint w;
        return WriteConsoleInputW(h, l.ToArray(), (uint)l.Count, out w) && w == l.Count;
      } finally { CloseHandle(h); }
  }
}

partial class Main : LauncherWindow {
  readonly string root = Discovery.Root ?? Discovery.AppBase;
  readonly ServerRuntime runtime;
  readonly UsageReports reports;
  readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer { Interval = 1000 };
  string Ini { get { return Path.Combine(root, "launcher.ini"); } }
  string client, bgFile, notice, lastSeen;
  bool noteBad, prompting, inTick;
  long doubleSince = -1;
  string startupExit;
  DateTime pendingBorn;
  DateTime until, since;
  Process pending, watchedWorld;
  int phase;
  bool starting { get { return phase > 0 && phase <= 3; } }
  bool stopping { get { return phase >= 9; } }
  int watchedPid;
  DateTime worldBorn, shutdownAt;
  int stopReportAt;
  bool stopMarker;
  SaveReceipt saving;
  string SaveStatus {get{return saving!=null&&saving.Confirmed ?
    "캐릭터 저장 확인  ·  "+Grace+"초 후 종료 요청":"캐릭터 저장 응답 대기  ·  "+Seconds+"초";}}
  int[] shutdownPids;
  DateTime[] shutdownTimes;
  string exitWarning;
  int Grace { get { return Math.Max(0, 5 - Seconds); } }
  MapWin mapWin;
  DiagnosticsWin diagnostics;
  static EventWaitHandle showRequest, startRequest, setupRequest, accountRequest;
  static bool InitialAccount;
  static bool AutoStart { get { return Environment.GetCommandLineArgs().Skip(1).Any(a => a.Equals("--start", StringComparison.OrdinalIgnoreCase)); } }

  public Main() {
    raidVisit=SceneCycle.Select(root,LauncherUpdate.Restarted);
    HallArt.Warm(raidVisit);
    runtime = new ServerRuntime(root);
    reports = new UsageReports(Discovery.AppBase);
    LoadIni();
    SetUp();
    tick.Tick += (s, e) => {
      PollCount();
      RefreshStatus();
      if(!releaseWriting&&!switching&&DateTime.UtcNow>=nextReleaseCheck)UpdateTick();
      if (prompting || hubOpen || !Enabled||opening||switching) return;
      bool account=accountRequest!=null&&accountRequest.WaitOne(0);
      bool updates=updateRequest!=null&&updateRequest.WaitOne(0);
      bool setup = setupRequest != null && setupRequest.WaitOne(0);
      bool run = startRequest != null && startRequest.WaitOne(0);
      bool show = showRequest != null && showRequest.WaitOne(0);
      if (!run && !show && !setup&&!updates&&!account){UpdateTick();return;}
      if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
      Activate();
      if(account&&phase==0)ManageAccount();
      else if(updates&&phase==0)OpenHub(6);
      else if (setup && phase==0) OpenHub(0);
      else if (run && phase == 0 && !runtime.Ready) OpenAfterCheck(false);
    };
    Shown += (s, e) => {
      reports.Start();
      runtime.Log("통합 런처 "+LauncherUpdate.Label+"  ·  종료 수정본  ·  " + ServerFiles.World);
      RefreshStatus();
      tick.Start();
      StartReleaseChecks();
      if(InitialAccount)BeginInvoke(new Action(ManageAccount));
      else if(LauncherUpdate.Returning)BeginInvoke(new Action(()=>OpenTarget(0,null,LauncherUpdate.ContinueStart)));
      else if(InitialUpdates)BeginInvoke(new Action(()=>OpenHub(6)));
      else if (!LauncherUpdate.Restarted && (InitialSetup || runtime.WorldProblem!=null && !runtime.Busy || (!AutoStart && !runtime.Busy && LooksNew())))
        BeginInvoke(new Action(()=>OpenHub(0)));
      else if (AutoStart && !runtime.Ready) OpenAfterCheck(false);
    };
    Activated += (s, e) => {
      if (phase == 0 && !prompting && !inTick) { runtime.Reload(false); RefreshStatus(); }
    };
    FormClosing += (s, e) => {
      if((releaseWriting||checkingDatabase)&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;return;}
      ClosingBody(e);if(e.Cancel)return;
      if (phase == 0 || e.CloseReason != CloseReason.UserClosing) return;
      prompting = true;
      try {
        e.Cancel = MessageBox.Show(this, "서버 작업이 진행 중입니다.\n런처를 닫으면 남은 단계는 실행되지 않습니다. 그래도 닫을까요?",
                                   Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes;
      } finally { prompting = false; }
    };
    FormClosed += (s, e) => {
      if(coins!=null)coins.Dispose();
      if(gameIme!=null)gameIme.Dispose();
      reports.Dispose();
      pollWork.Cancel=true;if(launchWork!=null)launchWork.Cancel=true;CancelAudit();
      tick.Stop();
      tick.Dispose();
      DropProcess();
      ReleaseWatch();
      if (mapWin != null && !mapWin.IsDisposed) mapWin.Close();
      if (diagnostics != null && !diagnostics.IsDisposed) diagnostics.Close();
    };
    // FormClosed 후에도 자식 컨트롤이 마지막 배경 그리기를 요청할 수 있다.
    Disposed += (s,e) => {
      var bitmap = Back;
      Back = null;
      if (bitmap != null) bitmap.Dispose();
      DropPlayers();
      tips.Dispose();
    };
    RefreshStatus();
    ActiveControl = bServer.Enabled ? bServer : bGame.Enabled ? bGame : bCheck;
  }

  internal static string HomeNotice(string message) {
    if(message==null)return null;
    // Keep the real model filename in diagnostics and the installer.
    return Regex.Replace(message.Replace(Core.Model,"로컬 AI 모델"),"카나나|kanana","로컬 AI",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
  }
  void Say(string message, bool bad = false) {
    // Live problems are rendered straight from the current scan. Do not
    // turn one into a permanent second error after the process disappears.
    if (bad && runtime.Conflict && message == runtime.Issue) {
      notice = null; noteBad = false; Invalidate(); return;
    }
    notice = HomeNotice(message);
    noteBad = bad;
    until = bad ? DateTime.MaxValue : DateTime.UtcNow.AddSeconds(7);
    Invalidate();
  }
  void DropProcess() {
    if (pending != null) pending.Dispose();
    pending = null;
  }
  readonly WorldWait worldWait=new WorldWait();
  readonly PlayGate playGate=new PlayGate();
  bool GameOnline {get{return playGate.Allows(runtime);}}
  void ObservePlay(){
    if(stopping){playGate.Reset();return;}
    bool was=GameOnline;
    playGate.Refresh(runtime,PlayGate.Clock);
    if(!was&&GameOnline){
      runtime.Log(playGate.NeedsConsent?"서버 포트와 기록 일치 · 월드 응답 별도 확인 필요":"게임 시작 준비 확인  ·  DB, 로그인 서버, 월드 응답과 실행 상태 일치");
      nextClientRead=DateTime.MinValue;
    }
  }
  bool CheckPlay(long session){return CheckPlay(session,false);}
  bool CheckPlay(long session,bool verifyFile){
    try{
      if(IsDisposed||phase!=0||hubOpen||switching||prompting)return false;
      runtime.Reload(verifyFile);runtime.Poll();ObservePlay();
      if(GameOnline&&session==playGate.Session)return true;
      Say(GameOnline?"실행 중인 서버가 바뀌었습니다. 게임 시작을 다시 눌러 주세요.":
        runtime.Issue??playGate.Hint??"세 서버가 모두 준비된 뒤 게임을 시작하세요.");
    }catch(Exception ex){
      playGate.Reset();
      runtime.Log("게임 시작 전 서버 확인 실패  ·  "+ex.Message);
      Say("서버 준비 상태를 확인할 수 없어 게임을 시작하지 않았습니다.");
    }finally{if(!IsDisposed)Buttons();}
    return false;
  }
  void Go(int next, Process p = null) {
    DropProcess();
    worldWait.Reset(next==10);
    if(next!=9)saving=null;
    phase = next;
    if(next!=0)playGate.Reset();
    pending = p;
    doubleSince = -1;
    since = pendingBorn = DateTime.UtcNow;
    if (starting && p != null) {
      try { pendingBorn = p.StartTime.ToUniversalTime(); }
      catch (InvalidOperationException) {} catch (System.ComponentModel.Win32Exception) {}
      if (phase == 3) startupExit = null;
    }
    notice = null;
    noteBad = false;
  }
  void Fail(string message) {
    Go(0);
    runtime.Log("중단  " + message);
    Say(message, true);
  }
  void Complete(string message) {
    Go(0);
    runtime.Log(message);
    Say(message);
  }
  int Seconds { get { return Math.Max(0, (int)(DateTime.UtcNow - since).TotalSeconds); } }

  void RefreshStatus() {
    if (inTick || prompting || IsDisposed) return;
    inTick = true;
    try {
      CheckConfigFile();
      runtime.Poll();
      runtime.Verify(false);
      if (!(starting && phase == 3 && pending != null)) ObserveWorld();
      TrackPlayers();
      UpdateMonitor();
      string state = string.Join("  ", runtime.All.Select((x, index) => x.Name + " " + (stopping && index == 12-phase && x.Pid != 0 ? "종료 중" : x.Label) + (x.Pid != 0 ? " (" + x.Pid + ")" : "")
                                  + (x.Detail == "" ? "" : " " + x.Detail)).ToArray());
      if (lastSeen != state) {
        runtime.Log(state);
        lastSeen = state;
      }
      bool worldStarting = phase == 3;
      if (phase != 0) Advance();
      if (worldStarting && phase == 0 && runtime.World.Ready) ObserveWorld();
      ObservePlay();
      reports.Poll(GameOnline&&!playGate.NeedsConsent,!stopping&&runtime.Ready&&playGate.AdvertisedPort>0&&
        runtime.World.Port>0&&playGate.AdvertisedPort!=runtime.World.Port,playGate.Session,
        !stopping&&runtime.Ready&&playGate.Silent(runtime));
    } catch (Exception e) { playGate.Reset(); Fail(e.Message); }
    finally {
      inTick = false;
      Buttons();
      Invalidate();
    }
  }

  void ReleaseWatch() {
    if (watchedWorld != null) watchedWorld.Dispose();
    watchedWorld = null;
    watchedPid = 0;
  }
  string RecordWorldExit() {
    int? code = Service.ReadExit(watchedWorld) ?? (phase == 10 ? Service.ReadExit(pending) : null);
    if(phase==10)runtime.Log("월드 종료 요청 후 "+Seconds+"초 경과  ·  종료 코드 "+(code.HasValue?"0x"+code.Value.ToString("X8"):"확인 불가"));
    ReleaseWatch();
    return runtime.WorldExitProblem(worldBorn,code);
  }
  void ObserveWorld() {
    if (runtime.Conflict) return;
    var w = runtime.World;
    if (w.Ready && (w.Pid != watchedPid || w.Since.ToUniversalTime() != worldBorn)) {
      startupExit = null;
      ReleaseWatch();
      watchedPid = w.Pid;
      worldBorn = w.Since.ToUniversalTime();
      watchedWorld = w.WatchExit();
    } else if (watchedPid != 0 && w.Off && !stopping) {
      var message = RecordWorldExit();
      if (message != null) Fail(message);
      else if (phase == 0) Complete("월드 서버가 종료되었습니다.");
    }
  }

  void StartServer() {
    if (phase != 0 || prompting) return;
    try {
      runtime.Reload(true);
      runtime.Poll();
      if (runtime.Issue != null) { Fail(runtime.Issue); return; }
      if (runtime.Ready) { Say(GameOnline?"이미 세 서버가 모두 준비되었습니다.":"서버의 접속 준비 상태를 확인합니다."); return; }
      Snapshot.CheckInterrupted(runtime.Root);
      if(!MapWorkers.BeforeStart(runtime,text=>{
        prompting=true;
        try{
          Form owner=currentHub!=null&&currentHub.Visible?(Form)currentHub:this;
          return MessageBox.Show(owner,text,"판다리아  ·  서버 시작 전 맵 설정",MessageBoxButtons.YesNoCancel,
            MessageBoxIcon.Question,MessageBoxDefaultButton.Button2);
        }finally{prompting=false;}
      })){Fail("서버 켜기를 취소했습니다. 맵 처리 설정을 유지했습니다.");return;}
      WorldOptions.EnsureNamesBeforeStart(runtime);
      if(!AiStartup.BeforeStart(runtime,text=>{
        prompting=true;
        try{
          Form owner=currentHub!=null&&currentHub.Visible?(Form)currentHub:this;
          return MessageBox.Show(owner,text,"판다리아  ·  AI 시작 설정",MessageBoxButtons.YesNoCancel,
            MessageBoxIcon.Question,MessageBoxDefaultButton.Button1);
        }finally{prompting=false;}
      })){Fail("서버 켜기를 취소했습니다. AI 설정은 변경하지 않았습니다.");return;}
      reports.Offer("server_start");
      try { ServerFiles.SaveIni(Ini, null); }
      catch (Exception x) { runtime.Log("설정 저장 실패  " + x.Message); }
      StartNext();
    } catch (Exception x) { Fail(x.Message); }
    Buttons();
    Invalidate();
  }
  void StartNext() {
    for (int index = 0; index < runtime.All.Length; index++) {
      var s = runtime.All[index];
      if (s.Ready) continue;
      if (s.Blocked) { Fail(runtime.Issue); return; }
      if (s == runtime.Auth && s.Off && runtime.World.Off &&
          !RealmRoute.Prepare(runtime, text => Ask(text, true))) {
        Fail("접속 정보 변경을 취소했습니다. 로그인과 월드는 시작하지 않았습니다."); return;
      }
      if(s==runtime.World && s.Off)PendingBots.BeforeWorld(runtime);
      Process proc;
      try{proc=s.Off?runtime.Start(s):s.Current();}
      catch(OperationCanceledException){throw;}
      catch(System.ComponentModel.Win32Exception issue){if(issue.NativeErrorCode!=1223)reports.Offer("server_failed");throw;}
      catch(Exception){reports.Offer("server_failed");throw;}
      if (proc == null) { Fail(s.Name + " 상태가 바뀌었습니다. 다시 확인하세요."); return; }
      Go(index + 1, proc);
      return;
    }
    Go(0);
    runtime.Log("세 서버의 포트를 확인했습니다. 접속 준비 완료를 확인합니다.");
  }
  bool StartupStopped() {
    if (!starting || pending == null || !pending.HasExited) return false;
    var service = runtime.All[phase - 1];
    int? code = Service.ReadExit(pending);
    if(code.HasValue&&code.Value!=0)reports.Offer(service==runtime.World?"world_exit":"server_failed");
    if (service == runtime.World) {
      string result = code.HasValue ? "0x" + code.Value.ToString("X8") : "코드 확인 불가";
      startupExit = DateTime.Now.ToString("HH:mm:ss") + "  월드 시작 중 종료 (" + result + ")";
      string report = runtime.WorldExitProblem(pendingBorn, code);
      if (report != null) runtime.Log(report);
      Fail("월드 시작 중 종료 (" + result + ")\nF5에서 최근 월드 종료 기록을 확인하세요.");
    } else {
      Fail(service.Name + " 시작 중 종료 (" + (code.HasValue ? code.Value.ToString() : "코드 확인 불가") + "). F5로 기록을 확인하세요.");
    }
    return true;
  }
  void Advance() {
    if (StartupStopped()) return;
    if (runtime.Conflict) {
      // If a second copy is already on its way out keep the original handle
      // and game lock while rechecking. Never stop or select either by guess.
      var w = runtime.World;
      if (phase == 3 && pending != null && w.Duplicate && (pending.Id == w.Pid || pending.Id == w.Other) &&
          runtime.Sql.Ready && runtime.Auth.Ready && runtime.ScanProblem == null) {
        long now = PlayGate.Clock;
        if (doubleSince < 0) doubleSince = now;
        if (now - doubleSince < 2500) return;
      }
      Fail(runtime.Issue); return;
    }
    doubleSince = -1;
    if (starting) {
      var s = runtime.All[phase - 1];
      if (runtime.Issue != null) { Fail(runtime.Issue); return; }
      if (!runtime.All.Take(phase - 1).All(x => x.Ready)) { Fail("앞서 켠 서버의 연결이 끊어졌습니다. 로그를 확인하세요."); return; }
      if (s.Ready) {
        if (pending != null && s.Pid != pending.Id) { Fail(s.Name + " PID가 변경되었습니다."); return; }
        StartNext();
      } else if (phase==3? !worldWait.StillWaiting(Seconds,pending!=null&&s.Pid==pending.Id?pending:null)
                          : Seconds>(phase==1?120:90)) {
        Fail(s.Name + " 응답이 늦습니다. 프로세스는 유지했습니다. 콘솔과 로그를 확인하세요.");
      }
      return;
    }
    if (!SameShutdownTargets()) { Fail("서버 프로세스가 바뀌어 남은 종료 단계를 중지했습니다."); return; }
    if (phase == 9) {
      if (runtime.World.Off) {
        RecordWorldExit();
        Fail("종료 요청 전에 월드가 먼저 꺼져 종료를 중지했습니다. 로그인 서버와 DB를 확인하세요.");
      } else AdvanceSave();
    } else if (phase == 10) {
      if (runtime.World.Off && (pending == null || pending.HasExited)) {
        exitWarning = RecordWorldExit();
        runtime.Log(exitWarning ?? "월드 정상 종료 기록 확인");
        StopLogin();
      }
      else {
        int elapsed=Seconds;
        if(elapsed>=stopReportAt){
          stopReportAt=elapsed+15;
          try{stopMarker=ServerRuntime.HasEnding(Path.Combine(runtime.Repack,"Server.log"),since,"Halting process...");}
          catch(IOException){}catch(UnauthorizedAccessException){}
          runtime.Log("월드 종료 대기  "+elapsed+"초  ·  PID "+watchedPid+"  ·  Halting "+(stopMarker?"기록 확인":"미확인")+"  ·  로그인 서버와 DB 유지");
        }
        var original=pending!=null&&runtime.World.Pid==pending.Id?pending:null;
        if(!worldWait.StillWaiting(elapsed,original,runtime.World.State==ServiceState.Starting,stopMarker))
          Fail((elapsed>1800?"월드 종료 대기 30분 초과":"최근 3분간 월드 종료 진행을 확인하지 못했습니다.")+
            "  ·  로그인 서버와 DB 유지. 콘솔 선택 상태와 서버 로그를 확인하세요.");
      }
    } else if (phase == 11) {
      if (!runtime.World.Off) { Fail("월드가 다시 실행되어 DB를 유지했습니다."); return; }
      if (runtime.Auth.Off) {
        if (!ServerRuntime.HasEnding(Path.Combine(runtime.Repack,"Auth.log"), shutdownAt, "Halting process..."))
          exitWarning = exitWarning ?? "로그인 서버의 종료 완료 기록을 확인하지 못했습니다.";
        StopDatabase();
      }
      else if (Seconds > 45) Fail("로그인 서버가 종료되지 않았습니다. 로그인 콘솔을 확인하세요.");
    } else if (phase == 12) {
      if (runtime.Sql.Off) {
        if (pending != null && !pending.HasExited && Seconds < 90) return;
        if (pending == null || !pending.HasExited || pending.ExitCode != 0)
          exitWarning = exitWarning ?? "MySQL 종료 명령의 완료를 확인하지 못했습니다.";
        FinishStop();
      }
      else if (pending != null && pending.HasExited && pending.ExitCode != 0) Fail("DB 종료가 거부되었습니다. MySQL 설정과 권한을 확인하세요.");
      else if (Seconds > 90) Fail("DB가 종료되지 않았습니다. MySQL 콘솔을 확인하세요.");
    }
  }

  bool Ask(string text, bool noDefault) {
    prompting = true;
    try {
      return MessageBox.Show(this, text, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                             noDefault ? MessageBoxDefaultButton.Button2 : MessageBoxDefaultButton.Button1) == DialogResult.Yes;
    } finally { prompting = false; }
  }

  void StopServer() { StopServer(false); }
  void StopServer(bool alreadyApproved) {
    CancelAudit();
    if (phase == 9) {
      Complete("종료 예약을 취소했습니다. 서버가 계속 실행됩니다.");
      Buttons();
      return;
    }
    if (stopping || prompting || starting) return;
    runtime.Poll();
    if (runtime.Conflict || !runtime.Busy) { Say(runtime.Issue ?? "실행 중인 서버가 없습니다.", true); return; }
    if (runtime.All.Any(s => s.State == ServiceState.Starting)) { Say("로딩이 완료된 뒤 안전하게 종료할 수 있습니다.", true); return; }
    ObserveWorld();
    shutdownPids = runtime.All.Select(x => x.Pid).ToArray();
    shutdownTimes = runtime.All.Select(x => x.Since).ToArray();
    string detail = runtime.World.Ready ?
      "\n월드의 전체 저장 응답을 확인한 뒤 종료합니다.\n최소 5초 동안 취소할 수 있습니다. 저장이 확인되지 않으면 종료하지 않습니다.\n월드, 로그인 서버, DB를 순서대로 종료합니다.\n종료가 끝날 때까지 콘솔 창을 닫거나 Ctrl+C를 누르지 마세요." : "";
    if (!alreadyApproved && !Ask("이 런처의 서버를 모두 종료할까요?" + detail, true)) return;
    try {
      runtime.Poll();
      if (runtime.Conflict || !SameShutdownTargets() || !shutdownPids.SequenceEqual(runtime.All.Select(x => x.Pid))) { Fail("실행 상태가 바뀌어 종료를 중단했습니다."); return; }
      exitWarning = null;
      shutdownAt = DateTime.UtcNow;
      if (runtime.World.Off) { StopLogin(); return; }
      SaveWorld();
    } catch (Exception x) { Fail(x.Message); }
    finally { Buttons(); Invalidate(); }
  }
  bool SameShutdownTargets() {
    if (shutdownPids == null) return false;
    for (int i=0; i<runtime.All.Length; i++) {
      var s = runtime.All[i];
      if (s.Pid != 0 && (s.Pid != shutdownPids[i] || s.Since != shutdownTimes[i])) return false;
    }
    return true;
  }
  void SaveWorld() {
    using (var w = runtime.World.Current()) {
      if(w==null||!runtime.World.Ready||!runtime.Sql.Ready||runtime.Get("Console.Enable")!="1"){
        Fail("월드 콘솔과 DB가 준비되어야 저장 후 종료할 수 있습니다.");return;
      }
      string error=Native.BeginSave(w,out saving);
      if(error!=null){Fail(error);return;}
    }
    runtime.Log("월드 전체 캐릭터 저장 요청  saveall");
    Go(9);
  }
  void AdvanceSave(){
    if(saving==null||!runtime.World.Ready||!runtime.Sql.Ready||!saving.Matches(runtime.World.Pid,runtime.World.Since)){
      Fail("월드 또는 DB 상태가 바뀌어 종료를 중단했습니다.");return;
    }
    if(!saving.Confirmed){
      if(Seconds>=SaveReceipt.Timeout){
        Fail("월드 저장 응답을 확인하지 못해 종료하지 않았습니다. 콘솔의 saveall 결과와 F5의 월드 지연을 확인하세요.");return;
      }
      using(var world=runtime.World.Current()){
        string error=Native.CollectSave(world,saving);
        if(error!=null){Fail(error);return;}
      }
      if(saving.Confirmed)runtime.Log("월드 전체 캐릭터 저장 응답 확인  saveall  ·  PID "+runtime.World.Pid);
    }
    if(saving.Ready(Seconds))ShutdownWorld();
  }
  void ShutdownWorld() {
    // Keep the original process handle even if the server exits between polls.
    var w=runtime.World.WatchExit();
    if(w==null){Fail("저장한 월드의 종료 감시를 시작하지 못했습니다. 서버 상태를 다시 확인하세요.");return;}
    try{
      string error=Native.ShutdownSaved(w,saving,Seconds);
      if(error!=null){Fail(error);return;}
      stopReportAt=15;stopMarker=false;
      runtime.Log("월드 종료 요청  server shutdown 5  ·  PID "+w.Id+"  ·  봇 설정 "+runtime.Get("PlayerBots.PlayerbotAmount"));
      Go(10,w);
      w=null;
    }finally{if(w!=null)w.Dispose();}
  }
  void FinishStop() {
    if (exitWarning != null) {
      runtime.Log("서버는 모두 꺼졌으나 정상 종료를 확인하지 못했습니다. " + exitWarning);
      Go(0);
      Say(exitWarning, true);
    } else Complete("서버를 모두 정상 종료했습니다.");
  }
  void StopLogin() {
    runtime.Poll();
    if (runtime.Conflict || !runtime.World.Off || !SameShutdownTargets()) { Fail("월드 종료를 확인하지 못해 로그인 서버와 DB를 유지했습니다."); return; }
    if (runtime.Auth.Off) { StopDatabase(); return; }
    using (var auth = runtime.Auth.Current()) {
      if (auth == null) {
        Fail("로그인 서버 콘솔에서 Ctrl+C로 닫은 뒤 서버 끄기를 다시 누르세요.");
        return;
      }
      // CTRL_C_EVENT는 발신 프로세스까지 전달될 수 있어 전용 보조 프로세스로 격리한다.
      var psi = new ProcessStartInfo(Application.ExecutablePath,
        "--signal-login " + auth.Id + " " + auth.StartTime.ToUniversalTime().Ticks + " \"" + root + "\"") {
          WorkingDirectory = root, UseShellExecute = false, CreateNoWindow = true
      };
      Go(11,Process.Start(psi));
    }
    runtime.Log("로그인 서버 종료 요청");
  }
  void StopDatabase() {
    runtime.Poll();
    if (runtime.Conflict || !runtime.World.Off || !runtime.Auth.Off || !SameShutdownTargets()) { Fail("다른 서버의 종료를 확인하지 못해 DB를 유지했습니다."); return; }
    if (runtime.Sql.Off) { FinishStop(); return; }
    var cmd = runtime.MySqlCommand(true);
    if (!runtime.World.Off || !runtime.Auth.Off || !SameShutdownTargets()) { Fail("다른 서버가 시작되어 DB 종료를 중단했습니다."); return; }
    runtime.Log("MySQL 정상 종료 요청");
    Go(12, Process.Start(cmd));
  }

  void OpenMap() {
    if(currentPage is MapWin||!Navigate())return;
    mapWin=new MapWin(root){SessionView=raw=>Roster.ForWorld(runtime,playGate,raw)};
    ShowTab(mapWin,bMap,()=>mapWin=null);
  }
  void OpenParticipation(){
    if(prompting||opening||switching||releaseWriting||phase!=0||IsDisposed)return;
    prompting=true;
    try{using(var view=new ParticipationPage(reports))view.ShowDialog(this);}
    finally{prompting=false;}
  }
  void OpenDiagnostics(bool logs) {
    if(currentPage is DiagnosticsWin){diagnostics.SelectPage(logs);return;}
    if(!Navigate())return;
    diagnostics=new DiagnosticsWin(runtime,DiagnosticText,()=>!IsDisposed&&phase==0&&!prompting&&currentPage==diagnostics&&!releaseWriting&&!switching&&!opening,()=>OpenHub(4),OpenParticipation,()=>OpenTarget(4,"@alternate"),playGate);
    ShowTab(diagnostics,bCheck,()=>diagnostics=null);
    diagnostics.SelectPage(logs);
  }
  void LoadIni() {
    bgFile = Path.Combine(root, "launcher_bg.jpg");
    client=null;
    bool linked=false;
    if (File.Exists(Ini)) {
      try {
        var kv = ServerFiles.Settings(Ini);
        string c = ServerFiles.Value(kv, "client", "");
        string bg = ServerFiles.Value(kv, "background", "");
        if (c.Length > 0) {
          linked=true;
          var path = Path.GetFullPath(Path.Combine(root, c));
          client=Discovery.ClientAt(path);
          if(client!=null&&!ServerFiles.SamePath(path,client)){
            try{
              if(DirectInstall.MigrateGameLink(root,c,client))runtime.Log("기존 게임 연결을 같은 폴더의 Wow.exe로 변경했습니다.");
              else runtime.Log("기존 설정 파일을 유지하고 같은 폴더의 Wow.exe를 사용합니다.");
            }catch(Exception e){runtime.Log("Wow.exe 경로 저장 보류  "+e.GetType().Name);}
          }
        }
        if (bg.Length > 0 && !bg.StartsWith(@"\\") && File.Exists(Path.Combine(root, bg))) bgFile = Path.Combine(root, bg);
      } catch (Exception x) { runtime.Log("launcher.ini 열기 실패  " + x.Message); }
    }
    if (!linked) client = Discovery.Game(root);
  }
  static bool Is548(string exe) { return Discovery.ValidExe(exe); }
  void Pick() { OpenHub(0); }
  void StartGame(long session,bool withChat) {
    if(opening||releaseWriting||!CheckPlay(session))return;
    ReadRealm(true);
    if(remoteRealm!=""){Inform("접속 서버가 변경되었습니다. 주소를 확인한 뒤 다시 시작하세요.");return;}
    if (!Discovery.ValidExe(client)) { Pick(); return; }
    if(Language.Running(Path.GetDirectoryName(client))) {Say("선택한 게임이 이미 실행 중입니다.");return;}
    GameConnection link;
    try{link=GameConnection.Read(client);}
    catch(Exception ex){Say("게임 설정 확인 실패  ·  "+ex.Message,true);return;}
    bool local=link.Local(runtime.Auth.Port);
    if(link.CanFix(runtime.Auth.Port)){Say("접속 설정이 변경되었습니다. 게임 시작을 다시 눌러 주세요.",true);return;}
    if (!local && !Ask(link.Summary(runtime.Auth.Port)+"\n로컬 서버 접속을 확인할 수 없습니다.\n‘간편 설치 → 게임 설정’에서 확인할 수 있습니다.\n현재 설정을 유지하고 실행할까요?", true)) return;
    // A modal question or an update may have outlived the original server.
    if (!CheckPlay(session)) return;
    if (Language.Running(Path.GetDirectoryName(client))) {Say("선택한 게임이 이미 실행 중입니다.");return;}
    if(local){
      try{CoinRequest.Prepare(client);}
      catch(IOException){runtime.Log("배틀코인 대화창 연동 파일 확인 필요");}
      catch(UnauthorizedAccessException){runtime.Log("배틀코인 대화창 연동 폴더 권한 확인 필요");}
    }
    DateTime requested=DateTime.Now;
    if (Run(client, Path.GetDirectoryName(client),game:true,withChat:withChat)) {
      launchedGame=client;gameRequested=requested;
      if(coins!=null)coins.Dispose();
      coins=local?new CoinWatch(Say,runtime.Root,client,requested,gamePid):null;
      if(local)reports.Game(client,requested,runtime.Auth.Port,session);
      runtime.Log("게임 실행 요청  "+Path.GetFileName(client)+"  빌드 18414");
      Say(languageNotice??"게임을 실행했습니다.");
    }
  }
  int gamePid;
  CoinWatch coins;
  GameIme gameIme;
  bool Run(string f, string cwd, string args = "", bool game = false, bool withChat = false) {
    try {
      var start=game?GameBinary.LaunchInfo(f):new ProcessStartInfo(f, args) { WorkingDirectory = cwd, UseShellExecute = true };
      if(game)f=start.FileName;
      using (var p = Process.Start(start)) {
        if(game){
          if(p==null)throw new InvalidOperationException("선택한 게임의 실행을 확인할 수 없습니다.");
          gamePid=p.Id;
          if(withChat)StartChat(p,f);
          try{
            if(gameIme!=null)gameIme.Dispose();
            gameIme=GameIme.Attach(p,f);
            if(gameIme==null)runtime.Log("한영 도우미  ·  기존 도우미 실행 중 또는 게임 연결 대기");
          }catch(Exception ex){runtime.Log("한영 도우미 연결 실패  "+ex.GetType().Name);}
        }
      }
      return true;
    } catch (Exception x) {
      var win32=x as System.ComponentModel.Win32Exception;
      if(f==client&&!(x is OperationCanceledException)&&(win32==null||win32.NativeErrorCode!=1223))reports.Offer("game_failed");
      Say(Path.GetFileName(f) + " 실행 실패 · " + x.Message, true);
      return false;
    }
  }

  [STAThread]
  static void Main_() {
    var args = Environment.GetCommandLineArgs();
    if(args.Length>1&&args[1]=="--release-relay"){Environment.ExitCode=LauncherUpdate.Relay(args);return;}
    if (args.Length > 1 && args[1] == "--signal-login") {
      Environment.ExitCode = 1;
      try {
        int id;
        long started;
        if (args.Length != 5 || !int.TryParse(args[2], out id) || !long.TryParse(args[3], out started)) return;
        if (!Discovery.IsServer(args[4])) return;
        var rt = new ServerRuntime(SafeFiles.Full(args[4]));
        rt.Poll();
        if (!rt.World.Off || rt.Conflict || !rt.Auth.Ready || rt.Auth.Pid != id || rt.Auth.Since.ToUniversalTime().Ticks != started) return;
        using (var a = rt.Auth.Current()) {
          if (a != null && Native.StopAuth(a.Id)) Environment.ExitCode = 0;
        }
      } catch (Exception) { Environment.ExitCode = 2; }
      return;
    }
    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
    Application.EnableVisualStyles();
    Application.SetCompatibleTextRenderingDefault(false);
    try {
      bool choose=args.Contains("--choose");
      InitialAccount=args.Contains("--account");InitialSetup=args.Contains("--setup");InitialUpdates=args.Contains("--updates");
      int worldArg=Array.IndexOf(args,"--world");
      if(worldArg>0 && args.Length>worldArg+1 && File.Exists(args[worldArg+1])) InitialWorld=args[worldArg+1];
      int explicitRoot=Array.IndexOf(args,"--root");
      if(explicitRoot>0 && args.Length>explicitRoot+1) {
        Discovery.Root=Discovery.Normalize(args[explicitRoot+1]);
        if(Discovery.Root==null)choose=true;
      } else {
        Discovery.Root=Discovery.Normalize(Discovery.AppBase);
        if(Discovery.Root==null && Path.GetFileName(Discovery.AppBase).Equals("배포용"))
          Discovery.Root=Discovery.Normalize(Path.GetDirectoryName(Discovery.AppBase));
      }
      if(choose||Discovery.Root==null){
        if(AutoStart&&Discovery.Root==null)MessageBox.Show("서버가 설치되어 있지 않습니다. 서버를 설치하세요","판다리아  ·  실행 전 확인");
        using(var welcome=new Welcome(Discovery.Root)){
          if(welcome.ShowDialog()!=DialogResult.OK)return;
          Discovery.Root=welcome.Selected;
          InitialWorld=welcome.SelectedWorld;
          if(welcome.NewlyInstalled)InitialSetup=true;
        }
      }
    } catch(Exception x){ MessageBox.Show(x.Message,"판다리아  ·  설치 위치");return; }
    bool first;
    string owner;
    using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(SafeFiles.Full(Discovery.Root).ToUpperInvariant())))
      owner = "PandariaKoLauncher30_" + ServerFiles.Hash(ms).Substring(0, 24);
    using (var m = new Mutex(true, owner + "_run", out first)) {
      if (!first) {
        try {
          using (var ev = EventWaitHandle.OpenExisting(owner + (InitialAccount?"_account":InitialUpdates?"_updates":InitialSetup ? "_setup" : AutoStart ? "_start" : "_show"))) ev.Set();
        } catch (WaitHandleCannotBeOpenedException) {
          MessageBox.Show("이 서버의 통합 런처가 시작되고 있습니다.", "판다리아 통합 런처");
        }
        return;
      }
      Action<object> die = x => {
        try {
          File.WriteAllText(Path.Combine(Discovery.Root, "launcher_v31_error.txt"), DateTime.Now + "\r\n" + x, Encoding.UTF8);
        } catch {}
        MessageBox.Show("런처에 오류가 생겼습니다.\nlauncher_v31_error.txt 파일을 확인하세요.", "판다리아 통합 런처");
      };
      AppDomain.CurrentDomain.UnhandledException += (o, e) => die(e.ExceptionObject);
      Application.ThreadException += (o, e) => {
        die(e.Exception);
        Application.Exit();
      };
      try {
        using (showRequest = new EventWaitHandle(false, EventResetMode.AutoReset, owner + "_show"))
        using (startRequest = new EventWaitHandle(false, EventResetMode.AutoReset, owner + "_start"))
        using (setupRequest = new EventWaitHandle(false, EventResetMode.AutoReset, owner + "_setup"))
        using (accountRequest = new EventWaitHandle(false, EventResetMode.AutoReset, owner + "_account"))
        using (updateRequest = new EventWaitHandle(false, EventResetMode.AutoReset, owner + "_updates"))
        using (var form = new Main()) Application.Run(form);
      } catch (Exception x) { die(x); }
    }
  }
  static class P {
    [STAThread]
    static void Main() { if(!HandleChatArgs()) Main_(); }
  }
}
