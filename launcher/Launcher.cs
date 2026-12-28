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
using System.Threading;
using System.Windows.Forms;
[assembly:AssemblyTitle("판다리아 통합 런처")]
[assembly:AssemblyVersion("3.1.1.0")]
[assembly:AssemblyFileVersion("3.1.1.0")]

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

static class Native {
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
  // 다른 프로그램의 콘솔 창에 한 줄을 입력한다
  public static bool TypeLine(int pid, string line) {
    FreeConsole();
    if (!AttachConsole((uint)pid)) return false;
    try {
      if (!Dedicated(pid)) return false;
      var h = CreateFile("CONIN$", 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
      if (h == new IntPtr(-1)) return false;
      try {
        var l = new List<Rec>();
        foreach (char c in line + "\r")
          for (int d = 1; d >= 0; d--) l.Add(new Rec { Type = 1, Down = d, Rep = 1, Ch = c, Vk = (ushort)(c == '\r' ? 13 : 0) });
        uint w;
        return WriteConsoleInputW(h, l.ToArray(), (uint)l.Count, out w) && w == l.Count;
      } finally { CloseHandle(h); }
    } finally { FreeConsole(); }
  }
}

partial class Main : Form {
  readonly string root = Discovery.Root ?? Discovery.AppBase;
  readonly ServerRuntime runtime;
  readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer { Interval = 1000 };
  string Ini { get { return Path.Combine(root, "launcher.ini"); } }
  string client, bgFile, notice, lastSeen;
  bool noteBad, prompting, inTick;
  DateTime until, since;
  Process pending, watchedWorld;
  int phase;
  bool starting { get { return phase > 0 && phase <= 3; } }
  bool stopping { get { return phase >= 9; } }
  int watchedPid;
  DateTime worldBorn, shutdownAt;
  int[] shutdownPids;
  DateTime[] shutdownTimes;
  string exitWarning;
  int Grace { get { return Math.Max(0, 5 - Seconds); } }
  MapWin mapWin;
  DiagnosticsWin diagnostics;
  static EventWaitHandle showRequest, startRequest, setupRequest;
  static bool AutoStart { get { return Environment.GetCommandLineArgs().Skip(1).Any(a => a.Equals("--start", StringComparison.OrdinalIgnoreCase)); } }

