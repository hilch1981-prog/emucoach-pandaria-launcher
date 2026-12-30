using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

enum BotRole { Unknown,Field,Duel,City,Other }
class Ent {
  public BotRole Role;
  public ulong Guid;
  public string Name;
  public bool Bot, InWorld;
  public int Level, Race, Cls, Team, Map, Zone;
  public float X, Y, Z, O;
}
class Snap {
  public List<Ent> All = new List<Ent>();
  public DateTime At = DateTime.UtcNow;
  public string State;
  public bool Ok,Checking,Off,Unverified;
  public int WorldPid;
  internal readonly long Started=Stopwatch.GetTimestamp();
  public bool Stale(DateTime now) {return Ok&&(now<At||(now-At).TotalSeconds>6);}
  // Players in transit stay connected. The same flag excludes bots on the map and dashboard.
  public int Players { get { return All.Count(e=>!e.Bot); } }
}

// 켜져 있는 월드 서버의 메모리에서 접속자 목록을 읽기만 한다. 쓰는 권한은 요청하지 않는다.
// 고정된 8.1 레이아웃을 쓰는 빌드만 ServerFiles에서 이름과 전체 해시로 확인한다.
class Reader : IDisposable {
  const long List = 0x2058d58;
  [DllImport("kernel32", SetLastError = true)]
  static extern IntPtr OpenProcess(uint a, bool i, int pid);
  [DllImport("kernel32")]
  static extern bool CloseHandle(IntPtr h);
  [DllImport("kernel32", SetLastError = true)]
  static extern bool ReadProcessMemory(IntPtr h, IntPtr a, byte[] b, IntPtr n, out IntPtr r);
  readonly string repack;
  readonly Thread th;
  volatile bool stop;
  volatile Snap last = new Snap { Checking=true,State = "월드 서버를 찾는 중입니다." };
  IntPtr h = IntPtr.Zero;
  int pid;
  long bas;
  string bad;
  public Snap Last {
    get { return last; }
  }
  readonly int expectedPid;
  // Only the hash-pinned 8.1 patched world has these verified MSVC type tables.
  // Resolve the current objective, never infer a role from map, name or level.
  // The independent high-frequency map reader needs no role information.
  bool classify;
  static readonly HashSet<long> combatAI=new HashSet<long>{
    0x1AC8728,0x1AC87F0,0x1AC88B8,0x1AC8980,0x1AC8A50,0x1AC8B18,0x1AC8BE0,
    0x1AC8CA8,0x1AC8D98,0x1AC8E60,0x1AC8F28,0x1AC8FF0,0x1AC90C0,0x1AC9188,
    0x1AC9250,0x1AC9320,0x1AC93E8,0x1AC94B0,0x1AC9580,0x1AC9648,0x1AC9710,
    0x1AC97D8,0x1AC98A8,0x1AC9970,0x1AC9A38,0x1AC9B08,0x1AC9BD0,0x1AC9C98,
    0x1AC9D68,0x1AC9E30,0x1AC9EF8,0x1AC9FC8,0x1ACA090,0x1ACA158,0x1ACA220,
    0x1ACA2F0,0x1ACA3B8,0x1ACA480,0x1AD45D8};
  static readonly HashSet<long> extraObjectives=new HashSet<long>{
    0x1AD46A0,0x1ADA160,0x1ADA380,0x1ADA510,0x1ADA6B0,0x1ADA860,0x1ADAA10,
    0x1ADABD0,0x1ADADA0,0x1ADAF30,0x1ADFA08,0x1ADFB98,0x1ADFD38,0x1ADFF28,
    0x1AE00E8,0x1AE0380,0x1AE0BF8,0x1AE0F80,0x1AE13C0,0x1AE1588,0x1AE1728,
    0x1AE1988,0x1AE1BD8,0x1AE1EA8,0x1AE2048,0x1AE2220,0x1AE2468,0x1AE2650,
    0x1AE2828,0x1AE29C8,0x1AE2B50,0x1AE2CE0};
  readonly byte[] roleData=new byte[16];
  BotRole CurrentRole(long owner,long ai){
    if(!classify||!R(ai,roleData,16)||!combatAI.Contains(L(roleData,0)-bas)||L(roleData,8)!=owner||
       !R(ai+0x130,roleData,8))return BotRole.Unknown;
    long job=L(roleData,0);
    if(!R(job,roleData,8))return BotRole.Unknown;
    long kind=L(roleData,0)-bas;
    BotRole role;
    switch(kind){
      case 0x1ADB460:case 0x1ADF860:role=BotRole.Field;break; // Farmer, RotatingFarmer
      case 0x1ADB2D8:role=BotRole.Duel;break;
      case 0x1ADB148:role=BotRole.City;break;
      default:role=extraObjectives.Contains(kind)?BotRole.Other:BotRole.Unknown;break;
    }
    // Changing an objective during a read should not invalidate the whole roster.
    return R(ai+0x130,roleData,8)&&L(roleData,0)==job&&R(owner+0x44C0,roleData,8)&&L(roleData,0)==ai?role:BotRole.Unknown;
  }
  public Reader(string r,int worldPid=0) {
    repack = r;
    expectedPid = worldPid;
    th = new Thread(Loop) { IsBackground = true };
    th.Start();
  }
  public void Dispose() { stop = true; }
  void Loop() {
    while (!stop) {
      try {
        Step();
      } catch (Exception x) {
        Set("읽는 중 문제가 생겨 다시 시도합니다: " + x.Message);
        Drop();
      }
      Thread.Sleep(h == IntPtr.Zero ? 1500 : expectedPid==0 ? 250 : 2000);
    }
    Drop();
  }
  void Set(string s,bool off=false,bool checking=false) { last = new Snap { State=s,Off=off,Checking=checking }; }
  void Drop() {
    if (h != IntPtr.Zero) CloseHandle(h);
    h = IntPtr.Zero;
    pid = 0;
  }
  int fails;
  void Step() {
    if (h == IntPtr.Zero) {
      if (!Attach()) return;
    }
    for (int k = 0; k < 6; k++) {
      Snap s;
      int r = Read(out s);
      if (r == 1) {
        fails = 0;
        last = s;
        return;
      }
      if (r == 2) {
        fails = 0;
        Set("서버가 월드를 불러오는 중입니다.",false,true);
        if (Gone()) Drop();
        return;
      }
      Thread.Sleep(6);
    }
    if (Gone()) {
      Drop();
      Set("월드 서버가 꺼져 있습니다. 서버를 켜면 위치가 표시됩니다.",true);
    } else if (++fails > 8) {
      Set("서버가 바빠 위치를 읽지 못했습니다. 계속 다시 시도합니다.");
    } // 그 전까지는 마지막으로 맞게 읽은 화면을 유지한다
  }
  bool Gone() {
    try {
      using (var p = Process.GetProcessById(pid)) return p.HasExited;
    } catch { return true; }
  }
  bool Attach() {
    string f = null;
    bool inaccessible=false;
    foreach (var p in Process.GetProcesses()) {
      try {
        if (f == null && (expectedPid==0 || p.Id==expectedPid) && (p.ProcessName.Equals(Path.GetFileNameWithoutExtension(ServerFiles.World), StringComparison.OrdinalIgnoreCase) ||
                          p.ProcessName.Equals("worldserver", StringComparison.OrdinalIgnoreCase)) &&
            ServerFiles.SamePath(Path.GetDirectoryName(p.MainModule.FileName), repack)) {
          f = p.MainModule.FileName;
          pid = p.Id;
          bas = p.MainModule.BaseAddress.ToInt64();
        }
      } catch {
        try {if(p.ProcessName.StartsWith("worldserver",StringComparison.OrdinalIgnoreCase))inaccessible=true;}catch{}
      } finally { p.Dispose(); }
    }
    if (f == null) {
      bad = null;
      if(inaccessible){Set("월드 서버 상태를 확인할 수 없습니다.");return false;}
      Set("월드 서버가 꺼져 있습니다. 서버를 켜면 위치가 표시됩니다.",true);
      return false;
    }
    var key = f + File.GetLastWriteTimeUtc(f).Ticks;
    if (bad == key) { Set("지원하지 않는 월드 실행 파일입니다."); return false; }
    string hash=ServerFiles.Hash(f);
    classify=expectedPid!=0&&hash==ServerFiles.PatchedHash;
    if (!ServerFiles.KnownMapBuild(f, hash)) {
      bad = key;
      Set("지원하는 8.1 실행 파일이 아닙니다. 월드 서버 확인값을 점검하세요.");
      return false;
    }
    bad = null;
    h = OpenProcess(0x1010, false, pid);
    if (h == IntPtr.Zero) {
      Set("월드 서버를 읽을 권한이 없습니다. 런처를 관리자 권한으로 실행해 주세요.");
      return false;
    }
    return true;
  }
  bool R(long a, byte[] b, int n) {
    IntPtr g;
    return a > 0x10000 && ReadProcessMemory(h, new IntPtr(a), b, new IntPtr(n), out g) && g.ToInt64() == n;
  }
  readonly byte[] q = new byte[16], node = new byte[32], pb = new byte[0x90], nm = new byte[32], zb = new byte[4], tb = new byte[4], ab = new byte[8], vb = new byte[0xE0],
                  sb = new byte[64];
  static long L(byte[] b, int o) { return BitConverter.ToInt64(b, o); }
  static int I(byte[] b, int o) { return BitConverter.ToInt32(b, o); }
  static float F(byte[] b, int o) { return BitConverter.ToSingle(b, o); }
  // 1 성공, 2 아직 준비 안 됨, 0 읽는 사이에 목록이 바뀜(다시 읽어야 함)
  int Read(out Snap s) {
    s = new Snap { Ok = true, WorldPid = pid };
    if (!R(bas + List, q, 16)) return 0;
    long head = L(q, 0), n = L(q, 8);
    if (head == 0) return 2;
    if (n < 0 || n > 20000) return 0;
    if (!R(head, node, 16)) return 0;
    long cur = L(node, 0), prev = head;
    var seen = new HashSet<ulong>();
    for (long i = 0; cur != head; i++) {
      if (i >= n || !R(cur, node, 32) || L(node, 8) != prev) return 0;
      ulong key = (ulong)L(node, 16);
      long pl = L(node, 24), next = L(node, 0);
      if (pl == 0 || !seen.Add(key)) return 0;
      var e = One(pl, key);
      if (e == null) return 0;
      s.All.Add(e);
      prev = cur;
      cur = next;
    }
    if (s.All.Count != n || !R(bas + List, q, 16) || L(q, 0) != head || L(q, 8) != n) return 0;
    s.At = DateTime.UtcNow;
    return 1;
  }
  Ent One(long p, ulong key) {
    if (!R(p + 0x40, pb, 0x90) || I(pb, 0x0c) != 4) return null;
    long v = L(pb, 0x18);
    if (!R(v, vb, 0xE0) || (ulong)L(vb, 0) != key) return null;
    if (!R(p + 0x2b0, nm, 32) || !R(p + 0x33a8, tb, 4) || !R(p + 0x3e5c, zb, 4) || !R(p + 0x44c0, ab, 8)) return null;
    long len = L(nm, 16), cap = L(nm, 24);
    if (len < 0 || len > 48 || cap < len) return null;
    string name;
    if (cap < 16)
      name = Encoding.UTF8.GetString(nm, 0, (int)len);
    else {
      if (!R(L(nm, 0), sb, (int)len)) return null;
      name = Encoding.UTF8.GetString(sb, 0, (int)len);
    }
    var e = new Ent { Guid = key,        Name = name,      InWorld = pb[0x35] != 0, X = F(pb, 0x70), Y = F(pb, 0x74), Z = F(pb, 0x78), O = F(pb, 0x7c),
                      Map = I(pb, 0x80), Level = vb[0xdc], Race = vb[0x78],         Cls = vb[0x79],  Team = I(tb, 0), Zone = I(zb, 0), Bot = L(ab, 0) != 0 };
    if(e.Bot&&classify)e.Role=CurrentRole(p,L(ab,0));
    if (!(Math.Abs(e.X) < 17067 && Math.Abs(e.Y) < 17067) || (e.X == 0 && e.Y == 0)) e.InWorld = false;
    return e;
  }
}

