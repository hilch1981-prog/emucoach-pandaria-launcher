// .NET Framework C# 5. 지정한 실제 서버는 읽기만 하고 모의 파일은 첫 번째 인수 안에만 만든다.
// 기존 DB 또는 서버를 시작하거나 종료하지 않는다. 임시 TCP 수신은 127.0.0.1의 임의 빈 포트를 사용한다.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;

static class LauncherTests {
  static int count;
  static void Test(bool pass, string description) {
    if (!pass) throw new Exception("FAIL  " + description);
    Console.WriteLine("PASS  " + description);
    count++;
  }
  static void CheckDbRepair(){
    var enc=Encoding.UTF8;
    string login="LoginDatabaseInfo = \"127.0.0.1;3306;test;3306;auth\" # 3306\r\n";
    string prefix="\uFEFF# "+login+"RealmServerPort = 3724\r\n";
    string world=login+"WorldDatabaseInfo = \"localhost;3306;test;;world\"\n"+
      "CharacterDatabaseInfo = \"127.0.0.1;3306;test;;characters\"\n";
    string archive="ArchiveDatabaseInfo = \"127.0.0.1;3306;test;;archive\"\n";
    Test(enc.GetString(DbPortRepair.Change(enc.GetBytes(prefix+login),false,3306,13306))==
      prefix+login.Replace(";3306;test",";13306;test"),"only active auth DB port changes");
    foreach(string value in new[]{world,world+archive})
      Test(enc.GetString(DbPortRepair.Change(enc.GetBytes(value),true,3306,13306))==value.Replace(";3306;test",";13306;test"),
        "world DB ports change together, optional archive");
    foreach(string invalid in new[]{world+login,world+archive.Replace("3306","3310"),
      world.Replace("localhost","example.invalid"),world.Replace("localhost","localhost=127.0.0.1"),
      world+archive.Replace("Archive","Foreign"),login}){
      bool refused=false;
      try{DbPortRepair.Change(enc.GetBytes(invalid),true,3306,13306);}catch(IOException){refused=true;}
      Test(refused,"ambiguous or incomplete DB config refused");
    }
    string folder=@"C:\게임\서버\mysql\data";
    Func<string,string> hex=s=>BitConverter.ToString(enc.GetBytes(s)).Replace("-","");
    Test(Core.MatchesData(hex(@"\\?\"+folder+@"\"),folder),"extended Windows local datadir");
    Test(!Core.MatchesData(hex(folder+"2"),folder)&&!Core.MatchesData(hex(@"\게임\서버\mysql\data"),folder)&&
      !Core.MatchesData("zz",folder),"other and invalid datadirs rejected");
  }
  static void CheckWhisper(){
    using(var a=ChatOverlay.WhisperBox.Create())using(var b=ChatOverlay.WhisperBox.Create())using(var c=ChatOverlay.WhisperBox.Create()){
      string id=new string('a',32),slot=new string('b',32);
      foreach(var text in new[]{"가","안녕 !?",new string('a',63),new string('a',64),new string('가',200)}){
        var box=a.Seal(b.Public,"one","two",id,text);
        Test(box.Length<=1432&&b.Open(a.Public,"one","two",id,box)==text,"whisper round trip "+text.Length);
      }
      var wire=a.Seal(b.Public,"one","two",id,"비밀");
      Test(wire!=a.Seal(b.Public,"one","two",id,"비밀"),"whisper boxes never repeat");
      Test(c.Open(a.Public,"one","two",id,wire)==null,"third key cannot open a whisper");
      Test(b.Open(a.Public,"one","two",slot,wire)==null&&b.Open(a.Public,"six","two",id,wire)==null,"whisper bound to sender and slot");
      var raw=Convert.FromBase64String(wire);raw[20]^=1;
      Test(b.Open(a.Public,"one","two",id,Convert.ToBase64String(raw))==null&&b.Open(a.Public,"one","two",id,"?")==null,"altered whisper rejected");
    }
    bool reply,several;string name,body;
    Test(ChatOverlay.Overlay.ParseWhisper("/귓 달빛 안녕 하세요",out reply,out name,out body)&&!reply&&name=="달빛"&&body=="안녕 하세요","whisper command");
    Test(ChatOverlay.Overlay.ParseWhisper("/R 네",out reply,out name,out body)&&reply&&body=="네","reply command");
    Test(ChatOverlay.Overlay.ParseWhisper("/귓",out reply,out name,out body)&&name=="","incomplete whisper is never public");
    Test(!ChatOverlay.Overlay.ParseWhisper("/wave 달빛",out reply,out name,out body)&&!ChatOverlay.Overlay.ParseWhisper("귓 달빛",out reply,out name,out body),"ordinary text stays ordinary");
    var people=new Dictionary<string,string>{{"","나"},{"abc1","달빛"},{"xyz2","달빛"},{"q","Star"}};
    Test(ChatOverlay.Overlay.FindPerson(people,"star",out several)=="q"&&ChatOverlay.Overlay.FindPerson(people,"달빛",out several)==null&&several,"same nickname needs a choice");
    Test(ChatOverlay.Overlay.FindPerson(people,"달빛#xyz",out several)=="xyz2"&&ChatOverlay.Overlay.FindPerson(people,"나",out several)==null,"whisper name with ID");
  }
  static void CheckChannelLog() {
    using(var font=new Font("Malgun Gothic",13,FontStyle.Bold,GraphicsUnit.Pixel))
    using(var log=new ChatOverlay.ChannelLog{Width=240,Height=64,BackColor=Color.Black}) {
      log.CreateControl();log.SetMetrics(font,16);
      Test(log.LineHeight==16 && ChatOverlay.ChannelLog.Channel.ToArgb()==Color.FromArgb(255,192,192).ToArgb(),
           "public chat channel color and line spacing");
      Func<int> fingerprint=delegate {
        int n=17;
        using(var image=new Bitmap(log.Width,log.Height)){
          log.DrawToBitmap(image,log.ClientRectangle);
          for(int x=0;x<image.Width;x++)for(int y=0;y<image.Height;y++)
            n=unchecked(n*31+image.GetPixel(x,y).ToArgb());
        }
        return n;
      };
      int empty=fingerprint();
      log.Append("[통합 채팅] [달빛]: 한글 123",ChatOverlay.ChannelLog.Channel);
      using(var image=new Bitmap(log.Width,log.Height)){
        log.DrawToBitmap(image,log.ClientRectangle);
        int top=0,bottom=0;
        for(int x=0;x<image.Width;x++)for(int y=0;y<image.Height;y++)if(image.GetPixel(x,y).R>60){
          if(y<47)top++;else bottom++;
        }
        Test(top==0 && bottom>20,"first message sits on the bottom line");
      }
      for(int i=0;i<16;i++)log.Append("줄 "+i,Color.Yellow);
      int last=fingerprint();log.ScrollBy(-3);int older=fingerprint();
      Test(last!=older,"scroll to older lines");
      log.Append("새 메시지",Color.Yellow);
      Test(fingerprint()==older,"scroll position survives incoming text");
      log.Latest();int fresh=fingerprint();
      Test(fresh!=older && fresh!=last,"return to latest");
      log.Width=82;log.Append(new string('한',185)+" 한글 English 123",ChatOverlay.ChannelLog.Channel);
      int narrow=fingerprint();log.ScrollBy(-2);
      Test(narrow!=fingerprint(),"wrap long mixed-language messages");
      log.Width=240;log.Clear();
      Test(log.Text==""&&empty==fingerprint(),"clear rendered history after blocking");
      log.SetMetrics(font,16,true);
      log.Append("한글 ABC 123 e\u0301",ChatOverlay.ChannelLog.Channel);
      int gameText=fingerprint();
      Test(gameText!=empty,"game chat mask draws glyphs");
      log.Width=62;log.Width=240;
      Test(gameText==fingerprint(),"game chat positions survive wrapping and reflow");
      log.Clear();
      Test(empty==fingerprint(),"game chat masks clear with history");
      Test(ChatOverlay.Overlay.RunChat("QA",null)==2,"no standalone lounge without a game");
    }
  }
  static byte[] Embedded(Assembly a, string name) {
    using (var input = a.GetManifestResourceStream(name + ".gz"))
    using (var z = new GZipStream(input,CompressionMode.Decompress))
    using (var data = new MemoryStream()) { z.CopyTo(data); return data.ToArray(); }
  }
  // A reused WinForms buffer may still contain text from the last control.
  // Paint into two deliberately different backgrounds and compare the whole result.
  [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
  static extern IntPtr SendMessage(IntPtr control,int message,IntPtr wparam,IntPtr lparam);
  static Bitmap PaintCheck(Control control,Color previous) {
    var result=new Bitmap(control.Width,control.Height,System.Drawing.Imaging.PixelFormat.Format32bppRgb);
    using(var g=Graphics.FromImage(result)){
      g.Clear(previous);
      var dc=g.GetHdc();
      try{SendMessage(control.Handle,0x0318,dc,new IntPtr(0x0c));} // WM_PRINTCLIENT, client and background
      finally{g.ReleaseHdc(dc);}
    }
    return result;
  }
  static bool Repaints(Control control){
    using(var a=PaintCheck(control,Color.Magenta))
    using(var b=PaintCheck(control,Color.Green)){
      for(int y=0;y<a.Height;y++)for(int x=0;x<a.Width;x++)
        if(a.GetPixel(x,y)!=b.GetPixel(x,y))return false;
    }
    return true;
  }
  static void CheckIsland(Assembly a,Type core){
    BindingFlags flags=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic,inst=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    // The optional island set: counts in the header must describe the embedded rows,
    // and only an untouched or installed server may be changed.
    string island=Encoding.UTF8.GetString(Embedded(a,"gm_island")),islandOff=Encoding.UTF8.GetString(Embedded(a,"gm_island_off"));
    var islandInfo=(string[])core.GetMethod("IslandHeader",flags).Invoke(null,new object[]{island});
    Func<string,string,string> judge=(v,n)=>core.GetMethod("JudgeIsland",flags).Invoke(null,new object[]{v,n,islandInfo}).ToString();
    string islandNone=string.Join(",",islandInfo[1].Split(',').Select(x=>"0"));
    Test(islandInfo[1].Split(',').Select(int.Parse).Sum()==System.Text.RegularExpressions.Regex.Matches(island,@"(?m)^\(").Count,"island row counts match the embedded data");
    Test(judge("0",islandNone)=="None"&&judge(islandInfo[0],islandInfo[1])=="Installed"&&judge("0","1"+islandNone.Substring(1))=="Conflict"&&
      judge(islandInfo[0],islandNone)=="Changed"&&judge("99",islandInfo[1])=="Changed","island states protect rows without an install record");
    bool unread=false;
    try{judge("",islandNone);}catch(TargetInvocationException x){unread=x.InnerException is IOException;}
    Test(unread,"unreadable island state never counts as absent");
    var islandTables=System.Text.RegularExpressions.Regex.Matches(island,@"(?m)^INSERT INTO `(\w+)`").Cast<System.Text.RegularExpressions.Match>().Select(m=>m.Groups[1].Value).Distinct().ToArray();
    Test(islandTables.Length==islandInfo[1].Split(',').Length&&islandTables.All(t=>islandOff.Contains("DELETE FROM `"+t+"` WHERE ")),"island removal covers every table it fills");
    Test(!(island+islandOff).Contains("locales_item")&&!System.Text.RegularExpressions.Regex.IsMatch(island+islandOff,@"(?m)^(TRUNCATE|DELETE FROM `\w+`;)"),"island never clears a whole table or Korean item names");
    Func<string,HashSet<string>> selected=id=>{var j=Activator.CreateInstance(core,true);var set=(HashSet<string>)core.GetField("On",inst).GetValue(j);set.Add(id);
      return new HashSet<string>(((Array)core.GetField("Steps",flags).GetValue(null)).Cast<object>().Where(s=>(bool)core.GetMethod("Includes",inst).Invoke(j,new[]{s})).Select(s=>(string)s.GetType().GetField("Id").GetValue(s)));};
    Test(selected("island").SetEquals(new[]{"island"})&&selected("island_off").SetEquals(new[]{"island_off"})&&!selected("ko").Overlaps(new[]{"island","island_off"}),"island is installed only when chosen");
  }
  [STAThread]
  static int Main(string[] arg) {
    if (arg.Length == 1 && arg[0] == "--exit-probe") {
      // Exit after the parent closes the pipe. No dependence on the console's UTF-8 or Korean code page.
      using(var input=Console.OpenStandardInput())while(input.ReadByte()!=-1){}
      return 37;
    }
    try {
      if (arg.Length != 3 && arg.Length != 4) throw new Exception("LauncherTests.exe <새 테스트 폴더> <MOPPREMIUM> <완성 폴더>");
      string path = Path.GetFullPath(arg[0]), root = Path.GetFullPath(arg[1]), build = Path.GetFullPath(arg[2]);
      if (Directory.Exists(path) || File.Exists(path)) throw new Exception("비어 있는 새 경로가 필요합니다.");
      Directory.CreateDirectory(path);
      var psi = new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, "--exit-probe") {
        UseShellExecute=false, CreateNoWindow=true, RedirectStandardInput=true
      };
      Process watcher = null;
      try {
        using (var child = Process.Start(psi)) {
          var probe = new Service("probe",psi.FileName,path,0) { Pid=child.Id, Since=child.StartTime };
          watcher = probe.WatchExit();
          using (var parent = Process.GetCurrentProcess()) {
            var ports = new System.Collections.Generic.Dictionary<int,System.Collections.Generic.HashSet<int>>();
            probe.Check(child,psi.FileName,ports);
            Test(!probe.Blocked,"seeing a single live PID again is not a duplicate");
            var previous = new Service("probe",psi.FileName,path,0);
            previous.Check(child,psi.FileName,ports);
            probe.Check(parent,psi.FileName,ports);
            Test(probe.Blocked&&probe.Duplicate&&probe.Other==parent.Id&&probe.Pid==child.Id&&
              probe.Detail.Contains(parent.Id.ToString())&&probe.Detail.Contains(child.Id.ToString()),
              "two distinct live PIDs for one image are still blocked with both IDs");
            child.StandardInput.Close();
            Test(child.WaitForExit(10000),"child exits before second scan");
            previous.Check(parent,psi.FileName,ports);
            previous.Match(ports);
            Test(!previous.Blocked&&previous.Pid==parent.Id,"exited process does not block replacement image");
          }
          Test(watcher != null && child.WaitForExit(10000),"observe exact process by start time before it exits");
        }
        Test(Service.ReadExit(watcher)==37,"retain nonzero exit code after original handle is closed");
      } finally { if (watcher != null) watcher.Dispose(); }
      string ini = Path.Combine(path,"launcher.ini");
      File.WriteAllText(ini,"# keep\r\nclient=게임=한글.exe\r\nbackground=그림.jpg\r\nserver=worldserver.exe\r\nserver=old\r\nextra=1\r\n",new UTF8Encoding(true));
      ServerFiles.SaveIni(ini,null);
      var values = ServerFiles.Settings(ini);
      Test(values["server"] == ServerFiles.World && File.ReadAllLines(ini).Count(line=>line.StartsWith("server=")) == 1,"legacy and duplicate server keys");
      Test(values["client"] == "게임=한글.exe" && values["background"] == "그림.jpg" && values["extra"]=="1" && File.ReadAllText(ini).Contains("# keep"),"preserve client, background, comments and unknown settings");
      string sha = ServerFiles.Hash(ini);
      ServerFiles.SaveIni(ini,null);
      Test(sha == ServerFiles.Hash(ini),"repeated INI update is stable");
      ServerFiles.SaveIni(ini,@"D:\게임 폴더\Wow-64.exe");
      values = ServerFiles.Settings(ini);
      Test(values["client"] == @"D:\게임 폴더\Wow-64.exe" && values["background"] == "그림.jpg" && values["server"] == ServerFiles.World,"changing client preserves other settings");
      string rep = Path.Combine(path,"Repack");
      Directory.CreateDirectory(rep);
      File.WriteAllText(Path.Combine(rep,"worldserver.exe"),"placeholder");
      Test(ServerFiles.CheckWorld(rep)!=null,"missing patched file blocks startup despite original name");
      string fake = Path.Combine(rep,ServerFiles.World);
      File.WriteAllText(fake,"incorrect file");
      Test(ServerFiles.CheckWorld(rep)!=null,"different SHA-256 rejected");
      Test(!ServerFiles.KnownMapBuild(fake,"C20B0AD6"+new string('0',56)),"map rejects a matching prefix without a full digest match");
      Test(!ServerFiles.KnownMapBuild(Path.Combine(rep,"worldserver.exe"),ServerFiles.PatchedHash),"map rejects a renamed build");
      Test(!ServerFiles.KnownMapBuild(fake,ServerFiles.BeforeShutdownFix),"map requires the repaired build for patched file");
      Test(ServerFiles.PatchedHash=="C20B0AD6FCF63C1A05463C241F000FDBF89333BAF7CCF0E5E5CDC60F7E5C59B8","exact repaired world file identifier");
      var db = new ServerRuntime(root);
      Test(db.Problem==null && db.WorldProblem==null,"target files and local DB settings");
      Test(db.World.PathName==Path.Combine(root,"Repack",ServerFiles.World),"exact world target and working directory");
      Test(ServerFiles.KnownMapBuild(db.World.PathName,ServerFiles.Hash(db.World.PathName)),"known live map build");
      Test(!ServerFiles.SamePath(rep,rep+"-old") && ServerFiles.SamePath(rep,rep.ToLowerInvariant()),"directory comparison excludes similar path prefixes");
      var l = new TcpListener(IPAddress.Loopback,0);
      l.Start();
      try {
        int port = ((IPEndPoint)l.LocalEndpoint).Port;
        var listeners = TcpOwners.Listeners();
        int pid = Process.GetCurrentProcess().Id;
        Test(listeners.ContainsKey(port) && listeners[port].Contains(pid),"IPv4 listener ownership");
        var service = new Service("test",db.World.PathName,rep,port);
        service.Match(listeners);
        Test(service.Blocked && !service.Ready && service.Other==pid,"foreign port is a conflict");
        service.Reset();
        service.Pid = pid;
        service.Match(listeners);
        Test(service.Ready,"matching owner is ready");
        Test(service.Current()==null,"refuse a PID that does not match executable and start time");
        service.Reset();
        service.Pid=pid;
        service.Match(new Dictionary<int,HashSet<int>>());
        Test(service.State==ServiceState.Starting,"process without listener is still starting");
        db.World.Port=port;
        db.Poll();
        Test(db.World.Blocked && db.Conflict && !db.Ready,"full scan rejects foreign world port");
        bool rejected = false;
        try { db.Start(db.World); } catch (InvalidOperationException) { rejected = true; }
        Test(rejected,"start blocked before launching when another PID owns port");
      } finally { l.Stop(); }
      if (Socket.OSSupportsIPv6) {
        l = new TcpListener(IPAddress.IPv6Loopback,0); l.Start();
        try {
          int port = ((IPEndPoint)l.LocalEndpoint).Port;
          Test(TcpOwners.Listeners()[port].Contains(Process.GetCurrentProcess().Id),"IPv6 listener ownership");
        } finally { l.Stop(); }
      }
      File.WriteAllText(Path.Combine(rep,"authserver.conf"),"RealmServerPort = 13724\nLoginDatabaseInfo=\"127.0.0.1;13306;test;;auth\"\n");
      string conf = Path.Combine(rep,"worldserver.conf");
      File.WriteAllText(conf,"  # worldserver test\n LoginDatabaseInfo = \"127.0.0.1;13306;test;;auth\" # example\nWorldServerPort=18085 # note\n");
      string m = Path.Combine(path,"Database","_Server","mysql");
      Directory.CreateDirectory(Path.Combine(m,"data","mysql"));
      Directory.CreateDirectory(Path.Combine(m,"bin"));
      foreach (string name in new[]{"mysqld.exe","mysql.exe","mysqladmin.exe"}) File.WriteAllText(Path.Combine(m,"bin",name),"test");
      File.WriteAllText(Path.Combine(rep,"authserver.exe"),"test");
      var test = new ServerRuntime(path);
      Test(test.Problem==null && test.Sql.Port==13306 && test.Auth.Port==13724 && test.World.Port==18085,"configured ports, whitespace and inline comments");
      Test(test.Issue!=null && test.WorldProblem!=null,"invalid local build has an actionable error");
      File.AppendAllText(conf,"WorldServerPort=13306\n");
      test.Reload(false);
      Test(test.Problem!=null,"duplicate service port rejected");
      File.AppendAllText(conf,"WorldServerPort=18085\nLoginDatabaseInfo=\"remote.invalid;13306;test;;auth\"\n");
      test.Reload(false);
      Test(test.Problem!=null && test.DbInfo==null,"non-local DB rejected without opening a connection");
      DateTime now = DateTime.UtcNow;
      Test(test.WorldExitProblem(now,0)!=null,"missing completion marker never counts as success");
      var logPath=Path.Combine(rep,"Server.log");
      File.WriteAllText(logPath,"Halting process...\r\n");
      Test(test.WorldExitProblem(now,0)==null,"clean shutdown with log marker and zero exit code");
      Test(test.WorldExitProblem(now,1)!=null,"nonzero exit code rejected");
      string interrupted=test.WorldExitProblem(now,unchecked((int)0xC000013A));
      Test(interrupted!=null&&interrupted.Contains("0xC000013A")&&interrupted.Contains("종료 신호"),
        "control interrupt is distinct from a clean shutdown or an application crash");
      Test(File.ReadAllText(test.ExitLog).Contains("STATUS_CONTROL_C_EXIT"),"preserve the actual control exit status");
      Test(test.WorldExitProblem(now,null)!=null,"missing exit status is never proof of clean shutdown");
      Test(test.WorldExitProblem(now,unchecked((int)0xC0000374)).Contains("0xC0000374"),"heap failure after Halting remains visible");
      Test(File.ReadAllText(test.ExitLog).Contains("0xC0000374"),"persist native exit status in hexadecimal");
      File.WriteAllText(logPath,"Unit 26125 is in controlled list of 0 when removed from world\r\nIn funtion: Unit::RemoveFromWorld\r\nHalting process...\r\n");
      Test(test.WorldExitProblem(now,0)!=null,"detect pet assertion even without a dump");
      File.WriteAllText(logPath,"Halting process...\r\n");
      string crashDir=Path.Combine(rep,"Crashes");
      Directory.CreateDirectory(crashDir);
      string crashFile=Path.Combine(crashDir,"rev_worldserver_patched.exe_[test].txt");
      File.WriteAllText(crashFile,"test");
      File.SetLastWriteTimeUtc(crashFile,now.AddMinutes(-3));
      Test(test.WorldExitProblem(now,0)==null,"stale crash files do not affect new session");
      var crashLog=Path.ChangeExtension(crashFile,".server.log");
      File.WriteAllText(crashLog,"crash marker");
      File.SetLastWriteTimeUtc(crashLog,now.AddSeconds(1));
      Test(test.WorldExitProblem(now,0)!=null,"crash server log alone must be reported");
      File.SetLastWriteTimeUtc(crashLog,now.AddMinutes(-3));
      File.SetLastWriteTimeUtc(crashFile,now.AddSeconds(1));
      File.AppendAllText(logPath,"Unrelated content\r\nUnit 416 is in controlled list of 0 when removed from world\r\nIn funtion: Unit::RemoveFromWorld\r\n");
      Test(test.WorldExitProblem(now,0)!=null,"new crash detected even with zero code and normal log marker");
      Test(File.Exists(test.ExitLog) && File.ReadAllText(test.ExitLog).Contains(Path.GetFileName(crashFile)),"persist crash reference across restarts");
      Test(!File.ReadAllText(test.ExitLog).Contains("Unrelated content") && File.ReadAllText(test.ExitLog).Contains("Unit::RemoveFromWorld"),"persist only shutdown diagnostics");
      File.WriteAllText(logPath,"new session");
      Test(File.ReadAllText(test.ExitLog).Contains("Unit 416"),"preserve previous error even if Server.log is overwritten");
      Test(ChatOverlay.ChatOptions.Valid("달빛_12")&&!ChatOverlay.ChatOptions.Valid("1달빛")&&!ChatOverlay.ChatOptions.Valid("달빛 #"),"chat nickname checks");
      Test(ChatOverlay.Cloud.ValidText("안녕하세요!")&&!ChatOverlay.Cloud.ValidText("a\nb")&&!ChatOverlay.Cloud.ValidText(new string('a',201)),"single line chat length and controls");
      var guard=new ChatOverlay.RepeatGuard();
      Test(guard.Check("one","Hi 게임",false,true)==0 && guard.Check("one","h i게임",false,true)>0 &&
           guard.Check("two","Hi 게임",false,true)==0,"duplicate protection respects identity");
      var box=new ChatOverlay.LayoutBox();
      Test(box.Valid(),"default chat layout");box.Width=47;
      Test(!box.Valid(),"icon size never replaces restored chat bounds");
      Test(ChatOverlay.Appearance.Key("first")!=ChatOverlay.Appearance.Key("second"),"block IDs use full identity");
      string launcher=Path.Combine(build,"판다리아 통합 런처.exe");
      var a=Assembly.Load(File.ReadAllBytes(launcher));
        foreach(var id in new[]{"dungeon.png","raid.png","brand-ko.png","chat-art.png"}){
          using(var image=a.GetManifestResourceStream(id)){
            Test(image!=null&&image.Length>8,"packaged UI artwork "+id);
            using(var bitmap=Image.FromStream(image))Test(bitmap.Width>0&&bitmap.Height>0,"packaged UI image decodes "+id);
          }
        }
      var visible=new Dictionary<string,string>{{"peer","peer"}};
      Test(ChatOverlay.Cloud.Active("peer",1000,1000,null),"presence boundary includes fresh peer");
      Test(!ChatOverlay.Cloud.Active("peer",999,1000,null),"initial stale snapshot ignored");
      Test(!ChatOverlay.Cloud.Active("other",999,1000,visible),"grace is identity specific");
      Test(ChatOverlay.Cloud.Active("peer",1000,16000,visible),"15 second presence grace");
      Test(!ChatOverlay.Cloud.Active("peer",1000,16001,visible),"expired peer removed");
      var jsonView=new System.Web.Script.Serialization.JavaScriptSerializer();
      var profile=jsonView.Deserialize<ChatOverlay.Appearance>("{\"Opacity\":85,\"Game\":{\"Width\":568}}");
      Test(profile.FontSize==13&&!profile.Game.Locked&&profile.Opacity==85,"legacy overlay profile defaults");
      profile.Game.Locked=true;profile.FontSize=24;
      profile=jsonView.Deserialize<ChatOverlay.Appearance>(jsonView.Serialize(profile));
      Test(profile.FontSize==24&&profile.Game.Locked&&!profile.Desktop.Locked,"separate game lock and shared font size");
      Test(!profile.Dock&&profile.Docked.X<0&&profile.Docked.Valid(),"docked chat is opt in and keeps its own bounds");
      var frame=ChatOverlay.Overlay.DockFrame(new Size(1152,768));
      Test(frame.X<=5&&frame.Right>=467&&frame.Top<=492&&frame.Bottom>=667&&frame.Bottom<680,"docked view covers the default chat frame");
      foreach(var size in new[]{new Size(800,600),new Size(1920,1080),new Size(3840,2160)}){
        frame=ChatOverlay.Overlay.DockFrame(size);
        Test(new Rectangle(Point.Empty,size).Contains(frame)&&frame.Width>=380&&frame.Height>=250,"docked view fits "+size.Width);
      }
      frame=ChatOverlay.Overlay.DockFrame(new Size(1920,1009));
      Test(frame.X<=7&&frame.Right>=780&&frame.Right<800&&frame.Top<=650&&frame.Bottom>=877&&frame.Bottom<890,"docked view covers the wide screen chat frame");
      CheckWhisper();
      using(var face=ChatOverlay.GameChatFont.Load(null))
      using(var font=face.Create(13))
        Test(!face.Loaded && font.Size==13 && font.Bold,"game font unavailable keeps existing fallback");
      Test(!a.GetManifestResourceNames().Any(n=>n.EndsWith(".ttf",StringComparison.OrdinalIgnoreCase)),"game font not bundled");
      CheckDbRepair();
      CheckChannelLog();
      Test(a.GetName().Version.ToString()=="3.9.17.0","integrated launcher version");
      foreach(var f in new[]{"area","family","ko_patch_81","ko_patch_81_reward_text","ko_more","ko_full","system_ko","pets_ko","rest_ko","ko_bot_names","botfix","bot_zones","bot_guilds","bot_guilds2","auction","auction_world","gm_island","gm_island_off","gm_island_check","worldserver","authserver","my","list"})
        Test(Embedded(a,f).Length>0,"embedded "+f);
      var entries=Encoding.UTF8.GetString(Embedded(a,"list")).Split('\n');
      Test(entries.Any(x=>x.Contains("/BotChatKR.toc|")) && entries.Any(x=>x.Contains("/GMminibar-LoA.toc|")) && entries.Any(x=>x.Contains("/MoP_BotControl_KR.toc|")),"three addon descriptors embedded");
      foreach(var folder in new[]{"MoP_BotControl_KR","BotChatKR","GMminibar-LoA"}){
        var files=entries.Where(x=>x.StartsWith("A/"+folder+"/")).Select(x=>x.Substring(2).Split('|')).ToDictionary(x=>x[0],x=>Embedded(a,x[1]));
        var toc=Encoding.UTF8.GetString(files[folder+"/"+folder+".toc"]);
        Test(toc.Contains("## Version: "+(folder=="BotChatKR"?"5.5.0":folder=="GMminibar-LoA"?"1.2.9":"1.6.0")),"bundled addon version "+folder);
        var refs=toc.Split('\n').Select(x=>x.Trim().Replace('\\','/')).Where(x=>x.EndsWith(".lua")).ToArray();
        Test(refs.Length==files.Count-1&&refs.Distinct().Count()==refs.Length&&refs.All(x=>files.ContainsKey(folder+"/"+x)),"all referenced scripts "+folder);
        foreach(var pair in files)Test(File.ReadAllBytes(Path.Combine("addons",pair.Key.Replace("GMminibar-LoA","GMminibar-EmuCoach"))).SequenceEqual(pair.Value),"bundle matches source "+pair.Key);
      }
      Test(entries.All(x=>!x.StartsWith("R/")),"no secondary legacy launcher");
      Test(new[]{"Shutdown81.r1","koKR.list","Client18414.list"}.All(name=>a.GetManifestResourceNames().Contains(name)),"patch and both Korean client verification lists available");
      using(var nativeList=new StreamReader(a.GetManifestResourceStream("Client18414.list"),Encoding.UTF8)){
        var records=nativeList.ReadToEnd().Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
        Test(records.Length==69&&records.Count(x=>x.StartsWith("tool|"))==13&&records.Count(x=>x.StartsWith("bin|"))==23&&
          records.Count(x=>x.StartsWith("data|"))==31&&records.Count(x=>x.StartsWith("prefs|"))==2&&records.All(x=>x.Split('|').Length==4),
          "client tool and game pins embedded, no game payload");
      }
      Test(!a.GetManifestResourceNames().Any(x=>new[]{".gguf",".mpq",".exe",".7z",".zip"}.Contains(Path.GetExtension(x).ToLowerInvariant())),"no model, game or server packages inside");
      BindingFlags flags=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
      var opt=a.GetType("WorldOptions",true);
      var lang=a.GetType("Language",true);
      var discover=a.GetType("Discovery",true);
      var core=a.GetType("Core",true);
      var zip=a.GetType("Install").GetMethod("ExtractZip",flags);
      var work=Activator.CreateInstance(a.GetType("WorkReport"),true);
      var c=Activator.CreateInstance(core,true);
      BindingFlags inst=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
      var channelType=a.GetType("E81Channel",true);
      var statusType=a.GetType("ReleaseStatus",true);
      var infoType=a.GetType("E81Info",true);
      foreach(var botId in new[]{"control","chat","gm"}){
        var chan=channelType.GetMethod("For",flags).Invoke(null,new object[]{botId});
        var state=Activator.CreateInstance(statusType,true);
        var meta=Activator.CreateInstance(infoType,true);
        var oldBot=new Version(botId=="gm"?"1.2.1":botId=="control"?"1.1.1":"5.1.4");
        var newBot=new Version(botId=="gm"?"1.2.9":botId=="control"?"1.6.0":"5.5.0");
        meta.GetType().GetField("Version",inst).SetValue(meta,oldBot);
        statusType.GetField("Channel",inst).SetValue(state,chan);
        statusType.GetField("Info",inst).SetValue(state,meta);
        statusType.GetField("Installed",inst).SetValue(state,oldBot);
        Func<string,bool> readBool=name=>(bool)statusType.GetProperty(name,inst).GetValue(state,null);
        Func<Version> readTarget=()=>(Version)statusType.GetProperty("Target",inst).GetValue(state,null);
        Test(readBool("Bundled")&&!readBool("Pending")&&readTarget()==newBot,"offline bundle offered manually "+botId);
        statusType.GetField("Issue",inst).SetValue(state,"검증 실패");
        Test(!readBool("Bundled")&&!readBool("Available"),"signature error cannot select embedded fallback "+botId);
        statusType.GetField("Issue",inst).SetValue(state,null);
        statusType.GetField("Confirmed",inst).SetValue(state,true);
        Test(readTarget()==oldBot&&!readBool("Bundled"),"do not silently substitute confirmed payload "+botId);
        statusType.GetField("Confirmed",inst).SetValue(state,false);
        statusType.GetField("Installed",inst).SetValue(state,new Version(90,0,0));
        Test(!readBool("Available"),"preserve future client "+botId);
      }
      CheckIsland(a,core);
      var typeHub=a.GetType("Hub",true);
      var typeMain=a.GetType("Main",true);
      var accountType=a.GetType("AccountStore",true);
      var accountView=a.GetType("AccountDialog",true);
      var model=a.GetType("AccountInfo",true);
      Test((int)accountType.GetField("MiniBar",flags).GetRawConstantValue()==7,"EmuCoach 8.1 GM Mini Bar security");
      Func<string,bool> validName=s=>(bool)accountType.GetMethod("Valid",flags).Invoke(null,new object[]{s});
      Test(validName("Panda")&&validName("Panda12345678901")&&!validName("Panda123456789012")&&!validName("홍길동")&&!validName("A\\n")&&!validName("x'"),"account input format, max length and complete matching");
      Test(typeMain.GetMethod("GmSql",inst)==null&&typeMain.GetMethod("ManageAccount",inst)!=null,"no old silent privilege elevation");
      using(var ui=(IDisposable)Activator.CreateInstance(accountView,inst,null,new object[]{path},null)){
        var role=accountView.GetField("role",inst).GetValue(ui);
        var save=accountView.GetField("save",inst).GetValue(ui);
        var entry=Activator.CreateInstance(model,true);
        Action display=()=>accountView.GetMethod("Display",inst).Invoke(ui,new[]{entry});
        var enabled=save.GetType().GetProperty("Enabled",inst);
        var toggle=role.GetType().GetProperty("Checked",inst);
        Func<string> text=()=>(string)save.GetType().GetProperty("Text",inst).GetValue(save,null);
        Test(Repaints((CheckBox)role),"GM checkbox discards previous content");
        model.GetField("Name",inst).SetValue(entry,"PANDA");
        display();
        Test(!(bool)toggle.GetValue(role,null)&&!(bool)enabled.GetValue(save,null),"new account is ordinary until explicitly changed");
        model.GetField("Id",inst).SetValue(entry,1u);display();
        toggle.SetValue(role,true,null);
        Test(((Control)accountView.GetField("existing",inst).GetValue(ui)).Controls.Cast<Control>().Any(controlItem=>controlItem.AccessibleName=="로그인 점검"&&controlItem.Enabled),"existing account exposes login diagnostic");
        Test(text()=="GM 권한 부여"&&(bool)enabled.GetValue(save,null),"existing account promotion control");
        model.GetField("Global",inst).SetValue(entry,9);
        model.GetField("Worlds",inst).SetValue(entry,1);display();
        var limitRole=(Control)accountView.GetField("limitRole",inst).GetValue(ui);
        Test(limitRole.Enabled,"explicit admin conversion available");
        model.GetField("Online",inst).SetValue(entry,true);display();
        Test(!limitRole.Enabled,"do not convert online administrator");
        model.GetField("Online",inst).SetValue(entry,false);
        model.GetField("Worlds",inst).SetValue(entry,2);display();
        Test(!limitRole.Enabled,"do not convert global multi-realm administrator");
        model.GetField("Worlds",inst).SetValue(entry,1);display();
        Test((bool)toggle.GetValue(role,null)&&!(bool)enabled.GetValue(save,null),"do not silently lower an existing administrator");
        toggle.SetValue(role,false,null);
        Test(text()=="GM 권한 회수"&&(bool)enabled.GetValue(save,null),"uncheck to prepare an explicit revocation");
      }
      discover.GetField("Root",flags).SetValue(null,path);
      using(var owner=(IDisposable)Activator.CreateInstance(typeMain,true)){
        Test(a.GetManifestResourceNames().Contains("brand-ko.png"),"embedded Korean parchment logo");
        var monitorButtons=(Array)typeMain.GetField("links",inst).GetValue(owner);
        Test(monitorButtons.GetValue(2)!=null&&monitorButtons.GetValue(3)!=null,"XP and bots are accessible buttons");
        var selectedClientField=typeMain.GetField("client",inst);
        object previousClient=selectedClientField.GetValue(owner);
        try{
          string folder=Path.Combine(path,"route-test");
          string clientPath=Path.Combine(folder,"Wow-64.exe");
          string settingsPath=Path.Combine(folder,@"WTF\Config.wtf");
          Directory.CreateDirectory(Path.GetDirectoryName(settingsPath));
          File.WriteAllBytes(clientPath,new byte[0]);
          string wtf="SET realmlist \"127.0.0.1\"\r\nSET accountName \"PRIVATE_MARKER\"\r\n";
          File.WriteAllText(settingsPath,wtf);
          selectedClientField.SetValue(owner,clientPath);
          object[] stateArgs={null,null};
          string clip=(string)typeMain.GetMethod("ConnectionOverview",inst).Invoke(owner,stateArgs);
          string shown=(string)stateArgs[1];
          Test(shown.Contains(@"WTF\Config.wtf")&&shown.Contains("127.0.0.1")&&clip.Contains("realmlist")&&
            !clip.Contains(".wtf")&&!clip.Contains("127.0.0.1")&&!clip.Contains(path)&&
            !(shown+clip).Contains("PRIVATE_MARKER")&&File.ReadAllText(settingsPath)==wtf,
            "F5 shows the selected local config and keeps addresses, names and files out of support copy");
        }finally{selectedClientField.SetValue(owner,previousClient);}
        using(var h=(IDisposable)Activator.CreateInstance(typeHub,inst,null,new object[]{owner,0},null)){
          Func<string,object> field=name=>typeHub.GetField(name,inst).GetValue(h);
          Func<string[],HashSet<string>> choose=ids=>(HashSet<string>)core.GetField("On",inst).GetValue(typeHub.GetMethod("ReleaseJob",inst).Invoke(h,new object[]{ids,work}));
          var repair=(CheckBox)field("repair");
          var quick=(CheckBox)field("quickRepair");
          Test(repair.Checked&&quick.Checked,"addon repair initially selected");
          Test(Repaints(quick)&&Repaints(repair),"checked repair rows erase previous pixels");
          quick.Checked=false;
          Test(!repair.Checked&&Repaints(quick)&&Repaints(repair),"unchecked repair rows synchronized and repainted");
          repair.Checked=true;
          Test(quick.Checked,"updates selection also changes easy install");
          foreach(string list in new[]{"compact","releaseChoices"}){
            var rows=(System.Collections.IDictionary)field(list);
            Test(rows.Count==5&&new[]{"launcher","gm","chat","ko","control"}.All(rows.Contains),"five channels in "+list);
          }
          Test((bool)field("easy")&&field("serverRow")!=null&&field("clientRow")!=null,"easy setup exposes server and game cards");
          var presence=field("presence");
          var ko=presence.GetType().GetField("Korean",inst);
          ko.SetValue(presence,Enum.Parse(ko.FieldType,"No"));
          Test((bool)typeHub.GetProperty("RequiredKo",inst).GetValue(h,null),"absent Korean patch mandatory in easy setup");
          Test(new[]{"world","ko","guild","zones","ah","botfix","names"}.All(choose(new[]{"ko"}).Contains),"Korean install includes world, bot names, fixes, guilds, zones and auction");
          Test(!choose(new[]{"gm"}).Contains("chat")&&!choose(new[]{"chat"}).Contains("gm"),"addon selection stays independent");
          Test(choose(new[]{"control"}).Contains("control")&&!choose(new[]{"control"}).Overlaps(new[]{"gm","chat","ko","ai"}),"bot control alone plus the existing easy-mode connection setup");
          foreach(int i in new[]{1,2,7}){
            typeHub.GetMethod("ShowPage",inst).Invoke(h,new object[]{i});
            Test((bool)field("easy"),"no duplicate page "+i);
          }
          typeHub.GetMethod("ShowPage",inst).Invoke(h,new object[]{3});
          var ed=(System.Collections.IDictionary)field("editors");
          var typeBox=(ComboBox)ed["GameType"];
          var captions=typeBox.Parent.Controls.OfType<Label>().ToArray();
          Test(captions.Length==2&&captions.All(label=>label.Right+8<=typeBox.Left),
            "server type title and help leave the full selector clickable");
          Test(!typeBox.Enabled&&typeBox.Text=="확인 불가","missing server type remains visible and read only");
          File.AppendAllText(conf,"GameType = 1\n"); // only the isolated test config
          typeHub.GetMethod("LoadValues",inst).Invoke(h,null);
          Test(typeBox.Enabled&&typeBox.Text=="전쟁 (PvP)"&&typeBox.Items.Count==6&&typeBox.Items.Cast<string>().All(name=>
            TextRenderer.MeasureText(name,typeBox.Font,Size.Empty,TextFormatFlags.SingleLine|TextFormatFlags.NoPadding).Width<=typeBox.Width-35),
            "all server type values fit the closed selector");
          Test(field("aiEnabled")!=null&&ed.Contains("Rate.XP.Kill")&&ed.Contains("PlayerBots.PlayerbotAmount")&&ed.Contains("AllowTwoSide.Interaction.Group"),"world page owns AI, party, XP and bot settings");
          var unchanged=File.ReadAllBytes(conf);
          foreach(string key in new[]{"Rate.XP.Kill","PlayerBots.PlayerbotAmount","PlayerBots.AI.Enabled"})
            typeHub.GetMethod("FocusField",inst).Invoke(h,new object[]{key});
          typeBox.SelectedIndex=0;
          var draft=(System.Collections.IDictionary)field("draft");
          Test((string)draft["GameType"]=="0","server type selection changes the draft");
          typeBox.SelectedIndex=1;
          Test(!draft.Contains("GameType"),"returning to the current server type clears its draft");
          typeHub.GetMethod("WorldTab",inst).Invoke(h,new object[]{true});
          Test(Repaints((CheckBox)field("onlyChanges")),"world changes filter repaints its background");
          Test(File.ReadAllBytes(conf).SequenceEqual(unchanged),"quick links and selection never commit a setting");
          typeHub.GetMethod("ShowPage",inst).Invoke(h,new object[]{6});
          Test(!(bool)field("easy")&&!(bool)typeHub.GetProperty("RequiredKo",inst).GetValue(h,null),"manual updates retain independent selection");
        }
      }
      discover.GetField("Root",flags).SetValue(null,null);
      var selected=(HashSet<string>)core.GetField("On",inst).GetValue(c);
      var newconf=core.GetMethod("NewConf",inst);
      string t="# my comment\r\n[worldserver]\r\n  GameType   = 1   # pvp\r\nPlayerBots.PlayerbotAmount = 411\r\nDBC.Locale = 0\r\nRealmZone = 1\r\n";
      string r=(string)newconf.Invoke(c,new object[]{"worldserver",t});
      Test(r==t,"unselected changes preserve comments and every value");
      selected.Add("ai");r=(string)newconf.Invoke(c,new object[]{"worldserver",t});
      Test(r==t,"never activate AI before model verification");
      core.GetField("ModelVerified",inst).SetValue(c,true);
      r=(string)newconf.Invoke(c,new object[]{"worldserver",t});
      Test(r.StartsWith(t)&&r.Contains("PlayerBots.AI.Enabled = 1")&&r.Contains("kanana-1.5-2.1b-instruct-Q4_K_M.gguf"),"AI-only change preserves locale and realm");
      Test((string)newconf.Invoke(c,new object[]{"worldserver",r})==r,"repeating AI merge is stable");
      selected.Clear();selected.Add("ko");
      r=(string)newconf.Invoke(c,new object[]{"worldserver",t});
      Test(r==t.Replace("DBC.Locale = 0","DBC.Locale = 1").Replace("RealmZone = 1","RealmZone = 6")+"StrictPlayerNames = 0\r\n","Korean patch preserves personal settings and comments");
      var korean=opt.GetMethod("KoreanNames",flags);
      string locked="RealmZone = 2 # zone\r\nStrictPlayerNames = 1   # Latin only\r\nMinPlayerName = 2\r\nGameType = 1\r\n";
      var unlocked=(string)korean.Invoke(null,new object[]{locked});
      Test(unlocked==locked.Replace("RealmZone = 2","RealmZone = 6").Replace("StrictPlayerNames = 1","StrictPlayerNames = 0"),"Korean names on by default without changing other realm settings");
      Test((string)korean.Invoke(null,new object[]{unlocked})==unlocked,"name defaults are idempotent");
      Test(((string)korean.Invoke(null,new object[]{"RealmZone=1\nRealmZone=5\nStrictPlayerNames=1\n"}))=="RealmZone=6\nRealmZone=6\nStrictPlayerNames=0\n","duplicate name restrictions normalized");
      string sample="SET locale \"enUS\"\r\nSET realmlist \"example.invalid\"\r\nSET gxWindow \"1\"\r\n";
      var cfg=lang.GetMethod("Config",flags);
      string output=(string)cfg.Invoke(null,new object[]{sample,true,true,3724});
      Test(output==sample.Replace("enUS","koKR").Replace("example.invalid","127.0.0.1")+"SET installLocale \"koKR\"\r\n","game locale, missing install locale and local realmlist");
      Test((string)cfg.Invoke(null,new object[]{output,true,true,3724})==output,"repeating the client update is stable");
      Test((string)cfg.Invoke(null,new object[]{sample,false,false,3724})==sample,"client keeps all unselected settings");
      Test(((string)cfg.Invoke(null,new object[]{sample,false,true,13724})).Contains("127.0.0.1:13724"),"nonstandard login port retained");
      var itemType=lang.GetNestedType("Item",BindingFlags.NonPublic);
      var item=Activator.CreateInstance(itemType,true);
      var example=Path.Combine(path,"locale-read-test.bin");
      File.WriteAllText(example,"shared file",new UTF8Encoding(false));
      itemType.GetField("Name",inst).SetValue(item,Path.GetFileName(example));
      itemType.GetField("Size",inst).SetValue(item,new FileInfo(example).Length);
      itemType.GetField("Hash",inst).SetValue(item,ServerFiles.Hash(example));
      using(var hold=new FileStream(example,FileMode.Open,FileAccess.ReadWrite,FileShare.Read)) {
        Test((bool)lang.GetMethod("Matches",flags).Invoke(null,new object[]{path,item,true}),"read-only audit respects an open game data file");
        bool blockedWrite=false;
        try{lang.GetMethod("Matches",flags).Invoke(null,new object[]{path,item,false});}catch(TargetInvocationException x){blockedWrite=x.InnerException is IOException;}
        Test(blockedWrite,"exclusive verification still refuses active write handles");
      }
      string wf=Path.Combine(path,"Config.wtf");
      foreach(bool bom in new[]{false,true}){
        File.WriteAllText(wf,sample,new UTF8Encoding(bom));
        var b=(byte[])opt.GetMethod("Bytes",flags).Invoke(null,new object[]{wf,output});
        Test(Encoding.UTF8.GetString(b)==(bom?"\uFEFF":"")+output,"preserve first character and UTF-8 BOM "+bom);
      }
      var change=opt.GetMethod("Change",flags);
      var edits=new Dictionary<string,string>{{"GameType","0"}};
      Test((string)change.Invoke(null,new object[]{t,edits})==t.Replace("= 1   #","= 0   #"),"config values preserve inline comments and spacing");
      foreach(var entry in new[]{new[]{"GameType","9"},new[]{"GameType","1\nWorldServerPort=1234"},new[]{"LoginDatabaseInfo","1"},new[]{"Rate.XP.Quest","-1"},new[]{"Rate.Drop.Money","104"},new[]{"MaxPlayerLevel","91"},new[]{"PlayerBots.PlayerbotAmount","8.4"},new[]{"PlayerBots.AI.Enabled","1"}}){
        edits.Clear();edits.Add(entry[0],entry[1]);bool blocked=false;
        try{change.Invoke(null,new object[]{t,edits});}catch(TargetInvocationException e){blocked=e.InnerException is InvalidDataException;}
        Test(blocked,"reject invalid value for "+entry[0]);
      }
      edits.Clear();edits.Add("StartPlayerLevel","70");edits.Add("MaxPlayerLevel","60");
      bool denied=false;
      try{change.Invoke(null,new object[]{t,edits});}catch(TargetInvocationException e){denied=e.InnerException is InvalidDataException;}
      Test(denied,"reject start level above maximum");
      string dataPath=Path.Combine(path,"한글 경로","공백","data");
      foreach(var cp in new[]{Encoding.UTF8,Encoding.GetEncoding(949)}) {
        string hex=BitConverter.ToString(cp.GetBytes(dataPath+"\\")).Replace("-","");
        var matches=core.GetMethod("MatchesData",flags);
        Test((bool)matches.Invoke(null,new object[]{hex,dataPath}),"verify Korean MySQL folder in "+cp.CodePage);
        Test(!(bool)matches.Invoke(null,new object[]{hex,dataPath+"-extra"}),"reject a nearby database in "+cp.CodePage);
      }
      Test((bool)discover.GetMethod("IsServer",flags).Invoke(null,new object[]{root}),"discover target server");
      Test((string)discover.GetMethod("Normalize",flags).Invoke(null,new object[]{Path.Combine(root,"Repack")})==root,"select repack subfolder");
      Test(!(bool)discover.GetMethod("ValidExe",flags).Invoke(null,new object[]{launcher}),"unrelated executable not accepted as a game");
      foreach(var unsafeName in new[]{"../oops.txt","/absolute.txt","file:stream","CON.txt","bad. /dir.txt",@"..\outside.txt"}){
        var target=Path.Combine(path,Guid.NewGuid().ToString("N"));Directory.CreateDirectory(target);
        bool prevented=false;
        using(var data=new MemoryStream()){
          using(var archive=new ZipArchive(data,ZipArchiveMode.Create,true))archive.CreateEntry(unsafeName);
          data.Position=0;
          try{zip.Invoke(null,new object[]{data,target,work});}catch(TargetInvocationException e){prevented=e.InnerException is InvalidDataException;}
        }
        Test(prevented,"reject unsafe ZIP entry "+unsafeName);
      }
      var dest=Path.Combine(path,"게임 ZIP 검사");Directory.CreateDirectory(dest);
      using(var data=new MemoryStream()){
        using(var archive=new ZipArchive(data,ZipArchiveMode.Create,true)){
          var e=archive.CreateEntry("Client/Data/한글.txt");using(var stream=e.Open())stream.WriteByte(42);
        }
        data.Position=0;zip.Invoke(null,new object[]{data,dest,work});
        Test(File.ReadAllBytes(Path.Combine(dest,"Client","Data","한글.txt"))[0]==42,"ZIP unpack and Korean paths");
      }
      var undo=Activator.CreateInstance(a.GetType("Snapshot"),inst,null,new object[]{path,null},null);
      string sampleFile=Path.Combine(path,"example.conf");File.WriteAllText(sampleFile,"before");
      var replace=undo.GetType().GetMethod("Replace",inst);
      replace.Invoke(undo,new object[]{sampleFile,Encoding.UTF8.GetBytes("after")});
      string restore=(string)undo.GetType().GetField("Where",inst).GetValue(undo);
      Test(File.ReadAllText(sampleFile)=="after"&&File.ReadAllText(Path.Combine(restore,"MOPPREMIUM","example.conf"))=="before","snapshot precedes atomic write");
      Test(!File.Exists(Path.Combine(path,"oops.txt"))&&!File.Exists(Path.Combine(path,"outside.txt")),"no test archive escapes staging folder");
      if(arg.Length==4){
        foreach(string name in new[]{"worldserver","authserver"}){
          string orig=File.ReadAllText(Path.Combine(arg[3],name+".conf"));
          bool stock=(bool)opt.GetMethod("IsStock",flags).Invoke(null,new object[]{name,orig});
          Test(stock,"stock config recognized for "+name);
          string kr=(string)newconf.Invoke(c,new object[]{name,orig});
          Test(kr.Contains("판다리아")||kr.Contains("서버"),"Korean configuration headings for "+name);
          Test(!kr.Contains("preserve-local-installation"),"replace all template credentials from original file");
          string temp=Path.Combine(path,name+".converted");File.WriteAllText(temp,kr);
          var oldSet=ServerFiles.Settings(Path.Combine(arg[3],name+".conf"));
          var newSet=ServerFiles.Settings(temp);
          Test(oldSet.All(kv=>kv.Key=="DBC.Locale"||kv.Key=="RealmZone"||kv.Key=="StrictPlayerNames"||newSet.ContainsKey(kv.Key)&&newSet[kv.Key]==kv.Value),"stock transformation retains all unrelated settings");
          Test((string)newconf.Invoke(c,new object[]{name,kr})==kr,"stock upgrade can be repeated");
        }
      }
      Console.WriteLine("PASS  " + count + " checks");
      return 0;
    } catch (Exception x) { Console.Error.WriteLine(x); return 1; }
  }
}