  public Main() {
    runtime = new ServerRuntime(root);
    LoadIni();
    SetUp();
    tick.Tick += (s, e) => {
      RefreshStatus();
      if(!releaseWriting&&!switching&&DateTime.UtcNow>=nextReleaseCheck)UpdateTick();
      if (prompting || hubOpen || !Enabled||opening||switching) return;
      bool updates=updateRequest!=null&&updateRequest.WaitOne(0);
      bool setup = setupRequest != null && setupRequest.WaitOne(0);
      bool run = startRequest != null && startRequest.WaitOne(0);
      bool show = showRequest != null && showRequest.WaitOne(0);
      if (!run && !show && !setup&&!updates){UpdateTick();return;}
      if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
      Activate();
      if(updates&&phase==0)OpenHub(6);
      else if (setup && phase==0) OpenHub(0);
      else if (run && phase == 0 && !runtime.Ready) OpenAfterCheck(false);
    };
    Shown += (s, e) => {
      runtime.Log("통합 런처 "+LauncherUpdate.Label+"  ·  종료 수정본  ·  " + ServerFiles.World);
      RefreshStatus();
      tick.Start();
      StartReleaseChecks();
      if(InitialUpdates)BeginInvoke(new Action(()=>OpenHub(6)));
      else if (!LauncherUpdate.Restarted && (InitialSetup || runtime.WorldProblem!=null && !runtime.Busy || (!AutoStart && !runtime.Busy && LooksNew())))
        BeginInvoke(new Action(()=>OpenHub(0)));
      else if (AutoStart && !runtime.Ready) OpenAfterCheck(false);
    };
    Activated += (s, e) => {
      if (phase == 0 && !prompting && !inTick) { runtime.Reload(false); RefreshStatus(); }
    };
    FormClosing += (s, e) => {
      if(releaseWriting&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;return;}
      if (phase == 0 || e.CloseReason != CloseReason.UserClosing) return;
      prompting = true;
      try {
        e.Cancel = MessageBox.Show(this, "서버 작업이 진행 중입니다.\n런처를 닫으면 남은 단계는 실행되지 않습니다. 그래도 닫을까요?",
                                   Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes;
      } finally { prompting = false; }
    };
    FormClosed += (s, e) => {
      pollWork.Cancel=true;CancelAudit();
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
      tips.Dispose();
    };
    RefreshStatus();
    ActiveControl = bServer.Enabled ? bServer : bGame.Enabled ? bGame : bCheck;
  }

  void Say(string message, bool bad = false) {
    notice = message;
    noteBad = bad;
    until = bad ? DateTime.MaxValue : DateTime.UtcNow.AddSeconds(7);
    Invalidate();
  }
  void DropProcess() {
    if (pending != null) pending.Dispose();
    pending = null;
  }
  void Go(int next, Process p = null) {
    DropProcess();
    phase = next;
    pending = p;
    since = DateTime.UtcNow;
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
      runtime.Poll();
      runtime.Verify(false);
      ObserveWorld();
      string state = string.Join("  ", runtime.All.Select((x, index) => x.Name + " " + (stopping && index == 12-phase && x.Pid != 0 ? "종료 중" : x.Label) + (x.Pid != 0 ? " (" + x.Pid + ")" : "")
                                  + (x.Detail == "" ? "" : " " + x.Detail)).ToArray());
      if (lastSeen != state) {
        runtime.Log(state);
        lastSeen = state;
      }
      if (phase != 0) Advance();
    } catch (Exception e) { Fail(e.Message); }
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
    ReleaseWatch();
    return runtime.WorldExitProblem(worldBorn,code);
  }
  void ObserveWorld() {
    if (runtime.Conflict) return;
    var w = runtime.World;
    if (w.Ready && (w.Pid != watchedPid || w.Since.ToUniversalTime() != worldBorn)) {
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
      if (runtime.Ready) { Say("이미 세 서버가 모두 준비되었습니다."); return; }
      Snapshot.CheckInterrupted(runtime.Root);
      WorldOptions.EnsureNamesBeforeStart(runtime);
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
      if (s.Blocked) { Fail(s.Detail); return; }
      Process proc = s.Off ? runtime.Start(s) : s.Current();
      if (proc == null) { Fail(s.Name + " 상태가 바뀌었습니다. 다시 확인하세요."); return; }
      Go(index + 1, proc);
      return;
    }
    Complete("세 서버가 모두 준비되었습니다. 게임을 시작할 수 있습니다.");
  }
  void Advance() {
    if (runtime.Conflict) { Fail(runtime.Issue); return; }
    if (starting) {
      var s = runtime.All[phase - 1];
      if (runtime.Issue != null) { Fail(runtime.Issue); return; }
      if (!runtime.All.Take(phase - 1).All(x => x.Ready)) { Fail("앞서 켠 서버의 연결이 끊어졌습니다. 로그를 확인하세요."); return; }
      if (pending != null && pending.HasExited) {
        int code = pending.ExitCode;
        Fail(s.Name + "가 종료되었습니다 (코드 " + code + "). " + (s == runtime.Sql ? "서버 로그에서 MySQL 기록을 확인하세요." : "서버 로그를 확인하세요."));
        return;
      }
      if (s.Ready) {
        if (pending != null && s.Pid != pending.Id) { Fail(s.Name + " PID가 변경되었습니다."); return; }
        StartNext();
      } else if (Seconds > (phase == 3 ? 600 : phase == 1 ? 120 : 90)) {
        Fail(s.Name + " 응답이 늦습니다. 프로세스는 유지했습니다. 콘솔과 로그를 확인하세요.");
      }
      return;
    }
    if (!SameShutdownTargets()) { Fail("서버 프로세스가 바뀌어 남은 종료 단계를 중지했습니다."); return; }
    if (phase == 9) {
      if (runtime.World.Off) {
        exitWarning = RecordWorldExit() ?? "예약한 종료 전에 월드가 먼저 꺼졌습니다.";
        StopLogin();
      } else if (Grace <= 0) ShutdownWorld();
    } else if (phase == 10) {
      if (runtime.World.Off && (pending == null || pending.HasExited)) {
        exitWarning = RecordWorldExit();
        runtime.Log(exitWarning ?? "월드 정상 종료 기록 확인");
        StopLogin();
      }
      else if (Seconds > 180) Fail("월드 저장이 3분 넘게 걸리고 있습니다. 로그인 서버와 DB는 유지했습니다.");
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
      "\n저장 요청 후 5초 동안 취소할 수 있습니다.\n월드, 로그인 서버, DB를 순서대로 종료합니다." : "";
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
      if (w == null || !runtime.World.Ready || !runtime.Sql.Ready || !Native.TypeLine(w.Id, "saveall")) {
        Fail("월드 저장 요청을 보내지 못해 서버를 유지했습니다. 월드 콘솔을 확인하세요.");
        return;
      }
    }
    runtime.Log("월드 캐릭터 저장 요청  saveall");
    Go(9);
  }
  void ShutdownWorld() {
    var w = runtime.World.Current();
    if (w == null || !runtime.World.Ready || !Native.TypeLine(w.Id, "server shutdown 5")) {
      if (w != null) w.Dispose();
      Fail("월드 콘솔에 server shutdown 5 를 입력하세요. 종료 후 다시 서버 끄기를 누르세요.");
      return;
    }
    runtime.Log("월드 종료 요청  server shutdown 5");
    Go(10,w);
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
    if (mapWin == null || mapWin.IsDisposed) {
      mapWin = new MapWin(root);
      mapWin.Show();
    } else {
      if (mapWin.WindowState == FormWindowState.Minimized) mapWin.WindowState = FormWindowState.Normal;
      mapWin.Activate();
    }
  }
  void OpenDiagnostics(bool logs) {
    if (diagnostics == null || diagnostics.IsDisposed) {
      diagnostics = new DiagnosticsWin(runtime, DiagnosticText);
      diagnostics.Show(this);
    }
    diagnostics.SelectPage(logs);
    if (diagnostics.WindowState == FormWindowState.Minimized) diagnostics.WindowState = FormWindowState.Normal;
    diagnostics.Activate();
  }
  void LoadIni() {
    bgFile = Path.Combine(root, "launcher_bg.jpg");
    if (File.Exists(Ini)) {
      try {
        var kv = ServerFiles.Settings(Ini);
        string c = ServerFiles.Value(kv, "client", "");
        string bg = ServerFiles.Value(kv, "background", "");
        if (c.Length > 0) {
          var path = Path.GetFullPath(Path.Combine(root, c));
          if (Discovery.ValidExe(path)) client = path;
        }
        if (bg.Length > 0 && !bg.StartsWith(@"\\") && File.Exists(Path.Combine(root, bg))) bgFile = Path.Combine(root, bg);
      } catch (Exception x) { runtime.Log("launcher.ini 열기 실패  " + x.Message); }
    }
    if (client == null) client = FindClient();
  }
  static bool Is548(string exe) { return Discovery.ValidExe(exe); }
  string FindClient() { return Discovery.Game(root); }
  void Pick() { OpenHub(4); }
  bool LocalClient(string address) {
    return ServerRuntime.Local(address) && runtime.Auth.Port==3724 ||
           address=="127.0.0.1:"+runtime.Auth.Port || address=="localhost:"+runtime.Auth.Port;
  }
  string RealmAddress() {
    if (client == null) return null;
    try {
      foreach (var line in File.ReadAllLines(Path.Combine(Path.GetDirectoryName(client), "WTF", "Config.wtf"))) {
        var m = System.Text.RegularExpressions.Regex.Match(line, "^\\s*SET\\s+realmlist\\s+\"?([^\"\\s]+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (m.Success) return m.Groups[1].Value;
      }
    } catch (IOException) {} catch (UnauthorizedAccessException) {}
    return null;
  }
  async void StartGame() {
    if (!Discovery.ValidExe(client)) { Pick(); return; }
    if(Language.Running(Path.GetDirectoryName(client))) {Say("선택한 게임이 이미 실행 중입니다.");return;}
    runtime.Poll();
    var a = RealmAddress();
    if (!LocalClient(a) && !Ask("게임의 로컬 접속 주소를 확인할 수 없습니다.\n현재 주소  " + (a ?? "미설정") + "\n그래도 실행할까요?", true)) return;
    if (!runtime.Ready && LocalClient(a)) {
      if(runtime.Issue!=null) {OpenHub(0);return;}
      if (!Ask("서버를 켜고 준비되는 대로 게임을 시작할까요?", false)) return;
      try{await Power(new WorkReport());}catch(Exception ex){if(!IsDisposed)Say(ex.Message,true);return;}
      if(IsDisposed||!Discovery.ValidExe(client)||!LocalClient(RealmAddress())||Language.Running(Path.GetDirectoryName(client)))return;
    }
    if (Run(client, Path.GetDirectoryName(client))) {
      runtime.Log("게임 실행 요청  "+Path.GetFileName(client)+"  빌드 18414");
      Say("게임을 실행했습니다.");
    }
  }
  bool Run(string f, string cwd, string args = "") {
    try {
      using (var p = Process.Start(new ProcessStartInfo(f, args) { WorkingDirectory = cwd, UseShellExecute = true })) {}
      return true;
    } catch (Exception x) {
      Say(Path.GetFileName(f) + " 실행 실패 · " + x.Message, true);
      return false;
    }
  }

  void MakeGm() {
    runtime.Poll();
    if (!runtime.Sql.Ready || stopping) {
      Say("먼저 \"서버 켜기\"로 데이터베이스를 켜 주세요.", true);
      return;
    }
    using (var f = new Form { Text = "GM 계정 만들기", ClientSize = new Size(380, 222), FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
                              StartPosition = FormStartPosition.CenterParent, AutoScaleMode = AutoScaleMode.None, Font = Pal.F(14), ShowInTaskbar = false }) {
      f.Controls.Add(new Label { Text = "영문자와 숫자만, 각각 16자까지 쓸 수 있습니다.\n이미 있는 계정이면 GM 등급만 올리고 비밀번호는 그대로 둡니다.",
                                 Bounds = new Rectangle(18, 14, 350, 42) });
      var a = new TextBox { Bounds = new Rectangle(110, 68, 250, 26), MaxLength = 16 };
      var b = new TextBox { Bounds = new Rectangle(110, 104, 250, 26), MaxLength = 16, UseSystemPasswordChar = true };
      var c = new TextBox { Bounds = new Rectangle(110, 140, 250, 26), MaxLength = 16, UseSystemPasswordChar = true };
      int y = 71;
      foreach (var t in new[] { "계정 이름", "비밀번호", "한 번 더" }) {
        f.Controls.Add(new Label { Text = t, Bounds = new Rectangle(18, y, 90, 22) });
        y += 36;
      }
      var ok = new Button { Text = "만들기", Bounds = new Rectangle(170, 180, 92, 30) };
      var no = new Button { Text = "취소", Bounds = new Rectangle(268, 180, 92, 30), DialogResult = DialogResult.Cancel };
      f.Controls.AddRange(new Control[] { a, b, c, ok, no });
      f.AcceptButton = ok;
      f.CancelButton = no;
      ok.Click += (o, e) => {
        Func<string, bool> good = x => System.Text.RegularExpressions.Regex.IsMatch(x, "^[A-Za-z0-9]{1,16}$");
        string m = null;
        if (!good(a.Text) || !good(b.Text))
          m = "영문자와 숫자만 1~16자로 입력해 주세요.";
        else if (b.Text != c.Text)
          m = "비밀번호가 서로 다릅니다.";
        if (m != null) {
          MessageBox.Show(f, m, f.Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
          return;
        }
        string res;
        if (!GmSql(a.Text, b.Text, out res)) {
          MessageBox.Show(f, "만들지 못했습니다.\n" + res, f.Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
          return;
        }
        MessageBox.Show(f, res == "1" ? "이미 있던 계정이라 GM 등급만 올렸습니다.\n비밀번호는 바뀌지 않았습니다." : "GM 계정을 만들었습니다.\n이 이름과 비밀번호로 접속하세요.",
                        f.Text);
        f.DialogResult = DialogResult.OK;
      };
      f.ShowDialog(this);
    }
  }
  bool GmSql(string u, string pw, out string res) {
    res = "";
    try {
      var i = runtime.MySqlCommand(false);
      using (var p = Process.Start(i)) {
        p.StandardInput.Write(
            "SET @u=UPPER('" + u + "'), @p=UPPER('" + pw +
            "'); SET @old=(SELECT COUNT(*) FROM account WHERE username=@u); INSERT INTO account (username, sha_pass_hash, email, joindate) SELECT @u, UPPER(SHA1(CONCAT(@u,':',@p))), '', NOW() FROM DUAL WHERE @old=0; SET @id=(SELECT id FROM account WHERE username=@u); INSERT IGNORE INTO realmcharacters (realmid, acctid, numchars) SELECT id, @id, 0 FROM realmlist; REPLACE INTO account_access (id, gmlevel, RealmID) VALUES (@id, 9, -1); SELECT @old;\n");
        p.StandardInput.Close();
        var o = p.StandardOutput.ReadToEnd().Trim();
        p.StandardError.ReadToEnd();
        p.WaitForExit();
        res = p.ExitCode == 0 ? o : "DB 요청을 처리하지 못했습니다. 연결과 권한을 확인하세요.";
        return p.ExitCode == 0 && (o == "0" || o == "1");
      }
    } catch (Exception x) {
      res = x.Message;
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
      InitialSetup=args.Contains("--setup");InitialUpdates=args.Contains("--updates");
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
        using(var welcome=new Welcome(Discovery.Root)){
          if(welcome.ShowDialog()!=DialogResult.OK)return;
          Discovery.Root=welcome.Selected;
          InitialWorld=welcome.SelectedWorld;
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
          using (var ev = EventWaitHandle.OpenExisting(owner + (InitialUpdates?"_updates":InitialSetup ? "_setup" : AutoStart ? "_start" : "_show"))) ev.Set();
        } catch (WaitHandleCannotBeOpenedException) {
          MessageBox.Show("이 서버의 통합 런처가 시작되고 있습니다.", "판다리아 통합 런처");
        }
        return;
      }
      Action<object> die = x => {
        try {
          File.WriteAllText(Path.Combine(Discovery.Root, "launcher_v31_error.txt"), DateTime.Now + "\r\n" + x, Encoding.UTF8);
        } catch {}
        MessageBox.Show("런처에 오류가 생겼습니다.\nlauncher_v30_error.txt 파일을 확인하세요.", "판다리아 통합 런처");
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
        using (updateRequest = new EventWaitHandle(false, EventResetMode.AutoReset, owner + "_updates"))
        using (var form = new Main()) Application.Run(form);
      } catch (Exception x) { die(x); }
    }
  }
  static class P {
    [STAThread]
    static void Main() { Main_(); }
  }
}