static class Names {
  static readonly Dictionary<int, KeyValuePair<int, string>> area = new Dictionary<int, KeyValuePair<int, string>>();
  public static readonly Dictionary<int, string> Map = new Dictionary<int, string>();
  static Names() {
    using (var r = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("names.txt"), Encoding.UTF8)) for (string l; (l = r.ReadLine()) != null;) {
      var c = l.Split('\t');
      if (c[0] == "A")
        area[int.Parse(c[1])] = new KeyValuePair<int, string>(int.Parse(c[2]), c[3]);
      else
        Map[int.Parse(c[1])] = c[2];
    }
  }
  internal static bool HasArea(int id){return area.ContainsKey(id);}
  public static string Area(int id) {
    KeyValuePair<int, string> v;
    return area.TryGetValue(id, out v) && v.Value != "" ? v.Value : id == 0 ? "알 수 없는 곳" : "지역 " + id;
  }
  public static int Root(int id) {
    KeyValuePair<int, string> v;
    for (int i = 0; i < 6 && area.TryGetValue(id, out v) && v.Key != 0; i++) id = v.Key;
    return id;
  }
  public static string MapName(int id) {
    string s;
    return Map.TryGetValue(id, out s) && s != "" ? s : "맵 " + id;
  }
  public static string Race(int r) {
    switch (r) {
    case 1:
      return "인간";
    case 2:
      return "오크";
    case 3:
      return "드워프";
    case 4:
      return "나이트 엘프";
    case 5:
      return "언데드";
    case 6:
      return "타우렌";
    case 7:
      return "노움";
    case 8:
      return "트롤";
    case 9:
      return "고블린";
    case 10:
      return "블러드 엘프";
    case 11:
      return "드레나이";
    case 22:
      return "늑대인간";
    case 24:
    case 25:
    case 26:
      return "판다렌";
    }
    return "종족 " + r;
  }
  static readonly string[] cls = { "", "전사", "성기사", "사냥꾼", "도적", "사제", "죽음의 기사", "주술사", "마법사", "흑마법사", "수도사", "드루이드" };
  public static string Cls(int c) { return c > 0 && c < cls.Length ? cls[c] : "직업 " + c; }
}

