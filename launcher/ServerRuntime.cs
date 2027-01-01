using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

// 포트 번호만으로 준비 여부를 판단하지 않는다. TCP 수신 PID와 실제 파일 경로가 모두 맞아야 한다.
static partial class TcpOwners {
  [DllImport("iphlpapi.dll", SetLastError = true)]
  static extern uint GetExtendedTcpTable(IntPtr table, ref int size, bool order, int family, int tableClass, int reserved);

  internal static Dictionary<int, HashSet<int>> Listeners() {
    var result = new Dictionary<int, HashSet<int>>();
    foreach (int family in new[] { 2, 23 }) {
      int size = 0;
      for (int attempt = 0; ; attempt++) {
        var table = size > 0 ? Marshal.AllocHGlobal(size) : IntPtr.Zero;
        try {
          uint code = GetExtendedTcpTable(table, ref size, false, family, 3, 0);
          if (code == 122 && attempt < 4) continue;
          if (family == 23 && code == 50) break;
          if (code != 0) throw new Win32Exception((int)code);
          if (table == IntPtr.Zero || size < 4) throw new InvalidDataException("TCP 표를 읽지 못했습니다.");
          // MIB_TCPROW_OWNER_PID / MIB_TCP6ROW_OWNER_PID
          int row = family == 2 ? 24 : 56, portAt = family == 2 ? 8 : 20, pidAt = row - 4;
          int count = Marshal.ReadInt32(table);
          if (count < 0 || count > (size - 4) / row) throw new InvalidDataException("TCP 표 크기 오류");
          for (int n = 0; n < count; n++) {
            int k = 4 + n * row;
            int port = (Marshal.ReadByte(table, k + portAt) << 8) | Marshal.ReadByte(table, k + portAt + 1);
            int pid = Marshal.ReadInt32(table, k + pidAt);
            HashSet<int> set;
            if (!result.TryGetValue(port, out set)) result.Add(port, set = new HashSet<int>());
            set.Add(pid);
          }
          break;
        } finally { if (table != IntPtr.Zero) Marshal.FreeHGlobal(table); }
      }
    }
    return result;
  }
}

enum ServiceState { Off, Starting, Ready, Conflict, Unknown }

sealed class Service {
  internal readonly string Name, PathName, WorkDir;
  internal int Port, Pid, Other;
  internal bool Duplicate;
  internal DateTime Since;
  internal ServiceState State;
  internal string Detail = "";
  internal bool Ready { get { return State == ServiceState.Ready; } }
  internal bool Off { get { return State == ServiceState.Off; } }
  internal bool Blocked { get { return State == ServiceState.Conflict || State == ServiceState.Unknown; } }

  internal Service(string name, string file, string directory, int port) {
    Name = name;
    PathName = file;
    WorkDir = directory;
    Port = port;
  }