// 서버의 Repack\maps\*.map 파일로 지형 배경과 지역 경계를 그린다. 서버가 쓰는 좌표와 같은 격자라 위치가 어긋나지 않는다.
class ZoneBox {
  public int Id, N;
  public long Sx, Sy;
  public int X0 = 9999, X1 = -1, Y0 = 9999, Y1 = -1;
}
class Geo {
  public const float G = 533.33333f;
  public const int Lo = 32, Hi = 128;
  const string Ver = "v2";
  public readonly int Map;
  public ushort[] Cell;
  public Bitmap Base;
  public int Gx0, Gx1, Gy0, Gy1;
  public volatile int Pct;
  public volatile bool Ready;
  public bool Empty;
  public readonly Dictionary<int, ZoneBox> Zones = new Dictionary<int, ZoneBox>();
  readonly string dir, cache;
  readonly Action changed;
  readonly Dictionary<int, Bitmap> hi = new Dictionary<int, Bitmap>();
  readonly LinkedList<int> order = new LinkedList<int>();
  readonly Queue<int> want = new Queue<int>();
  readonly HashSet<int> asked = new HashSet<int>();
  readonly AutoResetEvent wake = new AutoResetEvent(false);
  volatile bool stop;
  public Geo(string mapsDir, string cacheDir, int map, Action ch) {
    dir = mapsDir;
    cache = cacheDir;
    Map = map;
    changed = ch;
    new Thread(Work) { IsBackground = true, Priority = ThreadPriority.BelowNormal }.Start();
  }
  public void Close() {
    lock(hi){if(stop)return;stop=true;wake.Set();}
  }
  string F(int gx, int gy) { return Path.Combine(dir, string.Format("{0:0000}_{1:00}_{2:00}.map", Map, gx, gy)); }
  void Work(){
    try{Tiles();}
    finally{
      lock(hi){
        if(Base!=null){Base.Dispose();Base=null;}
        foreach(var tile in hi.Values)if(tile!=null)tile.Dispose();
        hi.Clear();wake.Dispose();
      }
    }
  }
  void Tiles() {
    try {
      Load();
      if(Base!=null&&!stop&&!SystemInformation.HighContrast){
        var raw=Base;
        Base=MapWin.Coloured(raw);raw.Dispose();
      }
    } catch { Empty = true; }
    Ready = true;
    changed();
    while (!stop) {
      int k = -1;
      lock (hi) if (want.Count > 0) k = want.Dequeue();
      if (k < 0) {
        wake.WaitOne(500);
        continue;
      }
      Bitmap b = null;
      try {
        b = Tile(k >> 8, k & 255, Hi, null);
        if(b!=null&&!SystemInformation.HighContrast){
          var raw=b;b=MapWin.Coloured(raw);raw.Dispose();
        }
      } catch {}
      lock (hi) {
        hi[k] = b;
        order.AddLast(k);
        while (order.Count > 420) {
          int o = order.First.Value;
          order.RemoveFirst();
          Bitmap x;
          if (hi.TryGetValue(o, out x)) {
            hi.Remove(o);
            if (x != null) x.Dispose();
          }
          asked.Remove(o);
        }
      }
      changed();
    }
  }
  // 가까이 볼 때 쓰는 자세한 조각. 호출하는 쪽은 lock 안에서 그린다.
  public object Lock {
    get { return hi; }
  }
  public Bitmap Get(int gx, int gy) {
    int k = gx << 8 | gy;
    Bitmap b;
    if (hi.TryGetValue(k, out b)) return b;
    if (asked.Add(k)) {
      want.Enqueue(k);
      wake.Set();
    }
    return null;
  }
  public void Forget() {
    lock (hi) {
      foreach (var k in want) asked.Remove(k);
      want.Clear();
    }
  }
  void Load() {
    var fs = new List<int[]>();
    long sum = 0;
    foreach (var f in new DirectoryInfo(dir).GetFiles(string.Format("{0:0000}_*.map", Map))) {
      var c = Path.GetFileNameWithoutExtension(f.Name).Split('_');
      int a, b;
      if (c.Length != 3 || !int.TryParse(c[1], out a) || !int.TryParse(c[2], out b) || a > 63 || b > 63 || a < 0 || b < 0) continue;
      sum += f.Length + a * 64 + b;
      if (f.Length > 200) fs.Add(new[] { a, b });
    }
    if (fs.Count == 0) {
      Empty = true;
      return;
    }
    Gx0 = fs.Min(v => v[0]);
    Gx1 = fs.Max(v => v[0]);
    Gy0 = fs.Min(v => v[1]);
    Gy1 = fs.Max(v => v[1]);
    int w = (Gy1 - Gy0 + 1) * Lo, h = (Gx1 - Gx0 + 1) * Lo;
    string png = Path.Combine(cache, Map + ".png"), bin = Path.Combine(cache, Map + ".bin"), sig = Ver + " " + fs.Count + " " + sum;
    try {
      if (File.Exists(png) && File.Exists(bin)) using (var z = new BinaryReader(new GZipStream(File.OpenRead(bin), CompressionMode.Decompress))) if (z.ReadString() == sig) {
          var by = z.ReadBytes(1024 * 1024 * 2);
          if (by.Length == 1024 * 1024 * 2) {
            Cell = new ushort[1024 * 1024];
            Buffer.BlockCopy(by, 0, Cell, 0, by.Length);
            using (var ms = new MemoryStream(File.ReadAllBytes(png))) using (var t = new Bitmap(ms)) if (t.Width == w && t.Height == h) {
              Base = new Bitmap(t);
              Boxes();
              return;
            }
          }
        }
    } catch {}
    Cell = new ushort[1024 * 1024];
    var big = new Bitmap(w, h, PixelFormat.Format24bppRgb);
    using (var g = Graphics.FromImage(big)) {
      g.Clear(Sea);
      g.InterpolationMode = InterpolationMode.NearestNeighbor;
      g.PixelOffsetMode = PixelOffsetMode.Half;
      for (int i = 0; i < fs.Count && !stop; i++) {
        try {
          using (var t = Tile(fs[i][0], fs[i][1], Lo, Cell)) if (t != null) g.DrawImage(t, (fs[i][1] - Gy0) * Lo, (fs[i][0] - Gx0) * Lo, Lo, Lo);
        } catch {}
        int p = i * 100 / fs.Count;
        if (p != Pct) {
          Pct = p;
          changed();
        }
      }
    }
    if (stop){big.Dispose();return;}
    Borders(big, Lo, Gx0, Gy0);
    Base = big;
    Boxes();
    try {
      Directory.CreateDirectory(cache);
      big.Save(png, ImageFormat.Png);
      using (var z = new BinaryWriter(new GZipStream(File.Create(bin), CompressionMode.Compress))) {
        z.Write(sig);
        var by = new byte[1024 * 1024 * 2];
        Buffer.BlockCopy(Cell, 0, by, 0, by.Length);
        z.Write(by);
      }
    } catch {}
  }
  void Boxes() {
    for (int i = 0; i < Cell.Length; i++) {
      int c = Cell[i];
      if ((c & 0x8000) == 0) continue;
      int id = Names.Root(c & 0x7fff);
      if (id == 0) continue;
      ZoneBox b;
      if (!Zones.TryGetValue(id, out b)) Zones[id] = b = new ZoneBox { Id = id };
      int x = i >> 10, y = i & 1023;
      b.N++;
      b.Sx += x;
      b.Sy += y;
      if (x < b.X0) b.X0 = x;
      if (x > b.X1) b.X1 = x;
      if (y < b.Y0) b.Y0 = y;
      if (y > b.Y1) b.Y1 = y;
    }
  }
  public int AreaAt(float x, float y) {
    if (Cell == null) return 0;
    int a = (int)(16 * (32 - x / G)), b = (int)(16 * (32 - y / G));
    return a < 0 || b < 0 || a > 1023 || b > 1023 ? 0 : Cell[a << 10 | b] & 0x7fff;
  }
  static readonly Color Sea = Color.FromArgb(15, 34, 46);
  void Borders(Bitmap b, int px, int gx0, int gy0) {
    int per = px / 16;
    var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadWrite, PixelFormat.Format24bppRgb);
    var row = new byte[d.Stride];
    for (int y = 0; y < b.Height; y++) {
      var pt = new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride);
      Marshal.Copy(pt, row, 0, row.Length);
      int cx = gx0 * 16 + y / per;
      for (int x = 0; x < b.Width; x++) {
        int cy = gy0 * 16 + x / per;
        int z = Z(cx, cy);
        if (z == 0) continue;
        bool e = (x % per == per - 1 && D(z, cx, cy + 1)) || (y % per == per - 1 && D(z, cx + 1, cy));
        if (e) {
          row[x * 3] = (byte)(row[x * 3] * 0.45);
          row[x * 3 + 1] = (byte)(row[x * 3 + 1] * 0.45 + 70);
          row[x * 3 + 2] = (byte)(row[x * 3 + 2] * 0.45 + 96);
        }
      }
      Marshal.Copy(row, 0, pt, row.Length);
    }
    b.UnlockBits(d);
  }
  int Z(int a, int b) {
    if (a < 0 || b < 0 || a > 1023 || b > 1023) return 0;
    int c = Cell[a << 10 | b];
    return (c & 0x8000) == 0 ? 0 : Names.Root(c & 0x7fff);
  }
  bool D(int z, int a, int b) {
    int o = Z(a, b);
    return o != 0 && o != z;
  }

  Bitmap Tile(int gx, int gy, int px, ushort[] cells) {
    var f = F(gx, gy);
    if (!File.Exists(f)) return null;
    var m = File.ReadAllBytes(f);
    if (m.Length < 44 || m[0] != 'M' || m[1] != 'A' || m[2] != 'P' || m[3] != 'S') return null;
    Func<int, int> I = o => BitConverter.ToInt32(m, o);
    Func<int, int> U = o => BitConverter.ToUInt16(m, o);
    Func<int, float> S = o => BitConverter.ToSingle(m, o);
    int ao = I(12), ho = I(20), lo = I(28), hf = 1;
    var v = new float[129 * 129];
    if (ho > 0) {
      hf = I(ho + 4);
      float mn = S(ho + 8), mx = S(ho + 12);
      int p = ho + 16;
      if ((hf & 1) == 0)
        for (int i = 0; i < v.Length; i++) v[i] = (hf & 2) != 0 ? mn + U(p + i * 2) * (mx - mn) / 65535f : (hf & 4) != 0 ? mn + m[p + i] * (mx - mn) / 255f : S(p + i * 4);
      else
        for (int i = 0; i < v.Length; i++) v[i] = mn;
    }
    var wt = new byte[256];
    int wx = 0, wy = 0, ww = 0, wh = 0, wp = 0;
    float lv = -9999;
    if (lo > 0) {
      int fl = m[lo + 4];
      if ((fl & 1) == 0 && lo + 16 + 768 <= m.Length)
        Buffer.BlockCopy(m, lo + 16 + 512, wt, 0, 256);
      else {
        int t = U(lo + 6);
        byte k = (byte)(t == 3 || t == 7 ? 4 : t == 4 ? 8 : 2);
        for (int i = 0; i < 256; i++) wt[i] = k;
      }
      wy = m[lo + 8];
      wx = m[lo + 9];
      ww = m[lo + 10];
      wh = m[lo + 11];
      lv = S(lo + 12);
      if ((fl & 2) == 0) wp = lo + 16 + ((fl & 1) == 0 ? 768 : 0);
    }
    bool noh = (hf & 1) != 0;
    int areaOne = ao > 0 && (U(ao + 4) & 1) != 0 ? U(ao + 6) : -1;
    Func<int, int, float> water = (a, b) => {
      if (wt[(Math.Min(a, 127) >> 3) * 16 + (Math.Min(b, 127) >> 3)] == 0) return -99999;
      if (wp == 0) return lv;
      int r = a - wx, c = b - wy;
      if (r < 0 || c < 0 || r >= wh || c >= ww) return -99999;
      return S(wp + (r * ww + c) * 4);
    };
    if (cells != null)
      for (int a = 0; a < 16; a++)
        for (int b = 0; b < 16; b++) {
          int id = areaOne >= 0 ? areaOne : ao > 0 ? U(ao + 8 + (a * 16 + b) * 2) : 0;
          int s1 = (a * 8 + 4) * 129 + b * 8 + 4;
          bool land = !noh && v[s1] >= water(a * 8 + 4, b * 8 + 4) && v[s1] > -450;
          cells[(gx * 16 + a) << 10 | (gy * 16 + b)] = (ushort)((id & 0x7fff) | (land ? 0x8000 : 0));
        }
    var bm = new Bitmap(px, px, PixelFormat.Format24bppRgb);
    var d = bm.LockBits(new Rectangle(0, 0, px, px), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
    var buf = new byte[d.Stride * px];
    int st = 128 / px;
    float run = st * G / 128 * 2;
    for (int y = 0; y < px; y++)
      for (int x = 0; x < px; x++) {
        int a = y * st, b = x * st;
        float h = v[a * 129 + b], w = water(a, b);
        float cr, cg, cb;
        if (noh || h <= -450 || w > h) {
          int k = wt[(a >> 3) * 16 + (b >> 3)];
          float dp = noh || h <= -450 ? 1 : Math.Min(1, (w - h) / 60f);
          if ((k & 4) != 0) {
            cr = 170;
            cg = 70;
            cb = 26;
          } else if ((k & 8) != 0) {
            cr = 70;
            cg = 110;
            cb = 40;
          } else {
            cr = 46 - 31 * dp;
            cg = 92 - 58 * dp;
            cb = 108 - 62 * dp;
          }
        } else {
          float dx = (v[a * 129 + b + st] - h) / run, dy = (v[(a + st) * 129 + b] - h) / run, sh = (float)((0.62 + 0.9 * (dx + dy)) / Math.Sqrt(1 + dx * dx * 4 + dy * dy * 4));
          sh = 0.62f + 0.75f * Math.Max(-0.25f, Math.Min(1.05f, sh));
          float t = Math.Max(0, Math.Min(1, (h + 20) / 520f));
          cr = (62 + 66 * t) * sh;
          cg = (88 + 22 * t) * sh;
          cb = (60 + 28 * t) * sh;
          if (h > 620) {
            float n = Math.Min(1, (h - 620) / 500f);
            cr += (178 * sh - cr) * n * .8f;
            cg += (184 * sh - cg) * n * .8f;
            cb += (182 * sh - cb) * n * .8f;
          }
        }
        int o = y * d.Stride + x * 3;
        buf[o] = C(cb);
        buf[o + 1] = C(cg);
        buf[o + 2] = C(cr);
      }
    Marshal.Copy(buf, 0, d.Scan0, buf.Length);
    bm.UnlockBits(d);
    if (cells == null && Cell != null) Borders(bm, px, gx, gy);
    return bm;
  }
  static byte C(float f) { return (byte)(f < 0 ? 0 : f > 255 ? 255 : f); }
}

class Row {
  public string A, B, Detail;
  public Color Dot;
  public object Tag;
  public bool Head, Sel;
}
partial class MapWin : LauncherWindow {
  static readonly Color Ally = Color.FromArgb(117, 176, 247), Horde = Color.FromArgb(255, 126, 112), Neut = Color.FromArgb(196, 206, 200), User = Color.FromArgb(118, 224, 156);
  static readonly int[] Tabs=Roster.Continents;
  const int Side=388,Top_=56;
  int overview;
  readonly VList groupList;
  Snap expired;
  internal Func<Snap,Snap> SessionView;
  readonly Reader rd;
  readonly string maps, cache;
  Geo geo;
  int map = -1;
  double cx, cy, s = 0.05;
  Snap snap = new Snap{Checking=true,State="접속 확인 중"};
  readonly Chip[] tab = new Chip[7];
  readonly Chip fUser, fBot, fA, fH, byZone, byName, follow;
  readonly TextBox find;
  readonly VList list;
  readonly System.Windows.Forms.Timer tm = new System.Windows.Forms.Timer { Interval = 100 };
  readonly Dictionary<ulong, List<PointF>> trail = new Dictionary<ulong, List<PointF>>();
  readonly Dictionary<ulong, int> trailMap = new Dictionary<ulong, int>();
  DateTime trailAt;
  Bitmap back;
  bool dirty = true;
  volatile bool geoCh;
  ulong sel;
  Ent hover;
  int zoneSel;
  Point down, last_;
  bool pan, moved;
  string listKey = "";
  DateTime listAt;
  Rectangle View {
    get { return new Rectangle(0, Top_, Math.Max(50, ClientSize.Width - Side), Math.Max(50, ClientSize.Height - Top_)); }
  }