  internal void Reset() {
    Duplicate = false;
    Pid = Other = 0;
    Since = DateTime.MinValue;
    State = ServiceState.Off;
    Detail = "";
  }
  internal void Check(Process p, string file, Dictionary<int, HashSet<int>> listeners) {
    if (!ServerFiles.SamePath(file, PathName) || Blocked || p.HasExited) return;
    DateTime t = p.StartTime;
    if (Pid == p.Id && Since == t) return;
    if (Pid != 0) {
      // An earlier sample can disappear while enumerating. Only call two
      // different live instances of the same image a duplicate.
      using (var earlier = Current()) {
        if (earlier == null) { Pid = p.Id; Since = t; return; }
        if (p.HasExited) return;
      }
      // 기존 MySQL.bat은 감시 프로세스도 같은 이름으로 만든다. 실제 포트를 연 인스턴스만 취급한다.
      HashSet<int> ids;
      if (Path.GetFileName(file).Equals("mysqld.exe", StringComparison.OrdinalIgnoreCase) &&
          listeners.TryGetValue(Port, out ids) && ids.Count == 1 && (ids.Contains(Pid) || ids.Contains(p.Id))) {
        if (ids.Contains(Pid)) return;
      } else {
        Fail("동시 실행 확인 (PID " + Pid + ", " + p.Id + "). 하나만 남기고 정상 종료하세요.", p.Id);
        Duplicate = true;
        return;
      }
    }
    Pid = p.Id;
    Since = t;
  }
  internal void Fail(string problem, int id) {
    Duplicate = false;
    Other = id;
    State = ServiceState.Conflict;
    Detail = problem;
  }
  internal void Match(Dictionary<int, HashSet<int>> listeners) {
    if (Blocked) return;
    HashSet<int> owners;
    if (listeners.TryGetValue(Port, out owners)) {
      if (Pid != 0 && owners.Count == 1 && owners.Contains(Pid)) {
        State = ServiceState.Ready;
        return;
      }
      int other = owners.FirstOrDefault(id => id != Pid);
      Fail(Port + "번 포트를 다른 프로세스가 사용 중입니다 (PID " + other + ").", other);
    } else State = Pid == 0 ? ServiceState.Off : ServiceState.Starting;
  }
  internal Process Current() {
    if (Pid <= 0 || Blocked) return null;
    Process p = null;
    try {
      p = Process.GetProcessById(Pid);
      if (!p.HasExited && p.StartTime == Since && ServerFiles.SamePath(p.MainModule.FileName, PathName)) return p;
    } catch (ArgumentException) {} catch (InvalidOperationException) {}
    if (p != null) p.Dispose();
    return null;
  }
  // GetProcessById만 사용하면 종료 직후 PID가 사라져 ExitCode를 잃을 수 있다.
  // 프로세스가 살아 있을 때 핸들을 보관하고, 감시가 끝나면 호출자가 Dispose한다.
  internal Process WatchExit() {
    Process p = null;
    try {
      p = Current();
      if (p != null && p.Handle != IntPtr.Zero && !p.HasExited && p.StartTime == Since) return p;
    } catch (InvalidOperationException) {} catch (Win32Exception) {}
    if (p != null) p.Dispose();
    return null;
  }
  internal static int? ReadExit(Process p) {
    try {
      if (p != null && p.HasExited) return p.ExitCode;
    } catch (InvalidOperationException) {} catch (Win32Exception) {}
    return null;
  }
  internal string Label {
    get {
      switch (State) {
        case ServiceState.Ready: return "온라인";
        case ServiceState.Starting: return "준비 중";
        case ServiceState.Conflict: return "충돌";
        case ServiceState.Unknown: return "확인 필요";
        default: return "꺼짐";
      }
    }
  }
}