  public MapWin(string root) {
    Text = "실시간 지도";
    AutoScaleMode = AutoScaleMode.None;
    var desk=Screen.FromPoint(Cursor.Position).WorkingArea;
    ClientSize=new Size(Math.Min(1344,Math.Max(980,desk.Width-28)),Math.Min(739,Math.Max(560,desk.Height-52)));
    MinimumSize = new Size(982,594);
    StartPosition = FormStartPosition.CenterScreen;
    BackColor = Interior.Deep;
    DoubleBuffered = true;
    KeyPreview = true;
    try {
      Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
    } catch {}
    maps = Path.Combine(root, "Repack", "maps");
    cache = Path.Combine(root, "launcher_map");
    rd = new Reader(Path.Combine(root, "Repack"));
    for(int i=0;i<tab.Length;i++){
      int k=i;
      string title=i==0?"전체 지도":i==6?"다른 지도":Names.MapName(Tabs[i-1]);
      tab[i]=new Chip(title,Rectangle.Empty,(a,b)=>{
        if(k==0||k==6)Overview(k==0?1:2);
        else Go(Tabs[k-1],true);
      });
      Controls.Add(tab[i]);
    }
    fUser = F("유저", User);
    fBot = F("봇", Color.FromArgb(93, 203, 193));
    fA = F("얼라이언스", Ally);
    fH = F("호드", Horde);
    byZone = new Chip("지역별", Rectangle.Empty, (a, b) => { Mode(true); });
    byName = new Chip("이름별", Rectangle.Empty, (a, b) => { Mode(false); });
    byName.On=true;
    follow = new Chip("따라가기", Rectangle.Empty, (a, b) => {
      follow.On = !follow.On;
      follow.Invalidate();
      Follow();
    }) { Visible = false };
    Controls.Add(byZone);
    Controls.Add(byName);
    Controls.Add(follow);
    foreach(var c in new[]{fUser,fBot,fA,fH,byZone,byName})c.BackColor=DirectoryInk;
    find = new TextBox { BorderStyle=BorderStyle.None,BackColor=Interior.Well,ForeColor=Interior.Ivory,Font=Ui.F(15),AccessibleName="이름 · 진영 · 지도 · 지역으로 찾기" };
    FieldTheme.Hint(find,find.AccessibleName);
    find.Enter+=(s0,e)=>Invalidate();find.Leave+=(s0,e)=>Invalidate();
    find.TextChanged += (a, b) => {
      if (find.Text != "" && byZone.On)
        Mode(false);
      else
        Fill(true);
    };
    Controls.Add(find);
    groupList=new VList{H=44,Overview=true,AccessibleName="지도별 접속 인원"};
    groupList.Pick+=r=>{if(r.Tag is int)Go((int)r.Tag,true);};
    Controls.Add(groupList);
    list=new VList{BackColor=DirectoryInk,AccessibleName="접속자 및 지역 목록"};
    list.Pick += Picked;
    Controls.Add(list);
    Lay();
    Resize += (a, b) => {
      Lay();
      dirty = true;
      Invalidate();
    };
    tm.Tick += (a, b) => Tick();
    Shown += (a, b) => {
      ActiveControl = list;
      Tick();
      tm.Start();
    };
    FormClosed += (a, b) => {
      tm.Stop();
      tm.Dispose();
    };
    Disposed += (a,b) => {
      FreePaper();var bitmap = back;
      back = null;
      if (bitmap != null) bitmap.Dispose();
      rd.Dispose();
      if (geo != null) geo.Close();
    };
    Overview(1);
  }
  Chip F(string t, Color c) {
    Chip p = null;
    p = new Chip(t, Rectangle.Empty, (a, b) => {
      p.On = !p.On;
      p.Invalidate();
      Fill(true);
      Invalidate();
    }) { On = true, Mark = c };
    Controls.Add(p);
    return p;
  }
  void Lay() {
    int x=ClientSize.Width-Side+25,w=Side-50;
    int cell=Math.Max(58,Math.Min(137,(ClientSize.Width-Side-23)/tab.Length));
    for(int i=0;i<tab.Length;i++)tab[i].Bounds=new Rectangle(11+i*cell,9,cell-6,37);
    groupList.Bounds=new Rectangle(28,166,Math.Max(48,ClientSize.Width-Side-56),Math.Max(45,groupList.Height));
    FitList();
    fUser.Bounds=new Rectangle(x,87,72,33);
    fBot.Bounds=new Rectangle(x+76,87,63,33);
    fA.Bounds=new Rectangle(x+143,87,115,33);
    fH.Bounds=new Rectangle(x+262,87,w-262,33);
    find.Bounds=new Rectangle(x+31,149,w-43,24);
    byZone.Bounds=new Rectangle(x,184,w/2-2,33);
    byName.Bounds=new Rectangle(x+w/2+2,184,w/2-2,33);
    list.Bounds=new Rectangle(x-6,227,w+14,Math.Max(60,ClientSize.Height-252));
    follow.Bounds=new Rectangle(View.X+214,View.Bottom-44,87,30);
  }
  void Mode(bool z) {
    byZone.On = z;
    byName.On = !z;
    byZone.Invalidate();
    byName.Invalidate();
    Fill(true);
  }
  void Overview(int mode) {
    needFit=false;overview=mode;pan=false;follow.On=follow.Visible=false;sel=0;zoneSel=0;hover=null;pendZone=0;
    groupList.Visible=true;
    SelectTab();
    Mode(false);
    Invalidate();
  }
  void SelectTab(){
    for(int i=0;i<tab.Length;i++){
      tab[i].On=overview!=0?i==(overview==1?0:6):i==6?!Tabs.Contains(map):i>0&&Tabs[i-1]==map;
      tab[i].Invalidate();
    }
  }
  void Go(int id, bool fit) {
    overview=0;groupList.Visible=false;
    if (map != id || geo == null) {
      map = id;
      hover = null;
      zoneSel = 0;
      if (geo != null) geo.Close();
      if(back!=null)back.Dispose();back = null;
      if(coastline!=null){coastline.Dispose();coastline=null;}
      geo = new Geo(maps, cache, id, () => geoCh = true);
    }
    SelectTab();
    Fill(true);
    if (fit) {
      zoneSel = 0;
      follow.On = false;
      needFit = true;
    }
    dirty = true;
    Invalidate();
  }
  bool needFit;
  void Fit() {
    var v = View;
    if (geo.Ready && !geo.Empty) {
      Box(geo.Gx0 * 16, geo.Gx1 * 16 + 15, geo.Gy0 * 16, geo.Gy1 * 16 + 15, .98);
      needFit = false;
      return;
    }
    if (!geo.Ready) return;
    var p = snap.All.Where(e => e.InWorld && e.Map == map).ToList();
    if (p.Count == 0) return;
    cx = (p.Max(e => e.X) + p.Min(e => e.X)) / 2;
    cy = (p.Max(e => e.Y) + p.Min(e => e.Y)) / 2;
    s = Math.Min(2, Math.Min(v.Width, v.Height) * .8 / Math.Max(120, Math.Max(p.Max(e => e.X) - p.Min(e => e.X), p.Max(e => e.Y) - p.Min(e => e.Y))));
    needFit = false;
  }
  void Box(int x0, int x1, int y0, int y1, double k) {
    double g = Geo.G / 16;
    cx = (512 - (x0 + x1 + 1) / 2.0) * g;
    cy = (512 - (y0 + y1 + 1) / 2.0) * g;
    s = Math.Min(View.Width / ((y1 - y0 + 1) * g), View.Height / ((x1 - x0 + 1) * g)) * k;
    dirty = true;
  }
  PointF P(double x, double y) {
    var v = View;
    return new PointF((float)(v.X + v.Width / 2.0 + (cy - y) * s), (float)(v.Y + v.Height / 2.0 + (cx - x) * s));
  }
  bool Show_(Ent e) { return (e.Bot ? fBot.On : fUser.On) && (e.Team == 469 ? fA.On : e.Team == 67 ? fH.On : true); }
  static Color Side_(Ent e) { return e.Team == 469 ? Ally : e.Team == 67 ? Horde : Neut; }
  int ZoneOf(Ent e) {
    int z = Names.Root(e.Zone);
    if (z == 0 && geo != null && geo.Ready && e.Map == map) z = Names.Root(geo.AreaAt(e.X, e.Y));
    return z;
  }

  void Tick() {
    var n = rd.Last;
    if(SessionView!=null)n=SessionView(n);
    if(n.Stale(DateTime.UtcNow)){
      if(expired==null)expired=new Snap{State="위치를 갱신하지 못했습니다. 다시 확인하고 있습니다."};
      n=expired;
    }else expired=null;
    bool ch = n != snap;
    if (ch) {
      snap = n;
      if (n.Ok) {
        if ((n.At - trailAt).TotalSeconds >= .9) {
          trailAt = n.At;
          var live = new HashSet<ulong>();
          foreach (var e in n.All) {
            if (!e.InWorld) continue;
            live.Add(e.Guid);
            List<PointF> l;
            int m0;
            if (!trail.TryGetValue(e.Guid, out l) || !trailMap.TryGetValue(e.Guid, out m0) || m0 != e.Map) {
              trail[e.Guid] = l = new List<PointF>();
              trailMap[e.Guid] = e.Map;
            }
            if (l.Count > 0 && Dist(l[l.Count - 1], e) > 120) l.Clear();
            l.Add(new PointF(e.X, e.Y));
            if (l.Count > 45) l.RemoveAt(0);
          }
          foreach (var k in trail.Keys.Where(k => !live.Contains(k)).ToList()) {
            trail.Remove(k);
            trailMap.Remove(k);
          }
        }
      } else {
        trail.Clear();
        trailMap.Clear();
      }
      hover = hover == null ? null : n.All.FirstOrDefault(e => e.Guid == hover.Guid);
      Follow();
      if ((DateTime.UtcNow - listAt).TotalSeconds >= 1 || !n.Ok || n.All.Count==0) Fill(false);
    }
    if (geoCh) {
      geoCh = false;
      dirty = true;
      ch = true;
    }
    if (needFit) {
      Fit();
      dirty = true;
      ch = true;
    }
    bool fv = overview==0 && sel != 0 && snap.All.Any(e => e.Guid == sel);
    if (follow.Visible != fv) follow.Visible = fv;
    if (ch || dirty&&overview==0) Invalidate();
  }
  static double Dist(PointF a, Ent e) {
    double x = a.X - e.X, y = a.Y - e.Y;
    return Math.Sqrt(x * x + y * y);
  }
  void Follow() {
    if (!follow.On || sel == 0) return;
    var e = snap.All.FirstOrDefault(v => v.Guid == sel);
    if (e == null || !e.InWorld) return;
    if (e.Map != map) {
      Go(e.Map, false);
      needFit = false;
      if (s < .12) s = .35;
    }
    if (Math.Abs(cx - e.X) * s > 1 || Math.Abs(cy - e.Y) * s > 1) {
      cx = e.X;
      cy = e.Y;
      dirty = true;
    }
  }

  void Fill(bool reset) {
    listAt = DateTime.UtcNow;
    var r = new List<Row>();
    var q = find.Text.Trim();
    if(overview!=0){groupList.SetRows(Roster.Groups(snap,overview==2),reset);FitList();}
    list.H=byZone.On?30:51;
    var all=snap.All.Where(Show_).Where(e=>overview==1||(overview==2?e.InWorld&&e.Map>=0&&!Tabs.Contains(e.Map):e.InWorld&&e.Map==map))
      .Where(e=>Roster.Matches(e,q));
    if(!snap.Ok)r.Add(new Row{Head=true,A=snap.Unverified?"이름 · 진영 · 지역":Roster.State(snap),B="목록 대기"});
    if (byZone.On) {
      foreach (var m in all.Where(e => e.InWorld).GroupBy(e => e.Map).OrderByDescending(g => g.Key == map).ThenByDescending(g => g.Count())) {
        r.Add(new Row { Head = true, A = Names.MapName(m.Key), B = m.Count() + "명" });
        foreach (var z in m.GroupBy(ZoneOf).OrderByDescending(g => g.Count()).ThenBy(g => g.Key)) {
          int u = z.Count(e => !e.Bot);
          r.Add(new Row { A = Names.Area(z.Key), B = z.Count() + "명" + (u > 0 ? " (유저 " + u + ")" : ""), Dot = u > 0 ? User : Pal.Jade, Tag = new[] { m.Key, z.Key },
                          Sel = zoneSel != 0 && zoneSel == z.Key && m.Key == map });
        }
      }
    } else {
      foreach(var e in all.OrderBy(e=>e.Bot).ThenBy(e=>e.Name,StringComparer.CurrentCulture))
        r.Add(new Row{A=(string.IsNullOrWhiteSpace(e.Name)?"이름 확인 불가":e.Name)+"  "+e.Level,
          B=(e.Bot?"봇":"유저")+"  ·  "+Roster.Faction(e),Detail=Roster.Place(e),Dot=e.Bot?Side_(e):User,
          Tag=e.Guid,Sel=e.Guid==sel});
    }
    if(r.Count==0)r.Add(new Row{Head=true,A=snap.All.Count==0?"접속자 0명":"현재 조건에서 표시할 인원 없음",B=""});
    var key=string.Join("|",r.Select(v=>v.A+v.B+v.Detail+v.Sel+v.Dot.ToArgb()+v.Tag));
    if (!reset && key == listKey) return;
    listKey = key;
    list.SetRows(r, reset);
  }
  void Picked(Row r) {
    if (r.Tag is ulong) {
      sel = (ulong)r.Tag;
      follow.On = true;
      var e = snap.All.FirstOrDefault(v => v.Guid == sel);
      if (e != null && e.InWorld) {
        if (overview!=0)Go(e.Map,false);
        if (s < .3) s = .35;
        Follow();
        needFit = needFit && !geo.Ready && e.Map != map;
        needFit = false;
      }
    } else {
      var t = (int[])r.Tag;
      follow.On = false;
      if (overview!=0||t[0] != map) Go(t[0], true);
      zoneSel = t[1];
      pendZone = t[1];
      ZoneFit();
    }
    Fill(false);
    follow.Invalidate();
    dirty = true;
    Invalidate();
  }
  int pendZone;
  void ZoneFit() {
    if (pendZone == 0 || !geo.Ready) return;
    ZoneBox b;
    if (geo.Zones.TryGetValue(pendZone, out b)) {
      Box(b.X0, b.X1, b.Y0, b.Y1, .92);
      needFit = false;
    }
    pendZone = 0;
  }