sealed class ServerRuntime {
  internal const string PromptKey="PlayerBots.ShouldPromptLLM";
  internal bool WorldAsksAi {get{return Get(PromptKey)!="0";}}
  internal readonly string Root, Repack, Db, LogPath, WorldConf, AuthConf;
  internal readonly Service Sql, Auth, World;
  internal readonly Service[] All;
  internal string Problem, WorldProblem, ScanProblem;
  internal string[] DbInfo;
  internal Dictionary<string, string> Config = new Dictionary<string, string>();
  internal Dictionary<string, string> Login = new Dictionary<string, string>();
  internal string[] Info = new string[5];
  internal bool Ready { get { return All.All(x => x.Ready); } }
  internal bool Busy { get { return All.Any(x => x.Pid != 0); } }
  internal bool Conflict { get { return ScanProblem != null || All.Any(x => x.Blocked); } }
  internal string Issue {
    get {
      if (ScanProblem != null) return ScanProblem;
      var c = All.FirstOrDefault(x => x.Blocked);
      return c != null ? c.Name + " · " + c.Detail : Problem ?? WorldProblem;
    }
  }
  string Bin(string file) { return Path.Combine(Db, "mysql", "bin", file); }
  readonly int[] installPorts;
  internal ServerRuntime(string root) : this(root,false) {}
  // The unpublished, newly extracted copy needs only its own temporary local SQL
  // instance. Never repoint a configuration file, stop an existing service, or
  // grant this runtime permission to launch a second auth/world server.
  internal ServerRuntime(string root,bool installing) {
    if(installing){
      var listeners=new List<System.Net.Sockets.TcpListener>();
      try {
        for(int i=0;i<3;i++){
          var l=new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback,0);
          listeners.Add(l);l.Start();
        }
        installPorts=listeners.Select(l=>((System.Net.IPEndPoint)l.LocalEndpoint).Port).ToArray();
      } finally {foreach(var l in listeners)l.Stop();}
    }
    Root = root;
    Repack = Path.Combine(Root, "Repack");
    Db = Path.Combine(Root, "Database", "_Server");
    LogPath = Path.Combine(Root, "launcher_v30.log");
    WorldConf = Path.Combine(Repack, "worldserver.conf");
    AuthConf = Path.Combine(Repack, "authserver.conf");
    Sql = new Service("데이터베이스", Bin("mysqld.exe"), Db, 3306);
    Auth = new Service("로그인 서버", Path.Combine(Repack, "authserver.exe"), Repack, 3724);
    World = new Service("월드 서버", Path.Combine(Repack, ServerFiles.World), Repack, 8085);
    All = new[] { Sql, Auth, World };
    Reload(true);
  }
  internal string Get(string key) { return ServerFiles.Value(Config, key, "—"); }
  static int Port(string value, string name) {
    int p;
    if (!int.TryParse(value, out p) || p < 1 || p > 65535) throw new FormatException(name + " 포트 설정을 확인하세요.");
    return p;
  }
  internal static bool Local(string host) {
    return host == "127.0.0.1" || string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase);
  }
  static string[] Database(Dictionary<string, string> d, string key) {
    var parts = ServerFiles.Value(d, key, "").Split(';');
    if (parts.Length != 5 || !Local(parts[0].Trim()) ||
        !Regex.IsMatch(parts[2], @"^[a-zA-Z0-9_.-]+$") || !Regex.IsMatch(parts[4], @"^[a-zA-Z0-9_]+$"))
      throw new FormatException(key + "의 로컬 DB 연결 설정을 확인하세요.");
    Port(parts[1], key);
    return parts;
  }

  long worldStamp = -1, worldLength = -1;
  internal void Verify(bool force) {
    try {
      var f = new FileInfo(World.PathName);
      long time = f.Exists ? f.LastWriteTimeUtc.Ticks : 0;
      long len = f.Exists ? f.Length : 0;
      if (force || time != worldStamp || len != worldLength) {
        WorldProblem = ServerFiles.CheckWorld(Repack);
        worldStamp = time;
        worldLength = len;
      }
    } catch (Exception e) { WorldProblem = e.Message; }
  }
  internal void Reload(bool force) {
    Problem = null;
    DbInfo = null;
    try {
      foreach (var f in new[] { WorldConf, AuthConf, Sql.PathName, Auth.PathName, Bin("mysqladmin.exe"), Bin("mysql.exe") })
        if (!File.Exists(f)) throw new FileNotFoundException(Path.GetFileName(f) + " 파일이 없습니다. MOPPREMIUM 폴더를 확인하세요.");
      var world = ServerFiles.Settings(WorldConf);
      var login = ServerFiles.Settings(AuthConf);
      var db = Database(world, "LoginDatabaseInfo");
      int mysql = Port(db[1], "DB"), auth = Port(ServerFiles.Value(login, "RealmServerPort", "3724"), "로그인 서버");
      int port = Port(ServerFiles.Value(world, "WorldServerPort", "8085"), "월드 서버");
      var loginDb = Database(login, "LoginDatabaseInfo");
      if (Port(loginDb[1], "DB") != mysql || loginDb[4] != db[4])
        throw new FormatException("두 서버의 로그인 DB 설정이 다릅니다.");
      foreach (var key in new[] { "WorldDatabaseInfo", "CharacterDatabaseInfo", "ArchiveDatabaseInfo" })
        if (world.ContainsKey(key) && Port(Database(world, key)[1], key) != mysql)
          throw new FormatException(key + "의 DB 포트가 다릅니다.");
      if (mysql == auth || auth == port || port == mysql) throw new FormatException("DB, 로그인, 월드의 포트가 서로 겹칩니다.");
      if (!Directory.Exists(Path.Combine(Db, "mysql", "data", "mysql")))
        throw new DirectoryNotFoundException("Database 폴더에 MySQL 서버 데이터가 없습니다.");
      Config = world;
      Login = login;
      if(installPorts!=null){
        mysql=installPorts[0];auth=installPorts[1];port=installPorts[2];
        db[1]=mysql.ToString(System.Globalization.CultureInfo.InvariantCulture);
      }
      DbInfo = db;
      Sql.Port = mysql;
      Auth.Port = auth;
      World.Port = port;
      string t = Get("GameType"), ai = Get("PlayerBots.AI.Enabled");
      Info[0] = t == "1" ? "전쟁 (PvP)" : t == "0" || t == "4" ? "일반 (PvE)" : t == "6" ? "역할 수행" : t == "8" ? "역할 수행 전쟁" : t == "16" ? "자유 전투" : t;
      Info[1] = Get("MaxPlayerLevel") + " 레벨";
      Info[2] = Get("Rate.XP.Kill") + "배";
      int botSwitch;
      Info[3] = !int.TryParse(Get("PlayerBots.PlayerbotAmount"),out botSwitch)||botSwitch<0?"확인 불가":
        botSwitch==0||Get("PlayerBots.PlayerbotEnableWorld")=="0"?"꺼짐":"인원 조정";
      Info[4] = ai=="1"?"켜짐":ai=="0"?"꺼짐":"확인 불가";
    } catch (Exception e) { Problem = e.Message; for(int i=0;i<Info.Length;i++)Info[i]="확인 불가"; }
    Verify(force);
  }

  readonly object pollLock = new object();
  internal void Poll() {
    // Startup checks and the background checks can share this instance.
    // Never interleave their enumerations or expose a reset during a scan.
    lock (pollLock) Scan();
  }
  void Scan() {
    var samples = All.Select(s => new Service(s.Name, s.PathName, s.WorkDir, s.Port)).ToArray();
    try {
      var ports = TcpOwners.Listeners();
      foreach (var p in Process.GetProcesses()) {
        using (p) {
          try {
            var name = p.ProcessName;
            bool world = name.StartsWith("worldserver", StringComparison.OrdinalIgnoreCase);
            Service s = world ? samples[2] :
              name.Equals("authserver", StringComparison.OrdinalIgnoreCase) ? samples[1] :
              name.Equals("mysqld", StringComparison.OrdinalIgnoreCase) ? samples[0] : null;
            if (s == null) continue;
            if (p.HasExited) continue;
            var file = p.MainModule.FileName;
            if (world && ServerFiles.SamePath(Path.GetDirectoryName(file), Repack) && !ServerFiles.SamePath(file, World.PathName)) {
              s.Fail(Path.GetFileName(file) + " 실행 중입니다. 기존 월드를 먼저 정상 종료하세요.", p.Id);
            } else s.Check(p, file, ports);
          } catch (InvalidOperationException) {} catch (Win32Exception) {}
        }
      }
      foreach (var x in samples) x.Match(ports);
      for (int i = 0; i < All.Length; i++) {
        var dest = All[i];
        var src = samples[i];
        dest.Pid = src.Pid; dest.Other = src.Other; dest.Since = src.Since;
        dest.Detail = src.Detail; dest.Duplicate = src.Duplicate; dest.State = src.State;
      }
      ScanProblem = null;
    } catch (Exception e) {
      ScanProblem = "포트 확인 실패 · " + e.Message;
      foreach (var x in All) { x.Reset(); x.State = ServiceState.Unknown; }
    }
  }

  internal void Log(string message) {
    try {
      if (File.Exists(LogPath) && new FileInfo(LogPath).Length > 1024 * 1024) {
        File.Copy(LogPath, LogPath + ".old", true);
        File.WriteAllText(LogPath, "", Encoding.UTF8);
      }
      File.AppendAllText(LogPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + message + Environment.NewLine, Encoding.UTF8);
    } catch (IOException) {} catch (UnauthorizedAccessException) {}
  }

  // 종료 코드가 0이어도 월드의 충돌 처리기가 덤프를 남기는 경우가 있다.
  internal string CrashSince(DateTime startedUtc) {
    var folder = Path.Combine(Repack, "Crashes");
    if (!Directory.Exists(folder)) return null;
    return new DirectoryInfo(folder).EnumerateFiles("*" + ServerFiles.World + "_*")
      .Where(f => (f.Extension.Equals(".dmp", StringComparison.OrdinalIgnoreCase) || f.Extension.Equals(".txt", StringComparison.OrdinalIgnoreCase) ||
                   f.Name.EndsWith(".server.log", StringComparison.OrdinalIgnoreCase))
                  && f.LastWriteTimeUtc >= startedUtc).OrderByDescending(f => f.LastWriteTimeUtc).Select(f => f.Name).FirstOrDefault();
  }
  internal static bool HasEnding(string path, DateTime startUtc, string marker) {
    if (!File.Exists(path) || File.GetLastWriteTimeUtc(path) < startUtc.AddSeconds(-2)) return false;
    using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) {
      if (fs.Length > 8192) fs.Seek(-8192, SeekOrigin.End);
      using (var r = new StreamReader(fs, Encoding.UTF8, true)) return r.ReadToEnd().IndexOf(marker,StringComparison.OrdinalIgnoreCase) >= 0;
    }
  }
  internal string ExitLog { get { return Path.Combine(Root,"launcher_world_exit.log"); } }
  internal string WorldExitProblem(DateTime startUtc, int? code) {
    string crash = null, problem = null;
    string path = Path.Combine(Repack,"Server.log");
    bool halted = false;
    try {
      crash = CrashSince(startUtc);
      halted = HasEnding(path,startUtc,"Halting process...");
      if (crash == null && HasEnding(path, startUtc, "Unit::RemoveFromWorld") &&
          HasEnding(path, startUtc, "when removed from world"))
        problem = "월드 종료 중 소환수 정리 오류를 감지했습니다. 최근 월드 종료 기록을 확인하세요.";
      else if (crash != null) {
        Log("월드 충돌 기록  Repack\\Crashes\\" + crash);
        problem = "월드 서버 충돌이 감지됐습니다. 서버 로그에서 최근 월드 종료 기록을 확인하세요.";
      } else if (!code.HasValue)
        problem = "월드 프로세스 종료 코드를 확인하지 못했습니다. 최근 월드 종료 기록을 확인하세요.";
      else if (code.Value==unchecked((int)0xC000013A))
        problem="월드 종료 중단 (0xC000013A) · 콘솔 종료 신호 감지. 종료 중 창을 닫지 마세요.";
      else if (code.Value != 0)
        problem = "월드 비정상 종료 (0x" + code.Value.ToString("X8") + ") · 서버 로그에서 종료 기록을 확인하세요.";
      else if (!halted) problem = "월드 종료 완료 기록을 찾지 못했습니다. 서버 로그를 확인하세요.";
    } catch (Exception ex) { problem = "월드 종료 기록을 확인하지 못했습니다. " + ex.Message; }
    // 다음 기동 때 Server.log가 초기화되므로 확인에 필요한 최소한의 정보만 남긴다.
    try {
      var report = new StringBuilder();
      report.AppendLine(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "    " + (problem ?? "월드 정상 종료 기록 확인"));
      report.AppendLine("시작    " + startUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss") + "    ·    파일    " + ServerFiles.World);
      report.AppendLine("종료 코드    " + (code.HasValue ? code.Value.ToString() : "확인 불가") + "    ·    종료 완료 기록    " + (halted ? "있음" : "없음"));
      if (code.HasValue && code.Value != 0) report.AppendLine("종료 상태    0x" + code.Value.ToString("X8"));
      if (code==unchecked((int)0xC000013A))
        report.AppendLine("Windows STATUS_CONTROL_C_EXIT · Ctrl+C 계열 종료 신호입니다. 신호의 출처나 봇 관련 여부는 이 코드만으로 확인할 수 없습니다.");
      if (crash != null) report.AppendLine("충돌 파일    Repack\\Crashes\\" + crash);
      if (problem != null && File.Exists(path) && File.GetLastWriteTimeUtc(path) >= startUtc.AddSeconds(-2)) {
        using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) {
          if (f.Length > 16384) f.Seek(-16384, SeekOrigin.End);
          using (var input = new StreamReader(f,Encoding.UTF8,true)) {
            string line;
            while ((line = input.ReadLine()) != null)
              if (Regex.IsMatch(line, @"^Unit \d+ is in controlled list of \d+ when removed from world$|^In fun[c]?tion: Unit::RemoveFromWorld$"))
                report.AppendLine(line);
          }
        }
      }
      if (File.Exists(ExitLog) && new FileInfo(ExitLog).Length > 262144) {
        File.Copy(ExitLog, ExitLog + ".old", true);
        File.WriteAllText(ExitLog, "", Encoding.UTF8);
      }
      File.AppendAllText(ExitLog,report.ToString()+Environment.NewLine,Encoding.UTF8);
    } catch (Exception ex) { Log("월드 종료 기록 저장 실패  " + ex.Message); }
    return problem;
  }
  // Only the disposable copy of the verified archive can take this path.
  // Neither the cold snapshot nor an existing DB is opened with this option.
  internal bool BatchInstall(string publishRoot,bool coldBackup){
    if(installPorts==null||!coldBackup||string.IsNullOrEmpty(publishRoot)||!ServerFiles.IsStageName(Root))return false;
    string parent=Path.GetDirectoryName(Root);
    return !string.IsNullOrEmpty(parent)&&ServerFiles.SamePath(Path.Combine(parent,"MOPPREMIUM"),publishRoot)&&
      !Directory.Exists(publishRoot)&&!File.Exists(publishRoot);
  }
  internal string SqlArguments(string publishRoot,bool coldBackup) {
    return @"--no-defaults --no-monitor --standalone --basedir=.\mysql --datadir=.\mysql\data --log-error=launcher-mysql.err --bind-address=127.0.0.1 --mysqlx=OFF --port=" + Sql.Port+
      (BatchInstall(publishRoot,coldBackup)?" --sync-binlog=64":"");
  }
  internal Process Start(Service service) {return StartInstance(service,null,false);}
  internal Process StartPatchSql(string publishRoot,bool coldBackup){
    return StartInstance(Sql,publishRoot,coldBackup);
  }
  Process StartInstance(Service service,string publishRoot,bool coldBackup) {
    if(installPorts!=null && service!=Sql)throw new InvalidOperationException("설치 중에는 게임 서버를 시작할 수 없습니다.");
    ServerFiles.RequireBase(Root,false);
    Poll();
    if (Issue != null) throw new InvalidOperationException(Issue);
    if (!service.Off) throw new InvalidOperationException(service.Name + " 실행 상태가 변경되었습니다. 다시 확인하세요.");
    if (service != Sql && !Sql.Ready || service == World && !Auth.Ready)
      throw new InvalidOperationException("선행 서버가 아직 준비되지 않았습니다.");
    // MySQL.bat과 같은 폴더에서 같은 휴대용 서버만 시작한다. 전역 my.ini와 다른 DB 인스턴스를 사용하지 않는다.
    // 8.0.30의 Windows 감시 프로세스는 공백/한글 경로를 잘라 자식에게 잘못된 basedir을 넘길 수 있다.
    var args = service == Sql ? SqlArguments(publishRoot,coldBackup) : "";
    var psi = new ProcessStartInfo(service.PathName, args) {
      WorkingDirectory = service.WorkDir, UseShellExecute = service != Sql, CreateNoWindow = service == Sql, WindowStyle = service==World&&WorldAsksAi?ProcessWindowStyle.Normal:ProcessWindowStyle.Minimized
    };
    Process p;
    if (service == World) {
      // 최종 확인부터 프로세스 생성까지 파일이 바뀌지 않게 한다.
      using (var stream = new FileStream(service.PathName, FileMode.Open, FileAccess.Read, FileShare.Read)) {
        if (ServerFiles.Hash(stream) != ServerFiles.PatchedHash)
          throw new InvalidDataException(ServerFiles.World + "의 SHA-256이 다릅니다. 실행을 중단합니다.");
        // Every launcher path, including maintenance and test starts, must
        // prepare the character DB against the same validated executable.
        MiniBarView.BeforeWorld(this);
        TransientParties.Prepare(this);
        Poll();
        if(Issue!=null||!World.Off||!Sql.Ready||!Auth.Ready)
          throw new InvalidOperationException("임시 봇 파티 점검 중 서버 상태가 바뀌어 월드 시작을 중단했습니다.");
        p = Process.Start(psi);
      }
    } else p = Process.Start(psi);
    if (p == null) throw new InvalidOperationException(service.Name + " 프로세스를 시작하지 못했습니다.");
    Log("시작  " + Path.GetFileName(service.PathName) + "  PID " + p.Id + "  TCP " + service.Port);
    return p;
  }

  internal ProcessStartInfo MySqlCommand(bool shutdown) {
    Poll();
    if (!Sql.Ready || DbInfo == null || !Local(DbInfo[0].Trim()) || Port(DbInfo[1], "DB") != Sql.Port)
      throw new InvalidOperationException("이 런처의 로컬 MySQL 연결을 확인하지 못했습니다.");
    string args = "--no-defaults --protocol=tcp -h 127.0.0.1 -P " + Sql.Port + " -u " + DbInfo[2] +
      (shutdown ? " --connect-timeout=5 shutdown" : " --connect-timeout=5 --default-character-set=utf8mb4 -N " + DbInfo[4]);
    var i = new ProcessStartInfo(Bin(shutdown ? "mysqladmin.exe" : "mysql.exe"), args) {
      UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Db,
      RedirectStandardInput = !shutdown, RedirectStandardOutput = !shutdown, RedirectStandardError = true
    };
    i.EnvironmentVariables["MYSQL_PWD"] = DbInfo[3];
    return i;
  }
}