  protected override void OnMouseWheel(MouseEventArgs e) {
    if (overview!=0||list.Bounds.Contains(e.Location)) return;
    if (!View.Contains(e.Location)) return;
    var v = View;
    double wx = cx - (e.Y - v.Y - v.Height / 2.0) / s, wy = cy - (e.X - v.X - v.Width / 2.0) / s;
    s = Math.Max(.008, Math.Min(4, s * Math.Pow(1.25, e.Delta / 120.0)));
    if (!follow.On) {
      cx = wx + (e.Y - v.Y - v.Height / 2.0) / s;
      cy = wy + (e.X - v.X - v.Width / 2.0) / s;
    }
    dirty = true;
    if (geo != null) geo.Forget();
    Invalidate();
  }
  protected override void OnMouseDown(MouseEventArgs e) {
    ActiveControl = null;
    Focus();
    if (overview==0&&e.Button == MouseButtons.Left && View.Contains(e.Location)) {
      pan = true;
      moved = false;
      down = last_ = e.Location;
    }
  }
  protected override void OnMouseMove(MouseEventArgs e) {
    if (pan) {
      if (!moved && Math.Abs(e.X - down.X) + Math.Abs(e.Y - down.Y) < 5) return;
      moved = true;
      if (follow.On) {
        follow.On = false;
        follow.Invalidate();
      }
      cx += (e.Y - last_.Y) / s;
      cy += (e.X - last_.X) / s;
      last_ = e.Location;
      dirty = true;
      Invalidate();
      return;
    }
    var h = overview==0&&View.Contains(e.Location) ? Near(e.Location) : null;
    if (h != hover) {
      hover = h;
      Cursor = h != null ? Cursors.Hand : Cursors.Default;
      Invalidate();
    }
  }
  protected override void OnMouseUp(MouseEventArgs e) {
    if (pan && !moved) {
      var h = Near(e.Location);
      sel = h != null ? h.Guid : 0;
      if (h == null) follow.On = false;
      Fill(false);
      Invalidate();
    }
    pan = false;
  }
  protected override void OnKeyDown(KeyEventArgs e) {
    if(e.Control&&e.KeyCode==Keys.F){find.Focus();find.SelectAll();e.SuppressKeyPress=e.Handled=true;return;}
    if (e.KeyCode == Keys.Escape) {
      if (overview==0&&(sel != 0 || zoneSel != 0 || follow.On)) {
        sel = 0;
        Go(map, true);
        Fill(false);
      }
    }
    base.OnKeyDown(e);
  }
  Ent Near(Point p) {
    Ent b = null;
    double bd = 12;
    foreach (var e in snap.All) {
      if (!e.InWorld || e.Map != map || !Show_(e)) continue;
      var q = P(e.X, e.Y);
      double d = Math.Sqrt((q.X - p.X) * (q.X - p.X) + (q.Y - p.Y) * (q.Y - p.Y)) - (e.Bot ? 0 : 3);
      if (d < bd) {
        bd = d;
        b = e;
      }
    }
    return b;
  }

  void Back_() {
    var v = View;
    if (back == null || back.Width != v.Width || back.Height != v.Height) {
      if (back != null) back.Dispose();
      back = new Bitmap(v.Width, v.Height, PixelFormat.Format32bppPArgb);
    }
    using (var g = Graphics.FromImage(back)) {
      g.Clear(geo.Ready && geo.Empty ? Color.FromArgb(20, 34, 36) : Color.FromArgb(15, 34, 46));
      if(geo.Ready&&!geo.Empty&&!SystemInformation.HighContrast)Ocean(g,v.Width,v.Height);
      g.TranslateTransform(-v.X, -v.Y);
      g.PixelOffsetMode = PixelOffsetMode.Half;
      g.InterpolationMode = InterpolationMode.Bilinear;
      if (geo.Ready && geo.Base != null) {
        var a = P((32 - geo.Gx0) * Geo.G, (32 - geo.Gy0) * Geo.G);
        DrawCoast(g,a);
        if (Geo.G * s > 56) {
          g.InterpolationMode = InterpolationMode.Bilinear;
          double u = v.Height / 2.0 / s, w = v.Width / 2.0 / s;
          int x0 = Math.Max(geo.Gx0, (int)(32 - (cx + u) / Geo.G)), x1 = Math.Min(geo.Gx1, (int)(32 - (cx - u) / Geo.G)), y0 = Math.Max(geo.Gy0, (int)(32 - (cy + w) / Geo.G)),
              y1 = Math.Min(geo.Gy1, (int)(32 - (cy - w) / Geo.G));
          using (var ia = new ImageAttributes()) {
            ia.SetWrapMode(WrapMode.TileFlipXY);
            lock (geo.Lock) for (int i = x0; i <= x1; i++) for (int j = y0; j <= y1; j++) {
              var t = geo.Get(i, j);
              if (t == null) continue;
              var c = P((32 - i) * Geo.G, (32 - j) * Geo.G);
              var d = P((31 - i) * Geo.G, (31 - j) * Geo.G);
              int l = (int)Math.Floor(c.X), tp = (int)Math.Floor(c.Y);
              g.DrawImage(t, new Rectangle(l, tp, (int)Math.Floor(d.X) - l, (int)Math.Floor(d.Y) - tp), 0, 0, t.Width, t.Height, GraphicsUnit.Pixel, ia);
            }
          }
        }
      }
    }
    InkChart(back,geo.Ready&&!geo.Empty);
    dirty = false;
  }

  static void T(Graphics g, string t, Font f, float x, float y, Color c, bool center) {
    var z = g.MeasureString(t, f);
    if (center) {
      x -= z.Width / 2;
      y -= z.Height / 2;
    }
    using (var b = new SolidBrush(Color.FromArgb(190, 6, 14, 16))) foreach (var o in new[] { new[] { -1, 0 }, new[] { 1, 0 }, new[] { 0, -1 }, new[] { 0, 1 }, new[] { 1, 1 } })
        g.DrawString(t, f, b, x + o[0], y + o[1]);
    using (var b = new SolidBrush(c)) g.DrawString(t, f, b, x, y);
  }
  protected override void OnPaint(PaintEventArgs pe) {
    if(overview!=0){OverviewPaint(pe.Graphics);return;}
    if (pendZone != 0) ZoneFit();
    if (dirty || back == null) Back_();
    var g = pe.Graphics;
    var v = View;
    g.Clear(Interior.Deep);
    g.DrawImageUnscaled(back, v.X, v.Y);
    g.SmoothingMode = SmoothingMode.AntiAlias;
    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
    g.SetClip(v);
    Compass(g,v);
    var here = snap.All.Where(e => e.InWorld && e.Map == map && Show_(e)).ToList();
    double gp = Geo.G * s;
    var cnt = here.GroupBy(ZoneOf).ToDictionary(k => k.Key, k => k.Count());
    bool tr = gp > 90;
    foreach (var e in here) {
      if (!(tr || e.Guid == sel || !e.Bot)) continue;
      List<PointF> l;
      if (!trail.TryGetValue(e.Guid, out l) || l.Count < 2) continue;
      var pts = l.Select(p => P(p.X, p.Y)).Concat(new[] { P(e.X, e.Y) }).ToArray();
      if (pts.All(p => !v.Contains((int)p.X, (int)p.Y))) continue;
      using (var n = new Pen(Color.FromArgb(e.Guid == sel ? 210 : 110, e.Bot ? Side_(e) : User), e.Guid == sel ? 2.4f : 1.4f)) g.DrawLines(n, pts);
    }
    float rb = gp > 150 ? 5.5f : gp > 60 ? 4.5f : 3.4f;
    bool nameAll = gp > 420;
    using (var o = new Pen(Color.FromArgb(220, 8, 16, 18), 1.2f)) using (var fn = Pal.F(12)) using (
        var fu = Pal.F(13, true)) foreach (var e in here.OrderBy(e => !e.Bot).ThenBy(e => e.Guid == sel)) {
      var p = P(e.X, e.Y);
      if (p.X < v.X - 20 || p.Y < v.Y - 20 || p.X > v.Right + 20 || p.Y > v.Bottom + 20) continue;
      float r = e.Bot ? rb : rb + 2.5f;
      bool hs = e.Guid == sel || hover != null && hover.Guid == e.Guid;
      if (gp > 150 || !e.Bot || hs) {
        double a = e.O;
        float dx = (float)-Math.Sin(a), dy = (float)-Math.Cos(a);
        using (var b = new SolidBrush(e.Bot ? Side_(e) : User))
            g.FillPolygon(b, new[] { new PointF(p.X + dx * (r + 6), p.Y + dy * (r + 6)), new PointF(p.X - dy * r * .8f, p.Y + dx * r * .8f),
                                     new PointF(p.X + dy * r * .8f, p.Y - dx * r * .8f) });
      }
      using (var b = new SolidBrush(Side_(e))) g.FillEllipse(b, p.X - r, p.Y - r, r * 2, r * 2);
      g.DrawEllipse(o, p.X - r, p.Y - r, r * 2, r * 2);
      if (!e.Bot) using (var n = new Pen(User, 2.2f)) g.DrawEllipse(n, p.X - r, p.Y - r, r * 2, r * 2);
      if (e.Guid == sel) using (var n = new Pen(Color.White, 1.8f)) g.DrawEllipse(n, p.X - r - 4, p.Y - r - 4, r * 2 + 8, r * 2 + 8);
      if (!e.Bot || nameAll || hs) T(g, e.Name, e.Bot ? fn : fu, p.X + r + 5, p.Y - 9, e.Bot ? Pal.Text : User, false);
    }
    var occupied=new List<RectangleF>();
    if (geo.Ready) using (var f = Ui.F(14, true)) using (var f2 = Ui.F(12,true)) foreach (var z in geo.Zones.Values.OrderByDescending(z=>z.Id==zoneSel).ThenByDescending(z=>cnt.ContainsKey(z.Id)).ThenByDescending(z => z.N)) {
        int c;
        cnt.TryGetValue(z.Id, out c);
        double wd = Math.Sqrt(z.N) * gp / 16;
        if (wd < 52 || z.N < 24 || (z.N < 90 && c == 0 && gp < 60)) continue;
        double a = Geo.G / 16;
        var p = P((512 - z.Sx / (double)z.N - .5) * a, (512 - z.Sy / (double)z.N - .5) * a);
        string title=Names.Area(z.Id);
        var measure=g.MeasureString(title,f);
        float hh=measure.Height+(c>0?17:0),ww=measure.Width+4;
        var label=new RectangleF(p.X-ww/2,p.Y-hh/2,ww,hh);
        if(!v.IntersectsWith(Rectangle.Ceiling(label)))continue;
        // Shift type only, never markers or world coordinates.
        float dy=0;
        if(occupied.Exists(k=>k.IntersectsWith(label))){
          foreach(float offset in new[]{-12f,12f,-23f,23f,-34f,34f}){
            var candidate=label;candidate.Offset(0,offset);
            if(candidate.Top<v.Top+7||candidate.Bottom>v.Bottom-7||occupied.Exists(k=>k.IntersectsWith(candidate)))continue;
            dy=offset;label=candidate;break;
          }
        }
        occupied.Add(label);
        if(Math.Abs(dy)>20)using(var lead=new Pen(Color.FromArgb(184,Interior.Gold)))g.DrawLine(lead,p.X,p.Y,p.X,p.Y+dy-Math.Sign(dy)*hh/2);
        T(g,title,f,p.X,p.Y+dy-(c>0?8:0),z.Id==zoneSel?User:Color.FromArgb(247,242,224),true);
        if(c>0)T(g,c+"명",f2,p.X,p.Y+dy+9,Interior.Gold,true);
      }
    if (!geo.Ready) Msg(g, "지도를 처음 그리는 중입니다. " + geo.Pct + "%", v.Bottom - 60);
    if (!snap.Ok)
      Msg(g, snap.State, v.Y + 30);
    else if (snap.All.Count == 0)
      Msg(g, "접속한 사람이 없습니다.", v.Y + 30);
    else if ((DateTime.UtcNow - snap.At).TotalSeconds > 2)
      Msg(g, (int)(DateTime.UtcNow - snap.At).TotalSeconds + "초 전 위치입니다. 다시 확인 중입니다.", v.Y + 30);
    Ent c1 = snap.All.FirstOrDefault(e => e.Guid == sel);
    if (c1 != null) Card(g, c1, new Point(v.X + 14, v.Bottom - 142), true);
    if (hover != null && hover.Guid != sel && hover.InWorld) {
      var p = P(hover.X, hover.Y);
      Card(g, hover, new Point((int)Math.Min(p.X + 16, v.Right - 306), (int)(p.Y + 140 > v.Bottom ? p.Y - 126 : p.Y + 14)), false);
    }
    g.ResetClip();
    DrawSidebar(g);
  }
  static void Msg(Graphics g, string t, int y) {
    using (var f = Pal.F(15)) {
      var z = g.MeasureString(t, f);
      var b = new RectangleF(20, y, z.Width + 28, z.Height + 16);
      using (var p = Pal.Round(b, 12)) using (var k = new SolidBrush(Color.FromArgb(225, 10, 20, 22))) g.FillPath(k, p);
      using (var k = new SolidBrush(Pal.Amber)) g.DrawString(t, f, k, 34, y + 8);
    }
  }
  void Card(Graphics g, Ent e, Point o, bool big) {
    var r = new RectangleF(o.X, o.Y, 292, big ? 128 : 112);
    using (var p = Pal.Round(r, 12)) {
      using (var b = new SolidBrush(Color.FromArgb(235, 12, 24, 26))) g.FillPath(b, p);
      using (var n = new Pen(e.Bot ? Pal.Line : User)) g.DrawPath(n, p);
    }
    int area = geo.Ready && e.Map == map ? geo.AreaAt(e.X, e.Y) : 0, z = ZoneOf(e);
    string sub = area != 0 && area != z && Names.Root(area) == z ? ", " + Names.Area(area) : "";
    using (var f = Pal.F(16, true)) using (var t = Pal.F(13)) using (var w = new SolidBrush(e.Bot ? Pal.Text : User)) using (var d = new SolidBrush(Pal.Text)) using (
        var m = new SolidBrush(Pal.Dim)) using (var sf = new StringFormat(StringFormatFlags.NoWrap) { Trimming = StringTrimming.EllipsisCharacter }) {
      g.DrawString(e.Name + (e.Bot ? "  봇" : "  유저"), f, w, new RectangleF(o.X + 12, o.Y + 10, 270, 24), sf);
      g.DrawString("레벨 " + e.Level + "  " + Names.Race(e.Race) + " " + Names.Cls(e.Cls) +
                       "  "+Roster.Faction(e),
                   t, d, new RectangleF(o.X + 12, o.Y + 38, 270, 20), sf);
      g.DrawString(e.InWorld ? Names.Area(z) + sub : "다른 곳으로 이동 중", t, d, new RectangleF(o.X + 12, o.Y + 59, 270, 20), sf);
      g.DrawString(string.Format("{0}  X {1:0.0}  Y {2:0.0}  Z {3:0.0}", e.Map >= 0 && e.Map != map ? Names.MapName(e.Map) : "좌표", e.X, e.Y, e.Z), t, m,
                   new RectangleF(o.X + 12, o.Y + 80, big ? 200 : 270, 20), sf);
    }
  }
}
