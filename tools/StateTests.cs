using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

partial class ReleaseTests {
  static bool IoBlocked(Action fn){
    try{fn();return false;}
    catch(InvalidDataException){return true;}catch(IOException){return true;}
  }
  // Self-contained PE fixtures. No game binaries are copied into source or launched.
  static void Wow32Tests(string scratch){
    string root=Directory.CreateDirectory(Path.Combine(scratch,"wow-pick")).FullName;
    string dir=Directory.CreateDirectory(Path.Combine(root,"한글판 18414")).FullName;
    string data=Directory.CreateDirectory(Path.Combine(dir,"Data")).FullName;
    string wow=Path.Combine(dir,"Wow.exe"),other=Path.Combine(dir,"Wow-64.exe");
    using(var compiler=System.CodeDom.Compiler.CodeDomProvider.CreateProvider("CSharp")){
      Action<string,string> stub=(name,arch)=>{
        var options=new System.CodeDom.Compiler.CompilerParameters {
          GenerateExecutable=true,OutputAssembly=name,CompilerOptions="/platform:"+arch
        };
        var compiled=compiler.CompileAssemblyFromSource(options,
          "[assembly:System.Reflection.AssemblyFileVersion(\"5.4.8.18414\")] class Fixture {static void Main(){}}");
        if(compiled.Errors.HasErrors)throw new Exception("Could not compile test PE: "+compiled.Errors[0].ErrorText);
      };
      stub(other,"x64");
      Test(Discovery.KnownClient(other)&&!Discovery.ValidExe(other)&&Discovery.GameFolder(dir),
           "recognize other processes but never launch the x64 image");
      Test(Discovery.ClientAt(dir)==null&&IoBlocked(()=>GameBinary.LaunchInfo(other))&&
           IoBlocked(()=>Discovery.InFolder(false,dir,new WorkReport())),"no fallback for a 64-only folder");
      File.Copy(other,wow);
      Test(!Discovery.ValidExe(wow)&&IoBlocked(()=>GameBinary.LaunchInfo(wow)),"a renamed x64 executable is not x86");
      File.Delete(wow);
      stub(wow,"x86");
    }
    foreach(string file in new[]{dir,wow,other,Path.Combine(dir,"Wow-SF-64.exe"),Path.Combine(dir,"Mists of Pandaria.exe")}){
      var start=GameBinary.LaunchInfo(file);
      Test(Discovery.ClientAt(file)==wow&&start.FileName==wow&&start.WorkingDirectory==dir&&
           start.Arguments=="-noautolaunch64bit","same-folder Wow.exe only for "+Path.GetFileName(file));
    }
    Test(Discovery.FindIn(root,2)==wow&&Discovery.InFolder(false,data,new WorkReport()).Single()==wow&&
         Discovery.ClientAt(Path.Combine(dir,"unknown.exe"))==null,"scan, Data selection and unrelated files");
    string ini=Path.Combine(root,"launcher.ini"),saved=@"한글판 18414\Wow-64.exe";
    string original="# keep\nclient = \""+saved+"\"\r\nbackground=keep.png\n";
    File.WriteAllText(ini,original,new UTF8Encoding(true));
    var source=File.ReadAllBytes(ini);
    Test(!DirectInstall.MigrateGameLink(root,saved,wow)&&File.ReadAllBytes(ini).SequenceEqual(source),"incomplete data does not rewrite the link");
    foreach(string file in new[]{"base-Win.MPQ","expansion4.MPQ","world.MPQ","interface.MPQ"})
      using(var s=File.Create(Path.Combine(data,file)))s.SetLength(1048576);
    var running=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    Test(Discovery.OpenCandidates(null,new[]{other},new WorkReport(),running,3724).SequenceEqual(new[]{wow})&&
         running[wow].Contains("다른 파일 실행 중"),"running x64 shows the x86 sibling without claiming that Wow.exe is running");
    Test(Discovery.OpenCandidates(other,new[]{wow},new WorkReport(),running,3724).Length==0,
         "legacy link and x86 sibling are not separate game folders");
    Test(DirectInstall.MigrateGameLink(root,saved,wow)&&
         File.ReadAllBytes(ini).SequenceEqual(Encoding.UTF8.GetBytes("\uFEFF"+original.Replace("Wow-64.exe","Wow.exe"))),
         "migration preserves relative path, quotes, BOM, other keys and mixed newlines");
    Test(!DirectInstall.MigrateGameLink(root,saved,wow)&&DirectInstall.SameSavedClient(root,wow)&&
         File.ReadAllBytes(Directory.GetFiles(Path.Combine(root,"KO_Patch"),"launcher.ini",SearchOption.AllDirectories).Single()).SequenceEqual(source),
         "migration writes once and backs up the original exact INI");
    File.WriteAllText(ini,"client="+saved+"\nclient=another\\Wow-64.exe\n");
    Test(!DirectInstall.MigrateGameLink(root,saved,wow),"ambiguous settings are not overwritten");
    string cfg=TuningKeys.ConfigPath(wow);
    Directory.CreateDirectory(Path.GetDirectoryName(cfg));
    string localText="SET locale \"koKR\"\r\nSET realmlist \"127.0.0.1\"\r\nSET portal \"old.example.org\" # keep\r\nSET gxWindow \"1\"\r\n";
    File.WriteAllText(cfg,localText,new UTF8Encoding(true));
    var beforeConfig=File.ReadAllBytes(cfg);
    Test(ServerChoice.Selected(root,wow)==""&&RealmRoute.Requested(root)=="","no connection or invitation opt-in by default");
    foreach(var invalid in new[]{"","https://name.test","127.0.0.1","127.0.0.2:3724","localHost","0.0.0.0","bad..org","10.1.1.1:0","example.org:65536","300.1.2.3","example.org\nSET portal \"abc\"","a.com/","a.com: 3724","u:p@example.com","a.com:1:2"})
      Test(IoBlocked(()=>ServerChoice.Normalize(invalid)),"reject invalid login address "+invalid);
    Test(ServerChoice.Normalize(" GAME.Example.ORG:3724 ")=="game.example.org"&&ServerChoice.Normalize("192.168.1.6:23764")=="192.168.1.6:23764","normalize login addresses");
    Test(!RealmRoute.PublicV4("192.168.1.2")&&!RealmRoute.PublicV4("100.64.0.9")&&!RealmRoute.PublicV4("203.0.113.17")&&RealmRoute.PublicV4("8.8.8.8"),"lookup rejects nonpublic responses");
    Test(IoBlocked(()=>ServerChoice.Change(localText+"SET realmlist \"other.test\"\r\n","test.example",0)),"preserve conflicting configuration");
    var joinAddress=RealmRoute.Invitation("192.0.2.45",23764);
    ServerChoice.Save(root,wow,TuningKeys.ClientText(wow),"",joinAddress,3724);
    ServerChoice.Require(root,wow,joinAddress);
    var targetText=TuningKeys.ClientText(wow);
    Test(targetText.Contains("SET locale \"koKR\"")&&targetText.Contains("# keep")&&targetText.Contains("gxWindow")&&!targetText.Contains("portal")&&
      File.ReadAllBytes(cfg).Take(3).SequenceEqual(new UTF8Encoding(true).GetPreamble())&&
      Directory.GetFiles(Path.Combine(root,"KO_Patch"),"Config.wtf",SearchOption.AllDirectories).Any(x=>File.ReadAllBytes(x).SequenceEqual(beforeConfig)),
      "invitation applies only to login address with exact original backup, BOM and comments");
    Test(ServerChoice.Selected(root,other)==""&&IoBlocked(()=>ServerChoice.Save(root,wow,localText,"","",23764)),"isolate client choices and stale editor");
    File.WriteAllText(cfg,targetText.Replace("192.0.2.45","192.0.2.46"));
    Test(IoBlocked(()=>ServerChoice.Require(root,wow,joinAddress)),"do not launch after outside edit");
    ServerChoice.Save(root,wow,TuningKeys.ClientText(wow),joinAddress,"",23764);
    Test(ServerChoice.Selected(root,wow)==""&&GameConnection.Read(wow).Local(23764),"restore current nonstandard local login port");
    RealmRoute.Queue(root,"192.0.2.45");
    Test(RealmRoute.Requested(root)=="192.0.2.45"&&IoBlocked(()=>RealmRoute.Queue(root,"1.2.3.4:8085")),"staged IPv4 is separate from guest settings");
    RealmRoute.Queue(root,"127.0.0.1");
    Test(RealmRoute.Requested(root)=="127.0.0.1"&&ServerChoice.Selected(root,wow)=="","local reset is staged separately");
    File.Delete(other);
    Test(Discovery.ClientAt(other)==wow&&GameBinary.LaunchInfo(wow).FileName==wow,"stale x64 path resolves when only Wow.exe exists");
    File.Delete(wow);
    Test(IoBlocked(()=>GameBinary.LaunchInfo(wow)),"recheck after Wow.exe disappears");
  }
  static void KoreanClientTests(string scratch){
    Test(Client18414.ToolVersion=="1.0.15"&&E81Feed.Trusted(new Uri(Client18414.ToolUrl))&&
      Client18414.ToolUrl.EndsWith("/v1.0.15/WoWClientRebuilder_x64_Release.zip"),"approved tool release only");
    Test(KoreanMedia.Amount(0)=="0 KB"&&KoreanMedia.Amount(1)=="1 KB","empty and full caches distinguish zero from one kilobyte");
    Test(Client18414.Media.Length==55&&Client18414.Media.Count(x=>x.Path.StartsWith("Data/koKR/"))==24&&
      Client18414.Media.All(x=>!x.Path.Contains("enUS")&&x.Hash.Length==64)&&Client18414.Media.Sum(x=>x.Length)==23260311727L,
      "direct Windows client 30 common, 24 Korean and one region-matched update");
    Test(Client18414.Binaries.Length==23&&Client18414.Tools.Length==13&&Client18414.Tools.Sum(x=>x.Length)==3468096L&&
      Client18414.Binaries.All(x=>!x.Path.Contains("-SF")),"separate tool and client allowlists");
    Test(global::DirectInstall.Remaining(scratch,false,null,null)==0&&global::DirectInstall.Remaining(scratch,false,"manual.zip",null)==0,
      "no automatic English ZIP download or double-counted local archive");
    Test(IoBlocked(()=>Client18414.VerifyTool(new byte[1428716]))&&IoBlocked(()=>Client18414.VerifyTool(new byte[0])),
      "wrong tool hashes stop even at the expected byte count");
    var emptyClient=Path.Combine(scratch,"native-empty");
    Directory.CreateDirectory(emptyClient);
    Test(IoBlocked(()=>Client18414.Validate(emptyClient,new WorkReport())),"zero exit cannot publish missing client files");
    Test(Client18414.Arguments.Contains("client 5.4.8 --locale koKR --region EU")&&
      Client18414.Arguments.EndsWith("--yes payload")&&!Client18414.Arguments.Contains("enUS"),"direct Korean full client with fixed ASCII relative target");
    Test(Client18414.CompatibleData(100,100)&&Client18414.CompatibleData(100,125)&&
      !Client18414.CompatibleData(100,99)&&!Client18414.CompatibleData(100,101),"only full or streaming-size assets are candidates");
    Test(!Client18414.AcceptManifest("Data/../Wow.exe")&&!Client18414.AcceptManifest("Data/enUS/locale-enUS.MPQ")&&
      !Client18414.AcceptManifest("Data/koKR/wow-update-koKR-99999.MPQ")&&Client18414.AcceptManifest("Data/sound.MPQ"),
      "ignore arbitrary data and non-Korean paths in a source ZIP");
    Test(Client18414.ReloadLabel("x",100,300).Contains("33")&&Client18414.ReloadLabel("x",0,300).Contains("0%"),
      "report measured data progress only");
    Client18414.Entry media;long progress;
    Test(Client18414.ProgressLine("  Updates/wow-0-18414-Win-final.MPQ  80%  16.60 MB / 20.72 MB",out media,out progress)&&
         progress==21729424L*80/100&&Client18414.ProgressLine(" Updates/wow-0-18414-Win-final.MPQ 21729424 bytes  []",out media,out progress)&&progress==21729424L,
         "recognize actual helper progress and final data counts");
    Test(!Client18414.ProgressLine("  Data/koKR/locale-koKR.MPQ 100 bytes",out media,out progress)&&
         !Client18414.ProgressLine("Data/koKR/locale-koKR.MPQ 154%",out media,out progress)&&
         !Client18414.ProgressLine("Data/enUS/locale-enUS.MPQ 65%",out media,out progress)&&
         !Client18414.ProgressLine("  base-Win.MPQ  81%",out media,out progress),"unlisted and preflight transfer messages do not advance the data total");
    var restored=Path.Combine(scratch,"resume-synthetic");Directory.CreateDirectory(restored);
    var stale=Path.Combine(restored,"copy.part");
    File.WriteAllText(stale,"sample");
    var demo=new Client18414.Entry("Data/test.MPQ",6,ServerFiles.Hash(stale));
    Test(Client18414.TakeComplete(stale,demo.FileIn(restored),demo,new WorkReport())&&!File.Exists(stale)&&
      File.ReadAllText(demo.FileIn(restored))=="sample","validated scratch data changes name on the same volume without a second copy");
    string openCopy=Path.Combine(emptyClient,"reused.MPQ"),lockedCopy=Path.Combine(emptyClient,"locked.MPQ");
    using(var live=new FileStream(demo.FileIn(restored),FileMode.Open,FileAccess.ReadWrite,FileShare.ReadWrite)){
      Test(Client18414.Reuse(restored,openCopy,demo,new WorkReport())&&File.ReadAllText(openCopy)=="sample",
        "reuse a live read-shared client MPQ only after hashing its staged bytes");
      live.WriteByte((byte)'x');live.Flush();
      Test(!Client18414.Reuse(restored,lockedCopy,demo,new WorkReport())&&!File.Exists(lockedCopy)&&!File.Exists(lockedCopy+".in"),
        "changed live client data cannot be published despite a matching file size");
    }
    using(var locked=new FileStream(demo.FileIn(restored),FileMode.Open,FileAccess.ReadWrite,FileShare.None)){
      Test(!Client18414.Reuse(restored,lockedCopy,demo,new WorkReport())&&!File.Exists(lockedCopy),
        "an exclusively locked optional source is skipped without treating it as a complete file");
    }
    Test(File.ReadAllText(demo.FileIn(restored))=="xample","source game data left unchanged by the installer");
    File.WriteAllText(stale,"spoilt");
    Test(!Client18414.TakeComplete(stale,Path.Combine(restored,"bad.MPQ"),demo,new WorkReport())&&File.Exists(stale)&&
      !File.Exists(Path.Combine(restored,"bad.MPQ")),"invalid media never moves into staging");
    var parent=Path.Combine(scratch,"client-cache-test");
    var cache=Client18414.ResumeFolder(parent);Directory.CreateDirectory(cache);
    var marker=Path.Combine(cache,"client18414.lock");
    var sentinel=Path.Combine(cache,"personal.txt");File.WriteAllText(sentinel,"preserve");
    Test(IoBlocked(()=>{using(Client18414.LockCache(parent,cache)){};})&&!File.Exists(marker),"preserve unknown cache folder");
    File.WriteAllBytes(marker,new byte[0]);
    Test(IoBlocked(()=>{using(Client18414.LockCache(parent,cache)){};})&&new FileInfo(marker).Length==0&&File.ReadAllText(sentinel)=="preserve",
      "pre-existing empty marker is not owned by the launcher");
    var owned=Client18414.ResumeFolder(Path.Combine(scratch,"cache-lock-test"));
    using(Client18414.LockCache(scratch,owned)){
      Test(IoBlocked(()=>{using(Client18414.LockCache(scratch,owned)){};}),"no two installers in the same cache");
    }
    using(Client18414.LockCache(scratch,owned)){
      var one=Client18414.Media.OrderBy(i=>i.Length).First();
      string prior=Path.Combine(owned,one.Hash+".part");
      File.WriteAllBytes(prior,new byte[]{1,2,3});
      long valid=Client18414.Seed(emptyClient,owned,null,null,new WorkReport());
      Test(valid==0&&File.ReadAllBytes(one.FileIn(emptyClient)+".part").SequenceEqual(new byte[]{1,2,3})&&
          File.ReadAllText(Path.Combine(emptyClient,".wcr-journal"))==Client18414.Header,"partial bytes never marked complete in the journal");
      var broken=Path.Combine(scratch,"cache-corrupt");Directory.CreateDirectory(broken);
      using(var stream=File.Open(prior,FileMode.Create))stream.SetLength(one.Length);
      Test(Client18414.Seed(broken,owned,null,null,new WorkReport())==0&&!File.Exists(one.FileIn(broken))&&
        !File.Exists(one.FileIn(broken)+".in")&&!File.Exists(one.FileIn(broken)+".part"),
        "equal length corrupt cache must not be used or resumed");
      bool interrupted=false;
      try{Client18414.Seed(broken,owned,null,null,new WorkReport{Cancel=true});}catch(OperationCanceledException){interrupted=true;}
      Test(interrupted&&File.Exists(prior),"cancelled preparation never discards original data");
    }
    const string ct="text/plain";
    Test(Language.Items.All(i=>Language.ValidName(i.Name)&&i.Hash.Length==64&&i.Hash!=i.OldCache&&i.Size<i.WithMap),
      "signed file list keeps partial-cache digests separate from full SHA-256");
    Test(Language.Items.All(i=>KoreanMedia.Origin(i,false).AbsolutePath=="/wow-pod-retail/NA/15890.direct/Data/koKR/"+i.Name&&
      KoreanMedia.Origin(i,true).Host=="dist.blizzard.com.edgesuite.net"&&KoreanMedia.Origin(i,true).AbsolutePath.Contains("/EU/")),
      "two fixed media paths contain only 18414 Korean data");
    Test(new[]{@"..\a.MPQ","../koKR/locale-koKR.MPQ","locale-koKR.MPQ/","locale-koKR.MPQ?bad",
      "locale-enUS.MPQ","Wow.exe","locale-koKR.MPQ\n","wow-update-koKR-1234.MPQ"}.All(x=>!Language.ValidName(x))&&
      IoBlocked(()=>KoreanMedia.Origin(new Language.Item{Name="locale-koKR.MPQ"},false)),"no user URLs, executable or unlisted media");
    Test(KoreanMedia.ResponseStart(200,ct,null,20,0,20)==0&&
      KoreanMedia.ResponseStart(206,"application/octet-stream","bytes 5-19/20",15,5,20)==5&&
      KoreanMedia.ResponseStart(200,ct,null,20,5,20)==0,"exact full, range and server ignoring Range");
    Test(IoBlocked(()=>KoreanMedia.ResponseStart(302,ct,null,20,0,20))&&
      IoBlocked(()=>KoreanMedia.ResponseStart(200,"text/html",null,20,0,20))&&
      IoBlocked(()=>KoreanMedia.ResponseStart(206,ct,"bytes 4-19/20",16,5,20))&&
      IoBlocked(()=>KoreanMedia.ResponseStart(200,ct,null,-1,0,20))&&
      IoBlocked(()=>KoreanMedia.ResponseStart(200,ct,null,19,0,20)),
      "reject redirects, HTML, offset mismatch, chunked and short bodies");
    var bytes=new byte[9*16384+1];
    var tiny=new Language.Item{Name="probe.bin",Size=bytes.Length,Build=18414,Hash=ServerFiles.Hash(new MemoryStream(bytes))};
    var file=Path.Combine(scratch,tiny.Name);
    File.WriteAllBytes(file,bytes);
    Test(Language.Matches(scratch,tiny,true)&&Language.LocalArchive(scratch,tiny),"complete raw data without a bitmap");
    using(var output=new BinaryWriter(File.Open(file,FileMode.Append,FileAccess.Write))){
      output.Write(new byte[]{255,3});
      output.Write(0x33767470);output.Write(3);output.Write(tiny.Build);output.Write(tiny.Size);output.Write(16384);
    }
    var packet=File.ReadAllBytes(file);
    Test(Language.Verify(file,tiny,true),"complete 10-block map");
    packet[bytes.Length+1]=255;File.WriteAllBytes(file,packet);
    Test(Language.Verify(file,tiny,false),"ignore padding bits outside the last block");
    packet[bytes.Length]=254;File.WriteAllBytes(file,packet);
    Test(!Language.CorrectSize(scratch,tiny)&&!Language.Matches(scratch,tiny,true)&&!Language.LocalArchive(scratch,tiny),"preallocated cache with one missing block is incomplete");
    packet[bytes.Length]=255;packet[0]=1;File.WriteAllBytes(file,packet);
    Test(!Language.Verify(file,tiny,false),"complete bitmap never overrides a wrong SHA-256");
    packet[0]=0;packet[bytes.Length+2]=0;File.WriteAllBytes(file,packet);
    Test(!Language.Verify(file,tiny,false),"bad bitmap header");
    var plan=new KoreanMedia(scratch,new WorkReport());plan.Reuse(Language.Items);plan.Plan(Language.Items);
    string dir=ArchiveSource.Cache(scratch);
    Test(plan.Remaining==Language.Bytes&&plan.Count==24&&!Directory.Exists(dir),"read-only plan never downloads or creates the client cache");
    var selected=Language.Items.OrderBy(i=>i.Size).First();
    var part=KoreanMedia.Part(scratch,selected);
    Directory.CreateDirectory(Path.GetDirectoryName(part));
    File.WriteAllBytes(part,new byte[selected.Size]);
    var bad=new KoreanMedia(scratch,new WorkReport());bad.Reuse(Language.Items);bad.Plan(Language.Items);
    Test(bad.Count==24&&bad.Remaining==Language.Bytes&&File.Exists(part),"invalid complete scratch is not trusted or changed by preview");
    File.WriteAllBytes(part,new byte[121]);
    var partial=new KoreanMedia(scratch,new WorkReport());partial.Reuse(Language.Items);partial.Plan(Language.Items);
    Test(partial.Count==24&&partial.Remaining==Language.Bytes-121,"resumable byte budget in a read-only preview");
    var stop=new WorkReport{Cancel=true};
    bool cancelled=false;
    try{new KoreanMedia(scratch,stop).Reuse(Language.Items);}catch(OperationCanceledException){cancelled=true;}
    Test(cancelled&&new FileInfo(part).Length==121,"cancelled client leaves its cache undisturbed");
  }
  static void InstallCompatibilityTests(string path){
    const string file="0003_dbfix_future.sql", sql="UPDATE sample SET x=1 WHERE id=7;";
    Test(WorldDataFix.MinimumLauncher(WorldDataFix.ArchiveFile,sql)==new Version(3,4,5),
      "0002 requires the launcher with the local objective archive");
    Test(WorldDataFix.MinimumLauncher(file,sql)==null,
      "no launcher floor inferred from an unrelated SQL value");
    Test(WorldDataFix.MinimumLauncher(file,"-- requires-launcher: 3.5.4\r\n"+sql)==new Version(3,5,4),
      "numbered DB fixes can declare a minimum launcher in signed bytes");
    Test(IoBlocked(()=>E81Bundle.CheckLauncher(WorldDataFix.ArchiveFile,sql,new Version(3,4,4))),
      "3.4.4 cannot start a DB fix that creates an objective archive");
    E81Bundle.CheckLauncher(WorldDataFix.ArchiveFile,sql,new Version(3,4,5));
    Test(IoBlocked(()=>E81Bundle.CheckLauncher(file,"-- requires-launcher: 9.0.0\n"+sql,LauncherUpdate.Current)),
      "an unsupported future migration stops before installation");
    foreach(string header in new[]{"-- requires-launcher: tomorrow","-- requires-launcher: 3.5","-- requires-launcher: 3.5.4\n-- requires-launcher: 3.5.4","-- requires-launcher: 3.5.4.1"})
      Test(Reject(()=>WorldDataFix.MinimumLauncher(file,header+"\n"+sql)),"bad launcher marker rejected");
    int reads=0,checks=0;
    Core.RequireFixEngine("0002",WorldDataFix.ArchiveTable,()=>++reads==1?"":"InnoDB",()=>checks++);
    Test(reads==2&&checks==1,"archive metadata retry only");
    Core.RequireFixEngine("0002","locales_quest_objective",()=>"MyISAM",()=>{throw new Exception();});
    foreach(string engine in new string[]{null,"","MyISAM","MEMORY","InnoDB\\nMyISAM"})
      Test(IoBlocked(()=>Core.RequireFixEngine("0002",WorldDataFix.ArchiveTable,()=>engine,()=>{})),"reject ambiguous or unsupported archive");
    Test(IoBlocked(()=>Core.RequireFixEngine("0002","pandaria_ko_updates",()=>"MyISAM",()=>{})),"ledger must be transactional");
    Core.CheckArchiveRecord(false,"0");
    Core.CheckArchiveRecord(true,"1");
    Test(IoBlocked(()=>Core.CheckArchiveRecord(false,"1"))&&IoBlocked(()=>Core.CheckArchiveRecord(true,"0"))&&
      IoBlocked(()=>Core.CheckArchiveRecord(false,null))&&IoBlocked(()=>Core.CheckArchiveRecord(true,"2")),
      "orphan archive, missing archive and unreadable state stop before DB writes");
    string target=Path.Combine(path,"ko-hold");
    string hold=E81Feed.Local(target,"ko.deferred");
    string match=new string('A',64),other=new string('B',64);
    SafeFiles.Atomic(hold,Encoding.ASCII.GetBytes(other));
    Core.ResolveKoHold(target,match);
    Test(File.ReadAllText(hold)==other,"never remove another package's deferral");
    Core.ResolveKoHold(target,other);
    Test(!File.Exists(hold),"only resolve the matching deferred package");
    var w=new WorkReport{Cancel=true};bool canceled=false;
    try{InstallPatch.Prepare(target,w);}catch(OperationCanceledException){canceled=true;}
    Test(canceled&&!Directory.Exists(ArchiveSource.Cache(target)),"cancel before server download leaves no scratch files");
  }
  static void ObjectiveTests(){
    foreach(string name in new[]{"pandaria_ko_objective_0002","WORLD.PANDARIA_KO_OBJECTIVE_0002","world.`pandaria_ko_objective_0002`"}){
      Test(Reject(()=>WorldDataFix.Parse("DELETE FROM "+name+" WHERE objective_id=1;")),
           "unrelated corrections cannot overwrite archived objective translations");
    }
    Test(WorldDataFix.Parse("UPDATE sample SET label='pandaria_ko_objective_0002' WHERE id=1;").Tables.SequenceEqual(new[]{"sample"}),
         "a literal table name in translated text is harmless");
    const string header="INSERT INTO `locales_quest_objective` (`id`,`locale`,`description`) VALUES\n";
    const string update="ON DUPLICATE KEY UPDATE `description`=VALUES(`description`);\n";
    const string single="INSERT INTO locales_quest_objective (id,locale,description) VALUES (31,1,'기존 문구') ON DUPLICATE KEY UPDATE description=VALUES(description);\n";
    const string other="INSERT INTO another_table VALUES (31,1,'다른 표');\n";
    const string rows="(28,1,'앞'),\n(29,1,'문장, 유지'),\n(30,1,'끝')\n";
    var utf=E81Bundle.Utf;
    var data=utf.GetBytes(other+header+rows+update+single);
    int n;
    Test(ReferenceEquals(Core.FilterObjectives(data,new HashSet<string>{"2"},out n),data)&&n==0,"unaffected signed SQL bytes kept");
    Test(utf.GetString(Core.FilterObjectives(data,new HashSet<string>{"28","30","31"},out n))==
         other+header+"(29,1,'문장, 유지')\n"+update&&n==3,"protected first, last and single objective entries omitted");
    Test(utf.GetString(Core.FilterObjectives(data,new HashSet<string>{"29"},out n))==
         other+header+"(28,1,'앞'),\n(30,1,'끝')\n"+update+single&&n==1,"middle entry preserves commas and unrelated statements");
    Test(utf.GetString(Core.FilterObjectives(data,new HashSet<string>{"28","29","30"},out n))==
         other+single&&n==3,"empty legacy objective group emits no SQL");
    Test(IoBlocked(()=>Core.FilterObjectives(utf.GetBytes(header+rows),new HashSet<string>{"30"},out n)),
         "incomplete legacy group rejected before any write");
  }
  static void PopulationChecks(string scratch){
    Test(BotBudget.Shares(100,new[]{25,25,10,5,15,10,10}).SequenceEqual(new[]{25,25,10,5,15,10,10}),"100 duel bots keep the verified point weights");
    Test(BotBudget.Shares(1,new[]{1,1,1,1,1,1}).Sum()==1&&BotBudget.Shares(0,new[]{1,1,1}).All(x=>x==0)&&
      BotBudget.Shares(37,new[]{0,3,1,0}).SequenceEqual(new[]{0,28,9,0}),"odd, sparse and disabled groups stay exact");
    Test(IoBlocked(()=>new BotBudget(false,-1,0,0))&&IoBlocked(()=>new BotBudget(true,999,1,1))&&
      IoBlocked(()=>BotBudget.Number("3.5"))&&IoBlocked(()=>BotBudget.Number("1e3"))&&IoBlocked(()=>BotBudget.Number("-1"))&&
      IoBlocked(()=>BotBudget.Number(""))&&BotBudget.Number("0")==0,"validate counts and combined range before writing");
    Test(new BotBudget(false,310,100,30).Total==440,"field, duel and capital are independent");
    var regular=new BotBudget(false,310,100,30);
    var sample=new Snap{Ok=true};
    foreach(var pair in new[]{new{Role=BotRole.Field,N=306},new{Role=BotRole.Duel,N=100},new{Role=BotRole.City,N=30},new{Role=BotRole.Other,N=4}})
      for(int i=0;i<pair.N;i++)sample.All.Add(new Ent{Role=pair.Role,Bot=true});
    sample.All.Add(new Ent());
    var count=BotLive.From(sample,sample.At);
    Test(count.Total==440&&count.Field==306&&count.Duel==100&&count.City==30&&count.Other==4&&count.Unknown==0,
      "measured bots only, including all extra roles once");
    Test(BotLive.From(sample,sample.At.AddSeconds(9))==null&&BotLive.From(new Snap{Off=true},DateTime.UtcNow)==null,"expired and stopped are not zero");
    var light=BotAdvisor.Pick(regular,100,count,1);
    var mid=BotAdvisor.Pick(regular,200,count,1);
    var high=BotAdvisor.Pick(regular,300,count,1);
    Test(light.Total==96&&mid.Total==196&&high.Total==296,"reserve four measured non-placement bots instead of adding them on top of PC budget");
    Test(high.Same(new BotBudget(false,207,59,30))&&BotAdvisor.Pick(regular,300,null,1).Total==300,"three groups and explicit offline comparison");
    Test(BotAdvisor.Pick(new BotBudget(false,80,0,20),100,null,1).Duel==0&&BotAdvisor.Pick(new BotBudget(false,80,20,0),200,null,1).City==0,
      "PC advice keeps individually disabled groups off");
    var dynamic=BotAdvisor.Pick(new BotBudget(true,14,0,0),100,count,3);
    Test(dynamic.Follow&&dynamic.Field==32&&dynamic.Duel==0&&dynamic.City==0,"current active fields share the PC budget");
    Test(BotAdvisor.Pick(regular,100,new BotLive{Unknown=2},1)==null&&BotAdvisor.Pick(regular,100,new BotLive{Other=100},1)==null,
      "unclassified or exhausted budget defers rather than assuming zero extra bots");
    Test(BotAdvisor.Pick(new BotBudget(false,0,0,0),300,null,1)==null,"no implicit reactivation of all-off groups");
    var unknownSample=new Snap{Ok=true,Unverified=true};
    Test(BotLive.From(unknownSample,unknownSample.At)==null&&BotLive.From(new Snap{Ok=true,Checking=true},DateTime.UtcNow)==null,"no totals for stalled or loading worlds");
    Test(BotLive.From(new Snap{Ok=true},DateTime.UtcNow).Total==0,"zero really is zero on a verified empty roster");
    Test(WorldRule.Index[MapWorkers.Bots].Caption.Contains("구동")&&WorldRule.Index[MapWorkers.Bots].Description.Contains("총원"),"launcher differentiates world activation and total placement");
    Test(BotAdvisor.Pick(regular,300,new BotLive{Other=4,Unknown=1},1)==null,"unverified roles block placement only");
    Test(BotAdvisor.Pick(new BotBudget(true,12,30,30),300,count,2).Field==103,"two different active fields share the budget after reserving transient bots");
    Test(BotAdvisor.Pick(new BotBudget(true,12,30,30),300,count,0).Field==207,"one stated field assumption while waiting for a user");
    Test(Enumerable.Range(0,1001).All(k=>BotBudget.Shares(k,new[]{7,2,1}).Sum()==k&&BotBudget.Shares(k,new[]{1,1,1,1,1,1}).Sum()==k),
      "preserve each total through 1,000 on hardware tiers and city points");
    Test(IoBlocked(()=>PendingBots.Parse("v0 anything"))&&IoBlocked(()=>PendingBots.Parse(null)),"bad pending requests cannot become a default budget");
    var from=new string('0',64);var to=new string('1',64);
    string prefix="E81-bots-v1 "+from+" "+to+" 1 17 20 12";
    string record=prefix+" "+WorldDocument.Hash(System.Text.Encoding.ASCII.GetBytes(prefix));
    var queued=PendingBots.Parse(record);
    Test(queued.Goal.Same(new BotBudget(true,17,20,12))&&queued.Encode()==record&&IoBlocked(()=>PendingBots.Parse(record.Replace("17 20","16 20"))),
      "reservation round trip rejects even one changed digit");
    Test(!record.Contains("SELECT")&&!record.Contains("UPDATE")&&IoBlocked(()=>PendingBots.Parse(record+"\n")),"numeric queue only");

    // Public 8.1 layout identities and weights only. No client data,
    // character records, player positions or access to an installed DB.
    var areas=new[]{1,3,4,8,10,11,12,14,15,16,17,28,33,38,40,44,45,46,47,51,65,66,85,130,139,141,148,215,267,331,357,361,394,400,405,406,440,490,495,618,1377,3430,3433,3483,3518,3519,3520,3521,3522,3523,3524,3525,3537,3711,4709,5287,5785,5805,5840,5841,5842,6138,6170,6176,6450,6451,6452,6453,6454,6455,6456,6457,6507,6757};
    var starter=new HashSet<int>{1,12,14,141,215,3430,3524};
    var rows=areas.Select(z=>z+(starter.Contains(z)?"\t1\t4\t6\t1\t1":"\t1\t2\t4\t1\t0")).ToList();
    var points=new[]{
      "12 822 2 10 90 0 67 25",
      "14 58 2 10 90 0 469 25",
      "14 60 2 5 9 60821373 469 10",
      "14 1663 2 5 7 60821373 469 5",
      "14 1893 2 90 90 0 469 15",
      "1519 1 1 1 90 0 67 5",
      "1519 5 1 1 90 0 67 5",
      "1519 9 1 1 90 0 67 5",
      "1637 2 1 1 90 0 469 5",
      "1637 6 1 1 90 0 469 5",
      "1637 1641 1 1 90 0 469 5",
      "5840 10422 2 90 90 0 469 10",
      "5840 10423 2 90 90 0 67 10"
    }.Select(x=>x.Replace(' ','\t')).ToList();
    var basis=BotPopulation.Read(rows,points);
    Test(basis.Current.Same(regular)&&basis.Build(regular).Fingerprint==basis.Fingerprint,"unchanged 8.1 base 310/100/30 is an exact no-op");
    Test(BotLayout.Known.All(k=>BotLayout.Identify(new BotBudget(k.Dynamic,k.Dynamic?k.Target:k.Sum,0,0).FieldRows(rows))==k),
      "all six historical field profiles remain canonical");
    Test(new[]{0,1,17,31,60,70,73,74,75,100,154,155,209,271,299,300,310,999,1000}.All(n=>{
      var next=basis.Build(new BotBudget(false,n,0,0));var caps=next.Fields.Select(k=>int.Parse(k.Split('\t')[3])).ToArray();
      return caps.Sum()==n&&caps.Count(v=>v>0)==Math.Min(74,n)&&next.Current.Total==n&&BotLayout.Identify(next.Fields)!=null;
    }),"distribute exact totals and fill distinct zones first");
    var duelOnly=basis.Build(new BotBudget(false,310,53,30));
    var cityOnly=basis.Build(new BotBudget(false,310,100,27));
    Test(duelOnly.Fields.SequenceEqual(rows)&&cityOnly.Fields.SequenceEqual(rows)&&duelOnly.Points.Where(x=>x.Split('\t')[2]=="1").All(points.Contains)&&
      cityOnly.Points.Where(x=>x.Split('\t')[2]=="2").All(points.Contains),"each count changes only the intended rows");
    var local=basis.Build(new BotBudget(true,17,100,30));
    Test(local.Fields.All(l=>l.Contains("\t9\t17\t0\t"))&&local.Points.SequenceEqual(points),"activate user locations in the real force_enable and max columns");
    var known=new FieldReport{Standard=true};
    known.Fields.Add(new BotField{Map=1,Zone=14});known.Fields.Add(new BotField{Map=0,Zone=12});known.Fields.Add(new BotField{Map=870,Zone=5785});
    var who=new Snap{Ok=true};var user=new Ent{Map=0,Zone=12,InWorld=true};who.All.Add(user);
    who.All.Add(new Ent{Bot=true,Map=1,Zone=14,InWorld=true});
    var loc=local.Active(known,who,who.At);
    var group=new Snap{Ok=true};
    group.All.Add(new Ent{Bot=true,Map=1,Zone=14,InWorld=true,Role=BotRole.Field,Team=67});
    group.All.Add(new Ent{Bot=true,Map=1,Zone=14,InWorld=true,Role=BotRole.Duel,Team=67});
    var view=FieldReport.Rows(known,group,group.At,1,false,17,50).Single();
    Test(view.Length==10&&view[9]=="1"&&view[4]=="2","show field roles separately in the existing zone and faction grid");
    group.All.Add(new Ent{Bot=true,Map=1,Zone=14,InWorld=true,Role=BotRole.Unknown,Team=67});
    Test(FieldReport.Rows(known,group,group.At,1,false,17,50).Single()[9]=="미확인","unknown role in zone cannot appear as zero");
    Test(FieldReport.Rows(known,group,group.At.AddSeconds(11),1,false,17,50).Single()[9]=="—","stale zone never shows old field counts");
    Test(loc.Expected==72&&loc.Zones==1,"Elwynn activates only its own duel points, bots cannot activate fields");
    Test(loc.Summary.Contains("필드 17")&&loc.Summary.Contains("결투 25")&&loc.Summary.Contains("도시 30"),"show exact active pieces in a user-centered forecast");
    user.Map=1;user.Zone=14;
    Test(!loc.SameAreas(local.Active(known,who,who.At))&&loc.SameAreas(loc),"changed areas are rechecked even when the count stays one");
    Test(local.Active(known,who,who.At).Expected==102,"Durotar recalculates after a move");
    user.Map=870;user.Zone=5785;
    who.All.Add(new Ent{Map=870,Zone=5785,InWorld=true});
    Test(local.Active(known,who,who.At).Expected==47,"Jade Forest counts same-zone users once");
    user.Map=1;user.Zone=14;
    Test(local.Recount(loc).Expected==72&&local.Recount(loc).Zones==1,"recalculate an earlier observation without names or character data");
    Test(local.Active(known,who,who.At).Expected==119&&local.Active(known,who,who.At).Zones==2,"separate user fields activate independently");
    user.InWorld=false;
    Test(local.Active(known,who,who.At)==null&&local.Active(known,new Snap{Off=true},who.At)==null,"unavailable location is not an empty field");
    who.All.Clear();
    Test(local.Active(known,who,who.At).Expected==30&&local.Active(known,who,who.At.AddSeconds(11))==null,"idle dynamic layout keeps cities only, stale estimates withheld");
    var transit=new Ent{InWorld=true,Map=870,Zone=999999};who.All.Add(transit);
    Test(local.Active(known,who,who.At)==null,"unknown positive zone cannot look like an empty field");
    transit.Zone=14;
    Test(local.Active(known,who,who.At)==null,"mixed continent and field on a transition holds the estimate");
    transit.Map=999999;
    Test(local.Active(known,who,who.At)==null,"unrecognized map blocks a location estimate");
    transit.Map=33;transit.Zone=209;
    Test(local.Active(known,who,who.At).Expected==30,"verified instance does not add a field");
    transit.Map=0;transit.Zone=1519;
    Test(local.Active(known,who,who.At).Expected==30,"capital does not add a field");
    who.All.Clear();
    var unknown=points.ToList();unknown[0]=unknown[0].Replace("\t822\t","\t823\t");
    var manual=points.ToList();manual[0]=manual[0].Replace("\t25","\t22");
    Test(IoBlocked(()=>BotPopulation.Read(rows,unknown))&&IoBlocked(()=>BotPopulation.Read(rows,manual))&&IoBlocked(()=>BotPopulation.Read(rows.Skip(1).ToList(),points)),
      "unrecognized, hand-edited and incomplete rows cannot be overwritten");
    var pending=new PendingBots(basis,local);
    var cache=Path.Combine(scratch,"bot-request-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(cache);
    PendingBots.Store(cache,pending);
    string stamp=PendingBots.Stamp(cache);
    Test(PendingBots.Read(cache).Match(basis).Fingerprint==local.Fingerprint&&PendingBots.Read(cache).Match(local).Fingerprint==local.Fingerprint,
      "confirmed pending plan is idempotent on retry");
    Test(IoBlocked(()=>pending.Match(cityOnly))&&IoBlocked(()=>PendingBots.Store(cache,pending))&&IoBlocked(()=>PendingBots.Cancel(cache,"unseen")),
      "reject stale preview, duplicate reservation and cancelling another plan");
    PendingBots.Cancel(cache,stamp);
    Test(PendingBots.Read(cache)==null&&Directory.GetFiles(cache,"bot-counts.request",SearchOption.AllDirectories).Length==1,"cancel only the reviewed request, retain its backup");
    File.WriteAllBytes(Path.Combine(cache,@"KO_Patch\bot-counts.pending"),new byte[4200]);
    Test(IoBlocked(()=>PendingBots.Read(cache)),"oversized schedule cannot be applied");
    PendingBots.Cancel(cache,PendingBots.Stamp(cache));
    Test(PendingBots.Stamp(cache)==null,"bad requests can be archived and cancelled before retry");
  }
  static void ResourceAndPlacementChecks(string basePath){
    var s=new LoadSample{Cpu=12,Ram=42,Gpu=8,Vram=20,RamTotal=32*1073741824d,VramTotal=8*1073741824d};
    var h=new Health(s){Pc=Level.Good,Server=Level.Idle};
    string reason;
    Test(TuningProfile.Suggest(h,12,out reason)==2&&TuningProfile.Suggest(h,6,out reason)==1&&TuningProfile.Suggest(h,4,out reason)==0,"explicit three-tier comparison");
    h.Pc=Level.Medium;
    Test(TuningProfile.Suggest(h,12,out reason)==1,"sustained pressure lowers suggested tier");
    h.Pc=Level.Good;h.Server=Level.High;
    Test(TuningProfile.Suggest(h,12,out reason)==0,"world pressure considered separately");
    h.Server=Level.Idle;s.Model=ModelState.VideoMemoryError;
    Test(TuningProfile.Suggest(h,12,out reason)==0&&!TuningProfile.Choices[0].AI,"AI memory failure suggests a non-AI comparison");
    s.Model=ModelState.Off;s.VramTotal=0;s.SharedLimit=16*1073741824d;
    Test(TuningProfile.Suggest(h,12,out reason)==-1,"shared GPU memory never replaces a dedicated budget");
    s.VramTotal=8*1073741824d;s.Gpu=null;
    Test(TuningProfile.Suggest(h,12,out reason)==-1&&PerformanceJournal.Percent(s.Gpu,true)=="확인 중"&&PerformanceJournal.Percent(s.Gpu)=="확인 불가","absent metrics are not zero");
    s.Gpu=double.NaN;
    Test(TuningProfile.Suggest(h,12,out reason)==-1&&PerformanceJournal.Percent(s.Gpu)=="확인 불가","invalid sample cannot recommend high");
    Test(TuningState.CanSet("","farclip")&&!TuningState.CanSet("","realmlist")&&
       !TuningState.CanSet("SET farclip \"500\"\nSET FARCLIP \"800\"","farclip")&&!TuningState.CanSet("SET farclip \"broken","farclip"),"graphics keys allow-listed, duplicate and malformed values preserved");
    var options=TuningKeys.Options("SET accountName \"PRIVATE\"\nSET farclip \"500\"\nSET shadowTextureSize \"800\"\nSET particleDensity \"40\"\nSET PARTICLEDENSITY \"20\"");
    Test(options.SequenceEqual(new[]{"500","—","—","800"})&&!String.Join(" ",options).Contains("PRIVATE"),"history excludes secrets and ambiguous settings");
    Test(!global::Main.ShouldConserve(false,true,true,true,true)&&!global::Main.ShouldConserve(true,false,false,false,false)&&
      global::Main.ShouldConserve(true,true,false,false,false)&&global::Main.ShouldConserve(true,false,true,false,false)&&
      global::Main.ShouldConserve(true,false,false,true,false)&&global::Main.ShouldConserve(true,false,false,false,true),"opt-in and idle restoration");
    string root=Path.Combine(basePath,"journal-"+Guid.NewGuid().ToString("N"));
    Test(IoBlocked(()=>PerformanceJournal.Append(root,"ignored"))&&!Directory.Exists(root),"no log in an unlinked folder");
    Directory.CreateDirectory(Path.Combine(root,"Repack"));
    string[] names=PerformanceJournal.Header.Split('\t');
    Test(names.Length==39&&names[19]==MapWorkers.Bots&&names[20]==Kanana.Flag&&names[33]=="farclip"&&names[36]=="shadowTextureSize","persisted schema matches viewer");
    string a=String.Join("\t",names.Select(col=>"1")),b=String.Join("\t",names.Select(col=>"2"));
    PerformanceJournal.Append(root,a);PerformanceJournal.Append(root,"incomplete");
    string log=PerformanceJournal.Target(root);
    using(var file=new FileStream(log,FileMode.Append))file.SetLength(PerformanceJournal.Limit);
    PerformanceJournal.Append(root,b);
    Test(File.Exists(Path.Combine(PerformanceJournal.Folder(root),"system-previous.tsv"))&&PerformanceJournal.Tail(root,2).SequenceEqual(new[]{b}),"bounded log rolls without malformed rows");
    File.WriteAllText(log,"custom");
    Test(IoBlocked(()=>PerformanceJournal.Append(root,a))&&File.ReadAllText(log)=="custom","foreign log file never overwritten");
    Test(WorldTopics.In(new WorldRow{Key="Rate.XP.Kill"},"경험치",false)&&!WorldTopics.In(new WorldRow{Key="Expensive"},"경험치",false)&&
      WorldTopics.In(new WorldRow{Key="Instance.IgnoreRaid"},"인던",false)&&WorldTopics.In(new WorldRow{Key="Rate.Health"},"생명력",false),"world card topic shortcuts");
    Test(WorldTopics.In(new WorldRow{Key=MapWorkers.Bots},"필드·인원",true)&&WorldTopics.In(new WorldRow{Key="PlayerBots.GearScale.85to90"},"장비·레벨",true)&&
      !WorldTopics.In(new WorldRow{Key="Rate.XP.Kill"},"전체",true),"bot-only filtered even on all");
    var field=new BotField{Map=870,Zone=5785,Min=85,Max=87,Lower=8,Upper=12};
    Test(field.Split(12,50)=="6 / 6"&&field.Split(12,60)=="7 / 5"&&field.Split(12,40)=="5 / 7","split examples preserve totals");
    field.Disabled=67;Test(field.Split(12,40)=="12 / 0","Horde excluded by field rule");
    field.Disabled=469;Test(field.Split(12,60)=="0 / 12","Alliance excluded by field rule");
    field.Disabled=1;Test(field.Split(12,50)=="미확인","unknown team policy not guessed");field.Disabled=0;
    var f=new FieldReport();f.Fields.Add(field);
    var snap=new Snap{Ok=true};var now=snap.At;
    Test(!FieldReport.Fresh(new Snap{Ok=true,Unverified=true},DateTime.UtcNow),"unverified world cannot supply active bot targets");
    Test(FieldReport.Rows(f,snap,now,870,false,12,50).Single()[3]=="0"&&
      FieldReport.Rows(f,snap,now.AddSeconds(7),870,false,12,50).Single()[3]=="—"&&
      FieldReport.Rows(f,new Snap{Off=true},now,870,false,12,50).Single()[3]=="—"&&
      FieldReport.Rows(f,new Snap(),now,870,false,12,50).Single()[3]=="—","offline, failed and stale differ from confirmed empty");
    var user=new Ent{Map=870,Zone=5785,Level=86,Team=469,InWorld=true};
    snap.All.Add(user);
    foreach(int team in new[]{67,469,67,0})snap.All.Add(new Ent{Bot=true,Map=870,Zone=5785,Team=team,InWorld=true});
    snap.All.Add(new Ent{Bot=true,Map=870,Zone=5785,Team=67,InWorld=false});
    var row=FieldReport.Rows(f,snap,now,-1,true,12,50).Single();
    Test(row[2].Contains("86")&&row[3]=="1"&&row[4]=="2"&&row[5]=="1"&&row[8]=="6 / 6","live users and bots separated by field and faction, in-transit excluded");
    user.Level=80;Test(FieldReport.Rows(f,snap,now,-1,true,12,50).Single()[8]=="레벨 확인","out-of-range users not assumed compatible");
    var watch=new FieldWatch();watch.Observe(snap,now,false);
    user.Zone=5841;snap.At=now.AddMinutes(19);watch.Observe(snap,snap.At,false);
    Test(watch.At==now,"no early movement comparison");
    snap.At=now.AddMinutes(20);watch.Observe(snap,snap.At,false);
    Test(watch.Summary.Contains("변경")&&FieldReport.Rows(f,snap,snap.At,-1,true,12,50).Single()[3]=="0","user moved, old field bot counts do not follow");
    watch.Minutes=30;watch.Observe(snap,now.AddMinutes(51),false);
    Test(watch.At==now.AddMinutes(20),"stale roster never advances comparison");
    snap.At=now.AddMinutes(50);watch.Observe(snap,snap.At,false);
    Test(watch.At==snap.At&&watch.Summary.Contains("동일"),"30 minute comparison");
    watch.Clear();Test(watch.At==default(DateTime),"end of server session clears observations");
    Test(BotLayout.DynamicChoices.All(x=>x.WriteAfter(BotLayout.Default).Contains("force_enable=0")&&x.WriteAfter(BotLayout.Default).EndsWith("WHERE zone_type_flags=1")&&
      !x.WriteAfter(BotLayout.Default).Contains("team_disabled")&&BotLayout.Default.WriteAfter(x).Contains("force_enable=1")),"field presets do not change faction, map or permanent characters");
  }
  static void HomeAndSetup(string basePath){
    ResourceAndPlacementChecks(basePath);
    PopulationChecks(basePath);
    ObjectiveTests();
    Test(MapWorkers.Candidate("4","300")&&MapWorkers.Candidate("2","1")&&
      !MapWorkers.Candidate("1","300")&&!MapWorkers.Candidate("4","0")&&
      !MapWorkers.Candidate(null,"300")&&!MapWorkers.Candidate("4","unknown"),
      "single worker review is limited to a known multi-worker and positive bot configuration");
    string baseMap="MapUpdate.Threads = 4\r\n";
    Test(new[]{"1","2","4"}.All(v=>WorldOptions.Change(baseMap,new Dictionary<string,string>{{MapWorkers.Key,v}}).Trim()=="MapUpdate.Threads = "+v)&&
      new[]{"0","3","8","-1","2\r\nUseProcessors = 0"}.All(v=>IoBlocked(()=>WorldOptions.Change(baseMap,new Dictionary<string,string>{{MapWorkers.Key,v}}))),
      "installer only allows planned worker counts");
    Test(WorldRule.Get(MapWorkers.Key).Default=="4"&&!WorldReload.Can(MapWorkers.Key),
      "preserve shipped 8.1 default and do not imply live reload");
    string diff="Diff: 171 ms (loop period) | World::Update cost: 0.00 ms last, 182.56 ms avg over 300 ticks";
    string answer=WorldTiming.Parse(new[]{"EC> server info","private text",diff,"EC>"});
    Test(answer!=null&&answer.Contains("171 ms")&&answer.Contains("300회")&&answer.Contains("182.56 ms")&&!answer.Contains("private"),
      "world timing extracts only numeric fields");
    Test(Enumerable.Range(64,diff.Length-64).All(col=>WorldTiming.Parse(new[]{"EC> server info",diff.Substring(0,col).TrimEnd(),diff.Substring(col),"EC>"})==answer),
      "read 8.1 timing lines wrapped by a 64 or 80 column console");
    Test(WorldTiming.Parse(new[]{"server info",diff.Substring(0,80),"EC> saveall",diff.Substring(80),"EC>"})==null,
      "wrapped response cannot span another command");
    Test(WorldTiming.Parse(new[]{"server info",diff,"EC>"})!=null&&
      WorldTiming.Parse(new[]{"EC>",diff,"EC>"})==null&&WorldTiming.Parse(new[]{"server info",diff,""})==null&&
      WorldTiming.Parse(new[]{"server info",diff,diff,"EC>"})==null&&WorldTiming.Parse(new[]{"server info",diff,"EC> server info","EC>"})==null&&
      WorldTiming.Parse(new[]{"server info",diff.Replace("300 ticks","0 ticks"),"EC>"})==null&&
      WorldTiming.Parse(new[]{"server info","Diff: ----","EC>"})==null,
      "reject incomplete, mixed, empty or unrecognized world statistics");
    var st=new InstallState{Server=Present.Yes,Game=Present.Yes,Korean=Present.Yes,Model=Present.No};
    var data=E81Channel.All.Select(c=>new ReleaseStatus{Channel=c,Installed=c.Floor,Info=new E81Info{Channel=c,Version=c.Floor},Confirmed=true}).ToArray();
    Func<EasyPlan> next=()=>EasyPlan.Check(st,data);
    var chat=data.Single(x=>x.Channel.Id=="chat");
    var ko=data.Single(x=>x.Channel.Id=="ko");
    Test(next().CanRun,"off does not require an AI model");
    ko.Info.Version=new Version(2,4,3);ko.Deferred=true;
    Test(!ko.Pending&&ko.Available&&ko.Newer&&next().Problem.Contains("선택 적용"),
      "a recovered DB waits for an explicit retry, never auto-starts or loops");
    var heldNotice=ReleaseNotice.Describe(data,false,false,false,null);
    Test(heldNotice.Caution&&heldNotice.Update&&heldNotice.Text.Contains("보류"),
      "a deferred upgrade is not advertised as an ordinary available update");
    ko.Deferred=false;ko.Info.Version=ko.Channel.Floor;
    st.FreshAI=true;Test(next().Items.SequenceEqual(new[]{"ai"}),"first stock installation requires a model");
    st.FreshAI=false;st.EnabledAI=true;Test(!next().CanRun,"enabled AI needs a validated model");
    st.EnabledAI=false;
    st.Game=Present.No;chat.Confirmed=false;Test(next().CanRun,"empty client is not required for standalone server");
    st.Game=Present.Yes;Test(next().Problem!=null,"unverified addon blocks integrated action");
    chat.Confirmed=true;chat.Modified=true;
    Test(IoBlocked(()=>next().ValidateSelection(new HashSet<string>(),false)),"user edits need explicit repair");
    chat.Modified=false;chat.Missing=true;Test(next().Items.SequenceEqual(new[]{"chat"}),"isolated missing file repair");
    Test(IoBlocked(()=>next().ValidateSelection(new HashSet<string>{"chat"},true)),"deselection never triggers silent install");
    chat.Missing=false;ko.Info.Version=new Version(7,0,0);
    Test(IoBlocked(()=>next().ValidateSelection(new HashSet<string>{"ko"},true)),"respect unselected Korean upgrade");
    st.Korean=Present.No;
    Test(!IoBlocked(()=>next().ValidateSelection(new HashSet<string>{"ko"},true))&&next().Items.Contains("ko"),"required missing Korean data is always installed");
    st.Korean=Present.Failed;Test(next().Problem!=null,"failed Korean data inspection is not missing");
    st.Korean=Present.Yes;ko.Confirmed=false;Test(next().Problem!=null,"unconfirmed release is not current");
    st.Server=Present.Checking;Test(next().Problem.Contains("확인 중"),"checking differs from failed");
    foreach(ModelState model in Enum.GetValues(typeof(ModelState))){
      var line=new Health(new LoadSample{Model=model}).ModelLine;
      Test(line.Contains("로컬 AI")&&!line.Contains("카나나"),"dashboard local AI "+model);
    }
    Test(global::Main.HomeNotice("KANANA  ·  카나나  "+Core.Model)=="로컬 AI  ·  로컬 AI  로컬 AI 모델","dashboard model progress uses the same label");
    bool cancelled=false;
    try{ReleaseStatus.Check(basePath,null,new WorkReport{Cancel=true},true);}catch(OperationCanceledException){cancelled=true;}
    Test(cancelled,"cancelled checks make no network request");
    string folder=Path.Combine(basePath,"fixtures-"+Guid.NewGuid().ToString("N"));
    var rep=Path.Combine(folder,"Repack");var conf=Path.Combine(rep,"worldserver.conf");
    var dbc=Path.Combine(rep,"test","dbc");Directory.CreateDirectory(dbc);
    string source="# GameType = 0\r\nDataDir = \"test\"\r\nGameType = 1\r\nRate.XP.Kill = 1.5\r\nAllowTwoSide.Interaction.Group = 0\r\nWorldDatabaseInfo = \"hidden-test\"\r\nCustom.Other = 1\r\n";
    File.WriteAllText(conf,source,new UTF8Encoding(true));
    var doc=WorldDocument.Open(conf);
    Test(ReferenceEquals(doc,WorldDocument.ReadCurrent(conf,doc)),"unchanged bytes reuse the parsed file");
    Test(doc.Rows.Count==6&&!doc.Single["GameType"].Rule.Switch,"all assignments, no boolean guess");
    Test(doc.Single["AllowTwoSide.Interaction.Group"].Rule.Switch&&doc.Single["Rate.XP.Kill"].Rule.Real,"verified field types");
    Test(doc.Single["WorldDatabaseInfo"].Hidden&&!doc.Single["WorldDatabaseInfo"].Editable&&!doc.Single["WorldDatabaseInfo"].Saved.Contains("hidden-test"),"database value is redacted");
    Test(!doc.Single["Custom.Other"].Resettable&&!doc.Single["Custom.Other"].Rule.Switch,"unknown defaults stay unknown");
    Test(doc.Single["Rate.XP.Kill"].Default=="1"&&WorldReload.Can("Rate.XP.Kill")&&!WorldReload.Can("GameType"),"stock default and reload eligibility");
    var changes=new Dictionary<string,string>{{"Rate.XP.Kill","2.25"}};
    var result=doc.Render(changes,false);
    Test(result==source.Replace("1.5","2.25")&&File.ReadAllText(conf)==source,"preview preserves comments, secrets, line endings and disk");
    Test(Reject(()=>doc.Render(new Dictionary<string,string>{{"Rate.XP.Kill","NaN"}},false)),"reject invalid number");
    var dup=new WorldDocument(source+"Rate.XP.KILL = 2\r\n",null);
    Test(dup.Rows.Count(x=>x.Duplicate)==2&&Reject(()=>dup.Render(changes,false)),"ambiguous option locked");
    var area=Path.Combine(dbc,"AreaTable.dbc");
    Test(IoBlocked(()=>ServerDbc.Target(folder,"AreaTable.dbc")),"reject a missing server data anchor");
    var good=Enumerable.Repeat((byte)42,32).ToArray();
    var old=Enumerable.Repeat((byte)37,64).ToArray();
    File.WriteAllBytes(Path.Combine(dbc,"Map.dbc"),old);
    Test(ServerFiles.SamePath(ServerDbc.Target(folder,"AreaTable.dbc"),area),"use server DataDir for root repair");
    var locales=Path.Combine(dbc,"koKR");Directory.CreateDirectory(locales);
    string locale=Path.Combine(locales,"AreaTable.dbc");
    File.WriteAllBytes(locale,old);
    var files=new[]{new[]{"CreatureFamily.dbc","first"},new[]{"AreaTable.dbc","second"}};
    ServerDbc.Install(folder,new Snapshot(folder,null),files,k=>good);
    Test(File.ReadAllBytes(area).SequenceEqual(good)&&File.ReadAllBytes(locale).SequenceEqual(old),"repair only server root");
    var unchanged=File.GetLastWriteTimeUtc(area);
    ServerDbc.Install(folder,new Snapshot(folder,null),files,k=>good);
    Test(unchanged==File.GetLastWriteTimeUtc(area),"no rewrite for verified data");
    var family=Path.Combine(dbc,"CreatureFamily.dbc");
    File.WriteAllBytes(family,old);File.WriteAllBytes(area,old);
    using(File.Open(area,FileMode.Open,FileAccess.Read,FileShare.Read)){
      Test(IoBlocked(()=>ServerDbc.Install(folder,new Snapshot(folder,null),files,k=>good)),"failure after first write");
    }
    Test(File.ReadAllBytes(family).SequenceEqual(old)&&File.ReadAllBytes(area).SequenceEqual(old),"rollback both server data destinations");
    File.AppendAllText(conf,"DataDir = .\r\n");
    Test(!ReferenceEquals(doc,WorldDocument.ReadCurrent(conf,doc)),"edited bytes require a fresh parse");
    Test(IoBlocked(()=>doc.EnsureSame(conf))&&IoBlocked(()=>ServerDbc.Target(folder,"AreaTable.dbc")),"external edits and duplicate roots rejected");
  }
  static void CompressionChecks(string path){
    string original=Path.Combine(path,LauncherUpdate.Exe);
    string setupCache=LauncherUpdate.SetupCache(original);
    Test(setupCache.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)+"\\",SafeFiles.Ci)&&
      setupCache==LauncherUpdate.SetupCache(original.ToUpperInvariant())&&
      setupCache!=LauncherUpdate.SetupCache(Path.Combine(path,"other",LauncherUpdate.Exe)),"first-run release cache is private and scoped to the executable");
    Test(IoBlocked(()=>LauncherUpdate.SetupCache(Path.Combine(path,"unrelated.exe"))),"first-run relay refuses a renamed executable");
    Test(IoBlocked(()=>LauncherUpdate.PrepareSetup(new E81Info{Channel=E81Channel.For("launcher"),Version=LauncherUpdate.Current},new WorkReport())),
      "first-run update refuses the current version before downloading");
    // Synthetic "local-install-81\r\n" repeated 10,000 times. No server data.
    byte[] stream=Convert.FromBase64String("4r8fAHJdADYbyIzvO8ybUDSz1hHdHgA6Y6y0z/cnv/ZRz0F4SeaQUZFDfYvgHfem21Lmt+em19/Tight1gxrEuUhS7j+Wj4KUVqz6+j2So9ILcojlFA8th04kMVbpshi719b7pqvweYqMJ7KmKH429RGNULbB05DAAA=");
    byte[] plain=Encoding.ASCII.GetBytes(string.Concat(Enumerable.Repeat("local-install-81\r\n",10000)));
    var work=new WorkReport();
    using(var sink=new MemoryStream()){
      MediaLzma.Block(new MemoryStream(stream),stream.Length,plain.Length,sink.Write,work);
      Test(sink.ToArray().SequenceEqual(plain),"built-in solid LZMA2 output matches the complete fixture");
      Test(IoBlocked(()=>MediaLzma.Block(new MemoryStream(stream),stream.Length-1,plain.Length,sink.Write,work)),
        "reject truncated 7z block without end marker");
      Test(IoBlocked(()=>MediaLzma.Block(new MemoryStream(stream),stream.Length,plain.Length-1,sink.Write,work)),
        "reject oversized LZMA2 output before writing");
      bool canceled=false;
      try{MediaLzma.Block(new MemoryStream(stream),stream.Length,plain.Length,sink.Write,new WorkReport{Cancel=true});}
      catch(OperationCanceledException){canceled=true;}
      Test(canceled&&sink.Length==plain.Length,"cancel a block before writing");
    }
    var encoded=new byte[]{0x90,0xe8,0x0a,0,0,0,0xe9,0x04,0,0,0,0xe8,2,3};
    var decoded=new byte[]{0x90,0xe8,4,0,0,0,0xe9,0xf9,0xff,0xff,0xff,0xe8,2,3};
    using(var sink=new MemoryStream()){
      var branch=new MediaBranch(sink.Write);
      for(int i=0;i<encoded.Length;i++)branch.Write(encoded,i,1);
      branch.Finish();
      Test(sink.ToArray().SequenceEqual(decoded)&&encoded[2]==10,"BCJ across buffers preserves source and trailing bytes");
    }
    Test(DirectInstall.RequiredSpace(true,0)>16600087417L&&
      DirectInstall.RequiredSpace(true,Package.World.Bytes)-DirectInstall.RequiredSpace(true,0)==Package.World.Bytes,
      "size budget covers known installation with model and backup, plus only missing downloads");
    string longFolder=Path.Combine(Path.GetPathRoot(path),new string('w',105));
    Test(Path.Combine(longFolder,DirectInstall.ServerName).Length==DirectInstall.MaxServerPath&&
      SafeFiles.StageName(longFolder).Length+1+134<260,"longest 8.1 archive member fits within allowed installation path");
    Test(IoBlocked(()=>DirectInstall.CheckFolder(longFolder+"x",true)),"reject overlong installation folders before extraction");
    string stage=SafeFiles.Stage(path);
    try{
      string malformed=Path.Combine(stage,ServerFiles.World);
      File.WriteAllBytes(malformed,new byte[20]);
      Test(!ServerMedia.IsWorld(malformed)&&IoBlocked(()=>ServerMedia.Files(new[]{malformed},true)),
        "unrecognized patched executable is rejected in the file picker");
      string bad=Path.Combine(stage,Package.World.Name);
      File.WriteAllBytes(bad,new byte[12]);
      Test(IoBlocked(()=>Install.World(bad,stage,work))&&File.Exists(bad)&&!Directory.EnumerateDirectories(stage).Any(),
        "reject incomplete companion without making an extraction folder or deleting the original");
    }finally{SafeFiles.ClearStage(path,stage);}
  }
  static void InstallMediaChecks(string path){
    CompressionChecks(path);
    Test(ArchiveSource.Sources(Package.Client).Length==0&&string.IsNullOrEmpty(Package.Client.Link),
      "no remote English ZIP source, including fallback");
    Test(IoBlocked(()=>ArchiveSource.Resolve(Package.Client,null,path,new WorkReport())),
      "old ZIP cannot be requested through server media resolver");
    Uri[] locations={ArchiveSource.Sources(Package.Server).Single(),ArchiveSource.Sources(Package.World).Single()};
    Test(locations[0]!=locations[1]&&locations.All(u=>ArchiveSource.Allowed(u)),
      "server and world retain their separate sources");
    Test(ArchiveSource.Allowed(Package.Server,locations[0],locations[0])&&
      !ArchiveSource.Allowed(Package.Client,locations[0],locations[0])&&
      !ArchiveSource.Allowed(Package.Server,locations[0],new Uri("http://drive.google.com/"))&&
      !ArchiveSource.Allowed(Package.Server,locations[0],new Uri("https://drive.google.com.example.invalid/")),
      "archive resolver restricted to server Drive destinations");
    const long total=24123147237L;
    Test(Package.Client.Bytes==total&&DirectInstall.RequiredSpace(false,total)>=total+24927088212L,
      "space accounts for both ZIP and uncompressed v4 files");
    Test(Discovery.GameFiles.Contains("Wow-SF-64.exe")&&Discovery.GameFiles.Contains("Wow-SF.exe")&&
      Discovery.GameFiles.Contains("Wow-64.exe")&&Discovery.GameFiles[0]=="Wow.exe",
      "x86 launch with legacy names retained for running-game locks");
    Test(IoBlocked(()=>ArchiveSource.CheckReply(200,"text/html",null,total,0,total))&&
      IoBlocked(()=>ArchiveSource.CheckReply(200,"application/json",null,total,0,total))&&
      IoBlocked(()=>ArchiveSource.CheckReply(206,"application/zip","bytes 8-15/16",8,7,16))&&
      IoBlocked(()=>ArchiveSource.CheckReply(200,"application/zip",null,total,100,total)),
      "never append a quota response, wrong range or a full response to partial data");
    var scratch=SafeFiles.Stage(path);
    try{
      var part=Path.Combine(scratch,"fixture.part");
      var w=new WorkReport();
      int calls=0;
      ArchiveSource.Transfer(Package.Server,part,locations,w,(uri,pos,label)=>{
        calls++;
        if(calls==1){
          Test(uri==locations[0]&&pos==0,"fresh test transfer starts from first supplied fixture");
          File.WriteAllBytes(part,new byte[]{1,2,3,4});
          throw new EndOfStreamException();
        }
        Test(calls==2&&uri==locations[1]&&pos==4,"interrupted test transfer resumes without restarting");
        ArchiveSource.CheckReply(206,"application/octet-stream","bytes 4-7/8",4,pos,8);
        using(var tail=new FileStream(part,FileMode.Append,FileAccess.Write))
          w.Pump(new MemoryStream(new byte[]{5,6,7,8}),tail,label,pos,8,4,true);
      });
      Test(calls==2&&File.ReadAllBytes(part).SequenceEqual(new byte[]{1,2,3,4,5,6,7,8}),"preserve partial bytes across origins");
      var media=new Package("fixture.zip",8,ServerFiles.Hash(part),"");
      using(media.Open(part,w)){}
      File.WriteAllBytes(part,new byte[8]);
      Test(IoBlocked(()=>{using(media.Open(part,w)){};}),"same length alone never counts as verification");
      calls=0;
      ArchiveSource.Transfer(Package.Server,part,locations,w,(uri,pos,label)=>{
        calls++;if(uri==locations[0])ArchiveSource.CheckReply(200,"text/html",null,-1,pos,total);
      });
      Test(calls==2,"refresh from the other origin after quota page");
      calls=0;
      Test(IoBlocked(()=>ArchiveSource.Transfer(Package.Server,part,locations,w,(uri,pos,label)=>{
        calls++;ArchiveSource.CheckReply(200,"text/html",null,-1,pos,total);
      }))&&calls==2&&new FileInfo(part).Length==8,"both sources unavailable, no false success or erasure");
      bool cancelled=false;
      try{ArchiveSource.Transfer(Package.Server,part,locations,w,(uri,pos,label)=>{w.Cancel=true;throw new EndOfStreamException();});}
      catch(OperationCanceledException){cancelled=true;}
      Test(cancelled&&new FileInfo(part).Length==8,"cancel stops failover and retains partial");
      string invalid=Path.Combine(scratch,Package.Server.Name);
      File.WriteAllBytes(invalid,new byte[1]);
      Test(IoBlocked(()=>ServerMedia.Folder(scratch,false))&&IoBlocked(()=>ServerMedia.Files(new[]{invalid},true)),
        "incomplete 7z is not silently accepted");
      Test(ServerMedia.Guidance(null,"w").Contains(Package.Server.Name)&&
           ServerMedia.Guidance("s",null).Contains(Package.World.Name)&&
           ServerMedia.Guidance("s","w").Contains("설치 시작"),"explain exactly which archive will be fetched");
    }finally{SafeFiles.ClearStage(path,scratch);}
  }
  static void LoginAndThreadChecks(){
    Test(Language.RunningLabel(false,false,true,false).Contains("다른 폴더")&&
      Language.RunningLabel(false,true,false,false).Contains("같은 폴더")&&Language.RunningLabel(false,false,false,true)=="확인 불가"&&
      Language.RunningLabel(true,false,true,false).Contains("선택한 파일 실행 중 · 다른 폴더의 게임도 실행 중")&&
      Language.RunningLabel(true,true,false,false).Contains("기록 공유")&&
      !Language.RunningLabel(false,true,true,false).Contains("선택한 파일 실행 중"),"F5: shows distinct selected and running game with no directory disclosure");
    var when=new DateTime(2026,12,30,13,44,0);
    const string stamp="12/30 13:43:59.000  ",prefix=stamp+"LOGIN: state: ";
    string start=prefix+"LOGIN_STATE_CONNECTING result: LOGIN_OK \r\n";
    string response=prefix+"RESPONSE_CONNECTED result: LOGIN_OK ";
    string address=response+"127.0.0.1:3724\r\n",head=start+address;
    string end=prefix+"LOGIN_STATE_DISCONNECTED result: LOGIN_OK \r\n";
    string auth=prefix+"LOGIN_STATE_AUTHENTICATED result: LOGIN_OK \r\n";
    string success=stamp+"ClientConnection Completed: COP_AUTHENTICATE code=AUTH_OK result=TRUE\r\n";
    string chars=stamp+"ClientConnection Completed: COP_GET_CHARACTERS code=44 result=TRUE\r\n";
    Func<string,string> check=log=>LoginTrace.Parse(log,when,when.AddMinutes(-1),3724).Report();
    Func<string,string> stages=log=>string.Join(",",LoginTrace.Parse(log,when,when.AddMinutes(-1),3724).Events());
    string connected=head+auth+stamp+"ClientConnection Completed: COP_CONNECT code=RESPONSE_CONNECTED result=TRUE\n";
    string pending=connected+stamp+"ClientConnection Initiating: COP_AUTHENTICATE code=CSTATUS_AUTHENTICATING \n";
    string entering=stamp+"ClientConnection Initiating: COP_LOGIN_CHARACTER code=78 \r\n";
    string entered=stamp+"ClientConnection Completed: COP_LOGIN_CHARACTER code=79 result=TRUE\r\n";
    string listReceived=pending+success+chars;
    string handoff=listReceived+end+entering+entered;
    string connectAgain=stamp+"ClientConnection Initiating: COP_CONNECT code=CSTATUS_CONNECTING\r\n";
    string missingRealm=head+auth+connectAgain+stamp+"ClientConnection Completed: COP_CONNECT code=REALM_LIST_REALM_NOT_FOUND result=FALSE\r\n";
    string cancelChoice=stamp+"ClientConnection Completed: COP_CONNECT code=RESPONSE_CANCELLED result=FALSE\r\n";
    string afterSelection=missingRealm+cancelChoice+connectAgain+listReceived.Substring((head+auth).Length);
    Test(stages(missingRealm)=="login_ok"&&stages(missingRealm+cancelChoice)=="login_ok"&&
      check(missingRealm).Contains("월드 선택")&&!check(missingRealm).Contains("실패 응답"),
      "do not send a world link failure while a local realm choice is pending");
    Test(stages(missingRealm+end)=="login_ok,world_link_failed"&&
      stages(missingRealm+connectAgain+stamp+"ClientConnection Completed: COP_CONNECT code=AUTH_FAILED result=FALSE\r\n")=="login_ok,world_link_failed",
      "a closed session or an explicit connection failure ends the realm selection");
    Test(new LoginTrace().Advice().Contains("일반판 찾기")&&new LoginTrace().Events().Length==0,
      "no trace offers a folder comparison without attributing an error to the account");
    Test(stages(afterSelection)=="login_ok,world_ok,characters"&&check(afterSelection).Contains("캐릭터 목록 수신"),
      "18414: explicitly selecting a realm after a missing preferred realm can succeed on one local login");
    Test(stages(missingRealm+cancelChoice+listReceived.Substring((head+auth).Length))=="login_ok,world_link_failed"&&
      !stages(missingRealm+end+connectAgain+listReceived.Substring((head+auth).Length)).Contains("world_ok"),
      "a stale realm reply or a closed login connection cannot override a failed choice");
    Test(LoginTrace.Parse(missingRealm,when,when.AddMinutes(-1),3724).Advice().Contains("월드를 선택"),
      "a missing preferred realm is distinct from a rejected account");
    string historyDir=SafeFiles.Stage(Path.GetTempPath());
    try{
      string sample=Path.Combine(historyDir,"Wow.exe"),path=Path.Combine(Directory.CreateDirectory(Path.Combine(historyDir,"Logs")).FullName,"connection.log");
      string savedIni=Path.Combine(historyDir,"launcher.ini");
      var opened=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
      Test(Discovery.OpenCandidates(sample,new[]{sample,null,"",sample.ToUpperInvariant()},new WorkReport(),opened,3724).Length==0&&
        Discovery.OpenCandidates(sample,new[]{Path.Combine(historyDir,"Wow-64.exe")},new WorkReport(),opened,3724).Length==0&&opened.Count==0,
        "running game search skips the current executable and inaccessible candidates");
      Test(!DirectInstall.SameSavedClient(historyDir,sample)&&!File.Exists(savedIni)&&!DirectInstall.SameSavedClient(null,sample),
        "a clean installation has no saved game to preserve and never creates an INI during preview");
      File.WriteAllText(savedIni,"client=Wow.exe\r\nunrelated=keep\r\n");
      Test(DirectInstall.SameSavedClient(historyDir,sample)&&!DirectInstall.SameSavedClient(historyDir,Path.Combine(historyDir,"Wow-64.exe"))&&
        !DirectInstall.CanKeepClient(historyDir,sample),"only the same saved path qualifies and an incomplete client cannot be retained");
      string before=File.ReadAllText(savedIni);
      Test(IoBlocked(()=>DirectInstall.RequireSavedClient(historyDir,sample))&&File.ReadAllText(savedIni)==before,
        "a vanished client stops keep-current mode without replacing the saved connection");
      DateTime later=when.AddHours(2);
      Test(LoginTrace.FolderRecord(sample,later,3724)!=LoginTrace.Record.Entered,"alternate picker does not infer entry from a missing log");
      File.WriteAllText(path,handoff);
      Test(LoginTrace.FolderRecord(sample,later,3724)==LoginTrace.Record.Entered&&LoginTrace.FolderRecord(sample,later,23764)==LoginTrace.Record.None&&
        LoginTrace.FolderRecord(sample,later,0)==LoginTrace.Record.None&&LoginTrace.Read(sample,later,DateTime.MinValue,3724).Events().Length==0,
        "local character history is folder and port specific, never a current F5 event");
      File.WriteAllText(path,handoff+entered+entered);
      Test(LoginTrace.FolderRecord(sample,later,3724)==LoginTrace.Record.Entered,"extra completed events do not erase a verified character entry");
      File.WriteAllText(path,listReceived+end+entered+entered);
      Test(LoginTrace.FolderRecord(sample,later,3724)!=LoginTrace.Record.Entered,"repeated replies without a character request are not entry evidence");
      File.WriteAllText(path,listReceived);
      Test(LoginTrace.FolderRecord(sample,later,3724)!=LoginTrace.Record.Entered&&
        LoginTrace.FolderRecord(sample,later,3724)==LoginTrace.Record.Characters&&
        LoginTrace.FolderRecord(sample,later,23764)==LoginTrace.Record.None,
        "character list records the correct local login port without implying entry");
      File.WriteAllText(path,head+auth+chars);
      Test(LoginTrace.FolderRecord(sample,later,3724)==LoginTrace.Record.None,
        "a list without a matched world authentication cannot promote a game folder");
      File.WriteAllText(path,listReceived+end);
      Test(LoginTrace.FolderRecord(sample,later,3724)==LoginTrace.Record.Characters,
        "normal closure of the login socket retains the validated character list");
      File.WriteAllText(path,handoff.Replace("127.0.0.1","192.0.2.55"));
      Test(LoginTrace.FolderRecord(sample,later,3724)!=LoginTrace.Record.Entered,"alternate picker ignores nonlocal entry");
      File.WriteAllText(path,handoff+start+prefix+"LOGIN_STATE_FAILED result: LOGIN_CONVERSION_REQUIRED\r\n");
      Test(LoginTrace.FolderRecord(sample,later,3724)!=LoginTrace.Record.Entered,"a subsequent failure cannot inherit old success in the alternate picker");
    }finally{SafeFiles.ClearStage(Path.GetTempPath(),historyDir);}
    Test(check(handoff).Contains("캐릭터 로그인 완료")&&!check(handoff).Contains("연결 종료 기록")&&
      stages(handoff)=="login_ok,world_ok,characters","18414: successful character handoff after login socket closure is local evidence only");
    Test(check(listReceived+entering+entered).Contains("캐릭터 로그인 완료")&&
      check(listReceived+end+entering).Contains("캐릭터 로그인 응답 대기"),"18414: in-flight is separate from completed entry");
    Test(!check(listReceived+end+entered).Contains("캐릭터 로그인 완료")&&
      !check(pending+chars+end+entering+entered).Contains("캐릭터 로그인 완료")&&
      !check(handoff.Replace("code=78","code=75")).Contains("캐릭터 로그인 완료")&&
      !check(handoff.Replace("code=79","code=80")).Contains("캐릭터 로그인 완료"),
      "character login requires the full local authenticated chain and a matching pair");
    Test(check(handoff.Replace("code=79 result=TRUE","code=80 result=FALSE")).Contains("캐릭터 로그인 단계 · 실패")&&
      check(handoff.Replace("code=79 result=TRUE","code=RESPONSE_CANCELLED result=FALSE")).Contains("취소"),
      "actual login disconnect must not hide rejection or user cancellation");
    Test(!check(listReceived+end+start+entering+entered).Contains("캐릭터 로그인 완료")&&
      !check(listReceived+end+pending+entering+entered).Contains("캐릭터 로그인 완료")&&
      !check(listReceived+end.Replace("LOGIN_OK","LOGIN_FAILED")+entering+entered).Contains("캐릭터 로그인 완료")&&
      !check(listReceived+end+entering+success+entered).Contains("캐릭터 로그인 완료")&&
      !check(handoff.Replace("3724","2222")).Contains("캐릭터 로그인 완료")&&
      !check(handoff.Replace("13:43:59","13:41:59")).Contains("캐릭터 로그인 완료"),
      "no character success inferred across attempts, unrelated operations, stale logs or other endpoints");
    var waitTrace=LoginTrace.Parse(pending,when.AddSeconds(45),when.AddMinutes(-1),3724);
    Test(waitTrace.Advice().Contains("월드 지연 조회")&&waitTrace.Report().Contains("인증 응답 대기")&&
      string.Join(",",waitTrace.Events())=="login_ok,auth_wait","local world auth waits need a liveness check, not a failure or port mismatch");
    Test(!LoginTrace.Parse(pending,when,when.AddMinutes(-1),3724).Report().Contains("지연")&&
      !LoginTrace.Parse(pending+success,when.AddSeconds(45),when.AddMinutes(-1),3724).Advice().Contains("월드 지연 조회")&&
      !LoginTrace.Parse(pending+end,when.AddSeconds(45),when.AddMinutes(-1),3724).Report().Contains("응답 대기"),
      "brief, completed or closed authentication must not show as stalled");
    Test(stages(pending)=="login_ok"&&stages(pending+success)=="login_ok,world_ok"&&
      string.Join(",",LoginTrace.Parse(pending+end,when.AddSeconds(45),when.AddMinutes(-1),3724).Events())=="login_ok","a brief or ended wait is not a delay report");
    Test(stages(head+auth+success+chars+end)=="login_ok,world_ok,characters","consent: local character list is not a manual entry report");
    Test(stages(head+auth)=="login_ok"&&stages(head+end)=="unclear","consent: no error or success inferred from early close");
    Test(stages(head+auth+success+stamp+"ClientConnection Completed: COP_GET_CHARACTERS code=RESPONSE_CANCELLED result=FALSE\n")=="","consent: no automatic error on cancellation");
    Test(stages(head.Replace("127.0.0.1","192.0.2.10")+auth+chars)=="wrong_dest","consent: foreign world cannot become a success");
    Test(stages(head.Replace("3724","36724")+auth+chars)=="wrong_dest","consent: mismatch is not a local success");
    Test(stages(start+auth+success)==""&&stages("raw private string")=="","consent: no unverified target");
    Test(stages(head+auth+stamp+"ClientConnection Completed: COP_AUTHENTICATE code=AUTH_FAILED result=FALSE\n")=="login_ok,world_auth_failed","consent: world authentication response");
    Func<string,string> failed=op=>stamp+"ClientConnection Completed: "+op+" code=PRIVATE_MARKER result=FALSE\n";
    Test(stages(head+auth+failed("COP_CONNECT"))=="login_ok,world_link_failed"&&
      stages(head+auth+failed("COP_GET_REALMS"))=="login_ok,realm_list_failed","consent: realm list and world connection are separate errors");
    Test(stages(connected+success+failed("COP_GET_CHARACTERS"))=="login_ok,world_ok,character_list_failed"&&
      stages(listReceived+end+entering+failed("COP_LOGIN_CHARACTER"))=="login_ok,world_ok,characters,character_entry_failed","consent: distinguish list and entry, keep observed earlier stages");
    Test(stages(head+auth+end.Replace("LOGIN_OK","LOGIN_FAILED"))=="login_ok,world_failed"&&
      stages(listReceived+end+entering+failed("COP_LOGIN_CHARACTER").Replace("PRIVATE_MARKER","RESPONSE_CANCELLED"))=="","consent: unknown failures not relabelled, cancel remains private");
    Test(stages(head+auth+failed("COP_AUTHENTICATE")+success)=="login_ok,world_auth_failed","a delayed success cannot clear a failed attempt without a new login");
    Test(!stages(listReceived+end+entering+failed("COP_LOGIN_CHARACTER")).Contains("PRIVATE_MARKER")&&
      !check(head+auth+failed("COP_GET_REALMS")).Contains("PRIVATE_MARKER"),"error code and text never exported");
    Test(new[]{"world_link_failed","world_auth_failed","realm_list_failed","character_list_failed","character_entry_failed",
      "world_unverified","auth_wait","cannot_enter","blocked_server","blocked_game","blocked_login","blocked_realm","blocked_character"}.All(UsageReports.ValidEvent),"opt-in diagnostics use fixed categories only");
    Test(stages(head+prefix+"LOGIN_STATE_AUTHENTICATING result: LOGIN_FAILED\n")=="login_failed","consent: login error response only");
    Test(stages(head+end.Replace("LOGIN_OK","LOGIN_FAILED"))=="before_auth","consent: confirmed early error");
    Test(stages(head+auth+stamp+"ClientConnection Completed: COP_AUTHENTICATE code=AUTH_SESSION_EXPIRED result=FALSE\n")=="login_ok,expired","consent: expiry distinguished from failure");
    Test(!LoginTrace.Parse(head+auth+success,when,when,3724).Events().Any(),"consent: never forward old logins");
    Test(GameConnection.Parse("SET realmlist \"127.0.0.1:3725\"").Fault(3724)=="realm_wrong"&&
      GameConnection.Parse("SET realmlist \"127.0.0.1\"\nSET portal \" \"").Fault(3724)=="portal_left"&&
      GameConnection.Parse("SET realmlist \"127.0.0.1\"").Fault(3724)==null,"consent: route failures are codes without addresses");
    Test(!UsageReports.ValidEvent("a private error")&&!UsageReports.ValidEvent("SERVER_START")&&UsageReports.ValidEvent("active"),"consent: stage allowlist rejects text");
    string denied=prefix+"LOGIN_STATE_DISCONNECTED result: LOGIN_FAILED\r\n";
    string noConnection=start+response.Replace("LOGIN_OK","LOGIN_UNABLETOCONNECT")+"127.0.0.1:3724\n"+denied;
    Test(check(noConnection).Contains("시도 주소")&&check(noConnection).Contains("연결 응답 단계")&&
      !check(noConnection).Contains("127.0.0.1")&&stages(noConnection)=="","failed endpoint is a target, never a confirmed connection");
    Test(check(start+response.Replace("LOGIN_OK","LOGIN_FAILED")+"203.0.113.45:3724  PRIVATE\n").Contains("로컬 설정과 다른 주소")&&
      !check(start+response.Replace("LOGIN_OK","LOGIN_FAILED")+"203.0.113.45:3724  PRIVATE\n").Contains("PRIVATE"),
      "failed response with external target never displays the address or free text");
    Test(check(head+prefix+"LOGIN_STATE_CHECKINGVERSIONS result: LOGIN_OK\n"+denied).Contains("버전 확인 뒤")&&
      check(head+prefix+"LOGIN_STATE_AUTHENTICATING result: LOGIN_OK\n"+denied).Contains("인증 시도 뒤"),
      "a generic disconnect preserves the last observed login step");
    Test(check(start+prefix+"LOGIN_STATE_DISCONNECTED result: LOGIN_BADPASSWORD\n").Contains("계정 입력 확인")&&
      !check(start+prefix+"LOGIN_STATE_DISCONNECTED result: LOGIN_BADPASSWORD\n").Contains("BADPASSWORD"),
      "allowed error group without a raw result, user name or password");
    string missingName=prefix+"LOGIN_STATE_DISCONNECTED result: LOGIN_UNKNOWN_ACCOUNT\n";
    // A 5.4.8 client can ask for Battle.net twice without ever reporting
    // RESPONSE_CONNECTED. This is not evidence of an invalid local account.
    string conversion=prefix+"LOGIN_STATE_FAILED result: LOGIN_CONVERSION_REQUIRED\r\n";
    var prompt=LoginTrace.Parse(start+conversion+conversion,when,DateTime.MinValue,3724);
    Test(check(conversion+conversion).Contains("Battle.net 계정 요구")&&
      check(conversion).Contains("대상 미확인")&&stages(conversion)==""&&
      !check(conversion.Replace("LOGIN_CONVERSION_REQUIRED","PRIVATE_MARKER")).Contains("Battle.net"),
      "a standalone 18414 conversion prompt is a local indication only, even in a truncated log");
    Test(check(handoff+conversion).Contains("대상 미확인")&&!check(handoff+conversion).Contains("캐릭터 로그인 완료")&&
      stages(handoff+conversion)==""&&check(conversion+handoff).Contains("캐릭터 로그인 완료"),
      "a new conversion prompt cannot reuse an older completed login or shadow the next one");
    Test(prompt.Report().Contains("Battle.net 계정 요구")&&prompt.Report().Contains("대상 미확인")&&
      !prompt.Report().Contains("LOGIN_CONVERSION_REQUIRED")&&!prompt.Report().Contains("계정 이름 미인식")&&
      !prompt.Events().Any(),"Battle.net conversion prompt without destination must not blame account, password or server");
    Test(prompt.Advice().Contains("연결 미확인")&&prompt.Advice().Contains("실행 파일")&&
      prompt.Advice().Contains("일반판 찾기"),"no account recreation or password retry for conversion prompt");
    Test(!prompt.Report().Contains("실패 응답")&&!prompt.Report().Contains("서버 거부")&&
      prompt.Advice().Contains("입력하지 마세요")&&
      !LoginTrace.Parse(start+conversion,when.AddMinutes(16),DateTime.MinValue,3724).Advice().Contains("Battle.net"),
      "local conversion warning is not a server reply, never suggest entering a real Battle.net password");
    var afterSocket=LoginTrace.Parse(head+conversion,when,DateTime.MinValue,3724);
    Test(afterSocket.Report().Contains("포트 일치")&&afterSocket.Report().Contains("Battle.net 계정 요구")&&
      !afterSocket.Advice().Contains("연결 미확인")&&!afterSocket.Events().Contains("login_ok"),
      "a confirmed socket is distinct from an unconfirmed destination when Battle.net is requested");
    Test(LoginTrace.Parse(head.Replace("3724","23764")+conversion,when,DateTime.MinValue,3724).Advice().Contains("내 서버로 연결")&&
      !check(start+conversion+head+auth).Contains("Battle.net")&&!check(head+missingName).Contains("Battle.net"),
      "wrong port has priority and fresh or unrelated attempts do not inherit conversion advice");
    Test(check((head+missingName).Replace("12/30","12-30")).Contains("계정 이름 미인식"),"hyphenated login timestamps");
    Test(check(head+missingName).Contains("계정 이름 미인식") &&
      LoginTrace.Parse(head+missingName,when,DateTime.MinValue,3724).Advice().Contains("로그인 점검") &&
      !check(head+missingName).Contains("LOGIN_UNKNOWN_ACCOUNT"),"unknown name is distinct and redacted");
    Test(!check(head+prefix+"LOGIN_STATE_DISCONNECTED result: LOGIN_BADPASSWORD\n").Contains("계정 이름 미인식"),
      "wrong password is not a missing account");
    Test(!LoginTrace.Parse(start+response+"127.0.0.1:3725\r\n"+missingName,when,DateTime.MinValue,3724).Advice().Contains("이메일"),
      "a mismatched login port takes priority over account advice");
    Test(check(start+denied+head+auth).Contains("로그인 인증 완료")&&!check(start+denied+head+auth).Contains("실패 응답"),
      "fresh successful attempt supersedes prior failure");
    string first=start+prefix+"LOGIN_STATE_CONNECTING result: LOGIN_FAILED\r\n";
    Test(check(first).Contains("실패 응답")&&check(first).Contains("연결 시도 단계")&&!check(first).Contains("서버 거부")&&
      stages(first)=="","first login before a confirmed destination is not a server rejection");
    Test(check(start+denied).Contains("응답 주소 확인 전")&&check(start+denied).Contains("대상 미확인")&&stages(start+denied)=="",
      "a ZIP client with correct config can still have no observed endpoint");
    Test(check(head+denied).Contains("인증 완료 전")&&check(head+auth+denied).Contains("로그인 인증 후"),
      "login stages distinguish a confirmed socket and a passed login");
    Test(check(head+prefix+"LOGIN_STATE_CHECKINGVERSIONS result: LOGIN_FAILED\n"+end).Contains("버전 확인 단계")&&
      check(head+prefix+"LOGIN_STATE_AUTHENTICATING result: LOGIN_FAILED\n").Contains("로그인 인증 단계"),
      "version check and authentication failure report only the observed step");
    Test(check(head+auth+stamp+"ClientConnection Completed: COP_AUTHENTICATE code=AUTH_FAILED result=FALSE\n").Contains("월드 인증 단계")&&
      check(head+auth+stamp+"ClientConnection Completed: COP_CONNECT code=OTHER result=FALSE\n").Contains("월드 연결 단계")&&
      check(head+auth+stamp+"ClientConnection Completed: COP_GET_REALMS code=OTHER result=FALSE\n").Contains("서버 목록 단계")&&
      check(head+auth+stamp+"ClientConnection Completed: COP_GET_CHARACTERS code=OTHER result=FALSE\n").Contains("캐릭터 목록 단계"),
      "distinct world, realms and character errors with no raw codes");
    Test(check(start+response+"127.0.0.1:3724   unused-private-text\n"+denied).Contains("포트 일치")&&
      !check(start+response+"127.0.0.1:3724   unused-private-text\n"+denied).Contains("private"),
      "allow a fixed response with extra trailing fields, never copy them");
    Test(check(start+denied.Replace("LOGIN_FAILED","LOGIN_BADVERSION")).Contains("버전 오류")&&
      !check(start+denied.Replace("LOGIN_FAILED","USER_SECRET")).Contains("USER_SECRET"),
      "only known responses become fixed Korean descriptions");
    Test(check(head+auth+success+chars+end+first).Contains("연결 시도 단계")&&!check(head+auth+success+chars+end+first).Contains("포트 일치"),
      "failed retry does not inherit a verified destination");
    Test(LoginTrace.Parse(start+denied,when,DateTime.MinValue,3724).Advice().Contains("일반판 찾기")&&
      LoginTrace.Parse(head+auth+stamp+"ClientConnection Completed: COP_AUTHENTICATE code=AUTH_FAILED result=FALSE\n",when,DateTime.MinValue,3724).Advice().Contains("월드"),
      "diagnostic action follows the failed stage even for the ZIP");
    string local=check(head+end);
    Test(local.Contains("로그인 포트 일치")&&local.Contains("로그인 인증 완료 전")&&local.Contains("연결 종료 기록"),"log: disconnected before login despite valid config");
    Test(check(start+end).Contains("응답 미확인"),"log: disconnect plus LOGIN_OK is not authentication");
    Test(check(head+auth).Contains("로그인 인증 완료 · 월드 연결 미확인"),"log: authentication alone not proof of world contact");
    Test(check(head+auth+success).Contains("월드 인증 완료"),"log: explicit world auth marker");
    Test(check(head+auth+success+chars+end).Contains("캐릭터 목록 수신"),"log: distinguish character list from world entry");
    Test(check(head+auth+success+chars+end+start+end).Contains("응답 미확인"),"log: latest attempt cannot inherit successful login or destination");
    Test(check(head+auth+end+response+"192.0.2.9:1118\n"+end).Contains("로컬 설정과 다른 주소"),"log: new response after disconnect invalidates prior destination");
    Test(check(head.Replace("3724","36724")).Contains("다른 포트"),"log: different loopback port");
    Test(check(head.Replace("127.0.0.1","[::1]")).Contains("포트 일치"),"log: IPv6 loopback");
    Test(check(head.Replace("127.0.0.1","[::ffff:127.0.0.1]")).Contains("포트 일치"),"log: mapped IPv4 loopback");
    Test(check(head.Replace("127.0.0.1","fake.invalid")).Contains("대상 미확인"),"log: unverified text never interpreted as an address");
    string personal=check(start+response+"203.0.113.45:3724\n"+prefix+"LOGIN_STATE_DISCONNECTED result: USERNAME_123\nsecret/path private_text");
    Test(personal.Contains("로컬 설정과 다른 주소")&&!personal.Contains("203.0")&&!personal.Contains("USERNAME_123")&&!personal.Contains("private"),"log: addresses, tokens and arbitrary results never copied");
    Test(check(head+auth+stamp+"ClientConnection Completed: COP_CONNECT code=RESPONSE_CANCELLED result=FALSE\n").Contains("취소"),"log: cancellation separated");
    Test(check(head+auth+stamp+"ClientConnection Completed: COP_GET_REALMS code=AUTH_SESSION_EXPIRED result=FALSE\n").Contains("만료"),"log: expired session identified");
    Test(check(head+auth+stamp+"ClientConnection Completed: COP_AUTHENTICATE code=AUTH_OK result=FALSE\n").Contains("실패 응답"),"log: failed status overrides success code");
    Test(check((head+auth).Replace("13:43:59","13:42:00")).Contains("이전 기록"),"log: older than server start");
    Test(LoginTrace.Parse(head+auth,when.AddMinutes(16),DateTime.MinValue,3724).Report().Contains("이전 기록"),"log: fifteen minute cutoff");
    Test(LoginTrace.Parse((head+auth).Replace("12/30 13:43:59","12/31 23:59:59"),new DateTime(2027,1,1),DateTime.MinValue,3724).Report().Contains("포트 일치"),"log: New Year boundary");
    Test(check(auth+chars).Contains("최근 시도 미확인")&&check("login text").Contains("최근 시도 미확인"),"log: partial success without a recent attempt discarded");
    Test(check(head+auth.Replace("13:43:59","13:43:50")).Contains("미확인"),"log: mixed or out-of-order tail is inconclusive");
    Test(check(head+auth+end+auth).Contains("최근 시도 미확인"),"log: missing attempt marker cannot inherit a previous login");
    Test(check(head+auth+success+chars+end+prefix+"LOGIN_STATE_AUTHENTICATING result: LOGIN_OK\n").Contains("최근 시도 미확인"),"log: partial retry after disconnect not a character list");
    Test(check(head+auth+success+chars+end+start+prefix+"LOGIN_STATE_DISCONNECTED result: LOGIN_FAILED\n").Contains("실패 응답"),"log: non-success on final disconnect");
    Test(check(head+auth+success+end+start+prefix+"LOGIN_STATE_DISCONNECTED result: LOGIN_OK\n").Contains("응답 미확인"),"log: neutral disconnect after a fresh attempt");
    Test(!check(head+auth+end+start+end).Contains("로그인 포트 일치"),"log: last attempt never inherits previous address");
    Test(check(head.Replace("127.0.0.1","192.168.1.100")).Contains("로컬 설정과 다른 주소"),"log: non-loopback IP not necessarily on the internet");
    Test(!check(head.Replace("127.0.0.1","127.0.0.2")).Contains("로그인 포트 일치"),"log: other loopback aliases not proof of a local service");
    Test(check(head+auth+success+chars+prefix+"LOGIN_STATE_HANDSHAKING result: LOGIN_OK\n").Contains("최근 시도 미확인"),"log: partial retry even with missing disconnect");
    Test(ThreadAdvice.ForAI(6)==3&&ThreadAdvice.ForAI(12)==6&&ThreadAdvice.ForAI(3)==1&&ThreadAdvice.ForAI(1)==1,"AI worker candidate uses physical cores only");
    Test(ThreadAdvice.ForAI(0)==0&&ThreadAdvice.ForAI(-1)==0,"CPU detection failure is not a single processor");
    var siblings=new byte[96];
    for(int offset=0;offset<96;offset+=48){
      siblings[offset+4]=48;siblings[offset+30]=1;siblings[offset+32]=(byte)(offset==0?3:12);
    }
    Test(ThreadAdvice.Usable(siblings,96,3)==1&&ThreadAdvice.Usable(siblings,96,5)==2&&
      ThreadAdvice.Usable(siblings,96,16)==0,"affinity counts physical cores, not SMT siblings");
    siblings[88]=1;
    Test(ThreadAdvice.Usable(siblings,96,15)==0,"multiple processor groups do not claim an exact usable count");
    siblings[88]=0;siblings[80]=3;
    Test(ThreadAdvice.Usable(siblings,96,3)==0&&ThreadAdvice.Usable(siblings,95,3)==0,"overlapping or partial topology is not usable");
    Test(ThreadAdvice.ForMaps(2,4,4,0,4)==1&&ThreadAdvice.ForMaps(6,12,12,0,4)==2&&
      ThreadAdvice.ForMaps(12,24,24,0,1)==4&&ThreadAdvice.ForMaps(12,24,2,0,4)==1,
      "map policy respects physical cores, CPU affinity and a conservative cap");
    Test(ThreadAdvice.ForMaps(6,12,12,300,4)==1&&ThreadAdvice.ForMaps(16,32,32,1,4)==1&&
      ThreadAdvice.ForMaps(0,12,12,300,4)==0&&ThreadAdvice.ForMaps(16,8,8,300,4)==0&&
      ThreadAdvice.ForMaps(4,8,8,-1,4)==0&&ThreadAdvice.ForMaps(4,8,8,300,0)==0,
      "bot stability has priority and unknown hardware or invalid inputs preserve the saved value");
    var raw=new byte[96];raw[4]=raw[52]=48;
    Test(ThreadAdvice.Count(raw,raw.Length)==2,"variable size topology entries counted once per physical core");
    raw[52]=0;Test(ThreadAdvice.Count(raw,raw.Length)==0&&ThreadAdvice.Count(raw,47)==0,"incomplete CPU data suppressed");
    raw[52]=48;raw[48]=2;Test(ThreadAdvice.Count(raw,raw.Length)==0,"unrelated topology record cannot inflate physical count");
  }
  static void ParticipationChecks(string path){
    // Only a deterministic, in-memory transport can receive test messages.
    string scratch=SafeFiles.Stage(path);
    var messages=new List<string>();
    var ids=new List<string>();
    bool failErase=false;
    UsageReports.Transport sink=(id,e)=>{
      lock(messages){messages.Add(e??"erase");ids.Add(id);}
      return e!=null||!failErase;
    };
    Action<UsageReports> wait=r=>{
      if(!System.Threading.SpinWait.SpinUntil(()=>!r.Working,6500))throw new IOException("slow mock sender");
    };
    try{
      const long instance=11;
      string file=Path.Combine(scratch,"test.exe");
      using(var r=new UsageReports(scratch,scratch,sink)){
        r.Start();r.Poll(true,false,instance);
        r.Game(file,DateTime.Now,3724,instance);
        Test(!r.Offer("game_failed")&&!r.Working&&r.Mode==UsageReports.Choice.Off&&messages.Count==0&&
          Directory.GetFileSystemEntries(scratch).Length==0,"default off: no key, file, report or game observation");
        Test(r.Enable(UsageReports.Choice.Launch)&&!r.Enable(UsageReports.Choice.Diagnosis),"launch-only cannot silently expand consent");
        r.Game(file,DateTime.Now,3724,instance);r.Poll(true,false,instance);
        r.Poll(false,true,instance);r.Poll(true,false,instance);
        Test(!r.Offer("server_failed")&&!r.Offer("entered"),"launch-only blocks result and error submissions");
        wait(r);
        Test(messages.SequenceEqual(new[]{"active"})&&ids.Single().Length==64,"one activation and no diagnostic events");
      }
      var sealedId=Directory.GetFiles(scratch,"*.bin",SearchOption.AllDirectories).Single();
      Test(!Encoding.ASCII.GetString(File.ReadAllBytes(sealedId)).Contains(ids[0]),"no readable installation token");
      using(var r=new UsageReports(scratch,scratch,sink)){
        r.Start();wait(r);
        Test(r.Mode==UsageReports.Choice.Launch&&ids.Count==2&&ids[0]==ids[1],"opt-in survives restart for same launcher and user");
        failErase=true;r.StopAndErase();wait(r);
        Test(r.Mode==UsageReports.Choice.Erase&&!r.Offer("game_failed"),"offline deletion stops all new reports");
      }
      using(var r=new UsageReports(scratch,scratch,sink)){
        int before=messages.Count;r.Start();r.Poll(true,false,instance);wait(r);
        Test(r.Mode==UsageReports.Choice.Erase&&messages.Count==before,"no startup report or implicit retry while deletion unconfirmed");
        failErase=false;r.StopAndErase();wait(r);
        Test(r.Mode==UsageReports.Choice.Off&&!File.Exists(sealedId)&&messages.Last()=="erase"&&ids.Last()==ids.First(),"delete retry targets prior token and clears choice");
        Test(r.Enable(UsageReports.Choice.Diagnosis),"diagnostic mode needs new deliberate choice");
        wait(r);
        Test(ids.Last()!=ids.First()&&r.Detailed&&!r.Offer("log path")&&!r.Offer("active"),"new random token, no arbitrary text");
        messages.Clear();
        r.Poll(false,true,instance);r.Poll(false,true,instance);
        r.Poll(true,false,instance);r.Poll(true,false,instance);
        r.Game(file,DateTime.Now.AddMinutes(-1),3724,instance);wait(r);
        Test(messages.SequenceEqual(new[]{"realm_mismatch","server_ready"}),"no repeated status every second and no pre-consent attempt");
        File.WriteAllText(file,"test data only");
        Directory.CreateDirectory(Path.Combine(scratch,"Logs"));
        var log=Path.Combine(scratch,"Logs","connection.log");
        var start=DateTime.Now;
        var time=start.AddMilliseconds(200).ToString("MM'/'dd HH':'mm':'ss'.'fff",System.Globalization.CultureInfo.InvariantCulture)+"  ";
        File.WriteAllText(log,time+"LOGIN: state: LOGIN_STATE_CONNECTING result: LOGIN_OK\n"+time+
          "LOGIN: state: RESPONSE_CONNECTED result: LOGIN_OK 127.0.0.1:3724\n"+time+
          "LOGIN: state: LOGIN_STATE_AUTHENTICATED result: LOGIN_OK\n"+time+
          "ClientConnection Completed: COP_AUTHENTICATE code=AUTH_OK result=TRUE\n"+
          time+"ClientConnection Completed: COP_GET_CHARACTERS code=44 result=TRUE\nprivate_IGNORED");
        r.Game(file,start,3724,instance);r.Poll(true,false,instance);wait(r);
        Test(messages.Skip(2).SequenceEqual(new[]{"game_start","login_ok","world_ok","characters"}),
          "only session stages, no local executable fingerprint or unverified package type");
        messages.Clear();
        r.Poll(false,false,instance,true);r.Poll(false,false,instance,true);wait(r);
        Test(messages.SequenceEqual(new[]{"world_unverified"}),"one response warning, not repeated per timer tick");
        Test(r.Offer("blocked_realm"),"manual choice uses fixed code");wait(r);
        Test(r.ReplyState.Contains("입장 실패")&&r.ReplyState.Contains("확인"),"manual receipt is independent from background traffic");
        r.Offer("server_start");wait(r);
        Test(r.ReplyState.Contains("입장 실패"),"a later stage cannot overwrite the receipt");
        r.StopAndErase();wait(r);r.Poll(true,false,instance);
        Test(!r.Detailed&&r.Mode==UsageReports.Choice.Off&&messages.Last()=="erase"&&!r.Working,"no post-revocation traffic");
      }
      using(var canGo=new System.Threading.ManualResetEvent(false))
      using(var started=new System.Threading.ManualResetEvent(false))
      using(var r=new UsageReports(scratch,scratch,(k,e)=>{started.Set();canGo.WaitOne(2500);return sink(k,e);})){
        messages.Clear();r.Start();r.Enable(UsageReports.Choice.Diagnosis);
        Test(started.WaitOne(3000),"request is non-blocking");
        r.Offer("cannot_enter");r.StopAndErase();canGo.Set();wait(r);
        Test(messages.SequenceEqual(new[]{"active","erase"}),"in-flight event finishes before forget and queued error is discarded");
      }
      SafeFiles.Atomic(sealedId,new byte[]{1,2,3});
      using(var r=new UsageReports(scratch,scratch,sink)){
        int before=messages.Count;r.Start();r.Poll(true,false,instance);
        Test(r.Mode==UsageReports.Choice.Unreadable&&!r.Detailed&&messages.Count==before,"invalid consent fails closed");
      }
    }finally{SafeFiles.ClearStage(path,scratch);}
  }
  static void FeedbackChecks(string path){
    LoginAndThreadChecks();
    ParticipationChecks(path);
    Test(ArchiveSource.FilePage(Package.Server)=="https://drive.google.com/file/d/1XmeN7EIF3_epwv0sPWY9dZhYzDOesZvC/view"&&
      ArchiveSource.FilePage(Package.World)=="https://drive.google.com/file/d/1aMwB8IO3oS4BH5cusIJdWshpmE03NzpY/view",
      "manual file links use exactly the existing two server sources");
    Test(ArchiveSource.QuotaText("<title>Google Drive - Quota exceeded</title>")&&
      ArchiveSource.QuotaText("Too many users have viewed or downloaded this file recently.")&&
      ArchiveSource.QuotaText("너무 많은 사용자가 이 파일을 보거나 다운로드했습니다."),"recognize known quota responses");
    Test(!ArchiveSource.QuotaText("permission denied")&&!ArchiveSource.QuotaText("")&&
      !ArchiveSource.QuotaText("<html>Sign in</html>"),"generic HTML or access errors are not evidence of exhausted quota");
    var scratch=SafeFiles.Stage(path);
    try{
      var exe=Path.Combine(scratch,"Wow-SF-64.exe");
      Test(GameConnection.ErrorFiles(exe).Contains("폴더 없음"),"missing client crash folder is not a diagnosis");
      var errors=Directory.CreateDirectory(Path.Combine(scratch,"Errors"));
      File.WriteAllText(Path.Combine(errors.FullName,"private-log.txt"),"example-local");
      var report=GameConnection.ErrorFiles(exe);
      Test(report.Contains("최근 기록")&&!report.Contains("private")&&!report.Contains("example-local"),
        "game error reporting uses timestamps without file names or content");
      KoreanClientTests(scratch);
      var data=Path.Combine(scratch,"Data","koKR");
      Directory.CreateDirectory(data);
      var once=Path.Combine(Directory.CreateDirectory(Path.Combine(scratch,"WTF")).FullName,"RunOnce.wtf");
      var extra=Path.Combine(data,"realmlist.wtf");
      Wow32Tests(scratch);
      var gmRisks=(System.Collections.Generic.Dictionary<string,int>)typeof(MiniBarView).GetField("Risk",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic).GetValue(null);
      Test(gmRisks.Count==222&&gmRisks["npc delete"]==6&&gmRisks["server exit"]==6&&gmRisks["server shutdown"]==6&&gmRisks["reload command"]==7,"8.1 staff thresholds");
      Test(!new[]{"levelup","gm fly","server info","revive","additem","npc info","tele","unlearn"}.Any(k=>gmRisks.ContainsKey(k)),"minibar essentials");
      var stockLevels=gmRisks.Select(x=>x.Key+"\t"+x.Value).ToArray();
      Test(MiniBarView.Pending(stockLevels).Count==gmRisks.Count,"stock or prior view patch");
      Test(MiniBarView.Pending(gmRisks.Select(x=>x.Key+"\t"+(x.Key=="server exit"?9:8))).Count==0,"preserve stronger thresholds");
      foreach(var badRow in new[]{stockLevels.Skip(1),stockLevels.Concat(stockLevels.Take(1)),stockLevels.Select(x=>x.StartsWith("npc delete\t")?"npc delete\t1":x)}){
        bool wasRefused=false;try{MiniBarView.Pending(badRow);}catch(System.IO.IOException){wasRefused=true;}
        Test(wasRefused,"reject missing, duplicate, custom GM threshold");
      }
      Test(MiniBarView.Stock(new[]{"gm\t4","gm visible\t4","wp show\t6"})&&!MiniBarView.Stock(new[]{"gm\t4","gm visible\t4","wp show\t7"})&&!MiniBarView.Stock(new[]{"gm\t4"}),"GM display policy preserves custom and incomplete command sets");
      string customRoot=Directory.CreateDirectory(Path.Combine(scratch,"modded")).FullName;
      string localDir=Directory.CreateDirectory(Language.Folder(customRoot)).FullName;
      foreach(var item in Language.Items)
        File.WriteAllBytes(Path.Combine(localDir,item.Name),new byte[]{77,80,81,26,1});
      Test(Language.Installed(customRoot)&&!Language.Complete(localDir),
           "local custom archives do not have to match the stock installation");
      var customMpq=Language.Items.First();
      string customFile=Path.Combine(localDir,customMpq.Name);
      using(var held=new FileStream(customFile,FileMode.Open,FileAccess.Read,FileShare.None))
        Test(Language.Installed(customRoot),"ordinary local MPQs do not require reading for a digest");
      Test(!Language.Matches(localDir,customMpq,true),"custom data is not trusted for a new download or repair");
      File.WriteAllBytes(customFile,new byte[0]);
      Test(!Language.Installed(customRoot),"zero-byte archive is incomplete");
      File.Delete(customFile);
      Test(!Language.Installed(customRoot),"missing archive is still detected");
      Test(GameConnection.AuxiliaryReport(exe,3724)==""&&!File.Exists(once)&&!File.Exists(extra),
        "absent optional client profiles are normal and left absent");
      const string onceText="SET gxWindow \"1\"\r\nSET realmlist \"127.0.0.1:23764\"\r\n";
      File.WriteAllText(once,onceText);
      File.WriteAllText(extra,"set realmlist \"localhost:23764\"\n");
      Test(GameConnection.AuxiliaryReport(exe,23764)==""&&
        GameConnection.AuxiliaryReport(exe,3724,true).Contains("RunOnce.wtf")&&
        GameConnection.AuxiliaryReport(exe,3724,true).Contains("realmlist.wtf")&&
        GameConnection.AuxiliaryReport(exe,3724,true).Contains("포트 다름")&&
        File.ReadAllText(once)==onceText,"auxiliary files checked only for conflicting endpoints, no edits");
      File.WriteAllText(once,"SET gxWindow \"1\"\n");
      File.WriteAllText(extra,"set realmlist \"PRIVATE_MARKER.example:55991\"\nSET accountName \"SECRET\"\n");
      string extraHint=GameConnection.AuxiliaryReport(exe,23764,true),safeHint=GameConnection.AuxiliaryReport(exe,23764);
      Test(extraHint.Contains("다른 주소")&&extraHint.Contains("적용 여부 미확인")&&!extraHint.Contains("RunOnce")&&
        safeHint.Contains("다른 주소")&&!safeHint.Contains(".wtf")&&!safeHint.Contains(scratch)&&
        !new[]{"PRIVATE_MARKER","55991","SECRET"}.Any(x=>(extraHint+safeHint).Contains(x)),
        "a leftover endpoint is a warning, not evidence of use, and never leaks source data");
      File.WriteAllText(extra,"SET portal \"\"\n");
      Test(GameConnection.AuxiliaryReport(exe,3724).Contains("빈 값"),"an empty auxiliary portal needs review");
      File.WriteAllText(extra,"SET realmlist \"127.0.0.1\"\nSET realmlist \"private.example\"\n");
      Test(GameConnection.AuxiliaryReport(exe,3724).Contains("중복"),"conflicting auxiliary routes are not treated as a match");
      File.WriteAllBytes(extra,new byte[65537]);
      Test(GameConnection.AuxiliaryReport(exe,3724).Contains("확인 불가")&&
        GameConnection.AuxiliaryReport(exe,0)=="","oversized auxiliary files and unknown ports are not interpreted as a match");
      Test(Language.Items.Length==24&&Language.Missing(scratch,null).Contains("연결 저장")&&!Language.Missing(scratch,null).Contains("koKR"),"localization recovery gives a next action");
      Test(Language.Items.Sum(i=>i.Size)==1252053846L&&Language.Items.Select(i=>i.Hash).Distinct().Count()==24,
        "complete 18414 Korean media uses the lengths of all 24 published MPQs");
      Test(DirectInstall.RequiredSpace(false,0)>=Package.ClientExpanded+1252053846L,
        "first install budgets Korean data separately from the English ZIP");
      File.WriteAllBytes(Path.Combine(data,Language.Items[0].Name),new byte[1]);
      Test(Language.Missing(scratch,null).Contains("누락 23개, 크기 불일치 1개")&&Language.Supplement(scratch,null)==null,
        "distinguish wrong size and missing Korean resources");
      File.WriteAllBytes(Path.Combine(scratch,Package.Server.Name+".crdownload"),new byte[1]);
      Test(IoBlocked(()=>ServerMedia.Folder(scratch,false)),"unfinished browser download does not count as an installed archive");
    }finally{SafeFiles.ClearStage(path,scratch);}
    string orig="SET realmlist \"logon.stormforge.gg\"\r\nSET portal \"logon.stormforge.gg:1118\"\r\n"+
      "SET locale \"enUS\"\r\nSET installLocale \"enUS\"\r\nSET gxResolution \"1920x1080\"\r\n";
    string old=orig.Replace("logon.stormforge.gg\"","127.0.0.1\"");
    var before=GameConnection.Parse(old);
    string blank=old.Replace("logon.stormforge.gg:1118","  ");
    string normalized=Language.Config(blank,false,true,3724);
    Test(!normalized.Contains("portal")&&normalized.Contains("127.0.0.1")&&normalized.Contains("gxResolution"),"empty vendor placeholder removed in local profile only");
    Test(Language.Config(blank,false,false,3724)==blank,"non-local profile retains blank placeholder");
    Test(Language.Config("SET portal \"\"  # user note\n",false,true,3724).StartsWith("  # user note\n"),"retain comments next to a blank portal");
    Test(Language.Config("SET portal \"other.invalid\"\n",false,true,3724).Contains("other.invalid"),"keep custom gateway");

    Test(!before.Local(3724)&&before.CanRepair&&!before.Summary(3724).Contains("SF")&&before.Summary(3724).Contains("접속"),"3.4.1 mixed endpoint is not described as local");
    Test(before.RouteReport(3724).Contains("3724번 일치")&&before.RouteReport(3724).Contains("설치본 주소 남음"),"show mismatched portal independently of the correct realmlist");
    var empty=GameConnection.Parse(blank);
    Test(empty.RouteReport(3724).Contains("portal  ·  빈 값")&&!empty.Local(3724)&&empty.CanFix(3724),"expose blank option pending removal");
    Test(GameConnection.Parse(normalized).RouteReport(3724).Contains("portal  ·  없음")&&GameConnection.Parse(normalized).Local(3724),"verified local address after removing a blank portal");
    Test(!GameConnection.Parse(normalized).RouteReport(3724).Contains("127.0.0.1")&&
      !GameConnection.Parse(normalized).RouteReport(3724).Contains(".wtf"),"copied F5 support fields omit even loopback and file names");
    Test(GameConnection.Parse(normalized).RouteReport(3724,true).Contains(@"WTF\Config.wtf")&&
      GameConnection.Parse(normalized).RouteReport(3724,true).Contains("127.0.0.1")&&
      !GameConnection.Parse("SET realmlist localhost\n").RouteReport(3724,true).Contains("127.0.0.1")&&
      !GameConnection.Parse("SET realmlist 127.0.0.1.invalid\n").RouteReport(3724,true).Contains("127.0.0.1"),
      "name the settings file and show only the literal loopback when actually present");
    Test(GameConnection.Parse(normalized).RouteReport(36724).Contains("포트 다름")&&GameConnection.Parse(normalized).RouteReport(0).Contains("포트 미확인"),"bad port separate from unmeasured port");
    var customSummary=GameConnection.Parse("SET realmlist private.example\nSET portal secret.example:5000\n").RouteReport(3724);
    Test(!customSummary.Contains("example")&&!customSummary.Contains("5000")&&customSummary.Contains("다른 주소"),"no private server name or user chosen port in public report");
    var next=Language.Config(old,false,true,3724);
    Test(next==Language.Config(orig,false,true,3724)&&!next.Contains("portal")&&next.Contains("gxResolution")&&
      next.Contains("enUS")&&GameConnection.Parse(next).Local(3724),"new install and repair agree without changing graphics or language");
    Test(Language.Config(next,false,true,3724)==next&&Language.Config(old,false,false,3724)==old,
      "repeat is a no-op and declining local mode preserves both settings");
    string korean=Language.Config(orig,true,true,36724);
    Test(GameConnection.Parse(korean).Local(36724)&&!GameConnection.Parse(korean).Local(3724)&&
      Language.Setting(korean,"locale")=="koKR"&&Language.Setting(korean,"installLocale")=="koKR","honor configured login port and selected locale");
    string gb="  SeT locale \"enGB\"  # UK\nSET installLocale \"enGB\"\nSET gxWindow \"1\"\n";
    string converted=Language.Config(gb,true,true,3724);
    Test(converted=="  SeT locale \"koKR\"  # UK\nSET installLocale \"koKR\"\nSET gxWindow \"1\"\nSET realmlist \"127.0.0.1\"\n"&&
      Language.Config(converted,true,true,3724)==converted,"UK locale and installLocale, insert default local realm, preserve LF and comments");
    string minimum="SET locale \"koKR\"\r\nSET installLocale \"koKR\"\r\nSET realmlist \"127.0.0.1\"\r\n";
    Test(Language.Config("",true,true,3724)==minimum,"new verified client writes both Korean locale keys and loopback");
    Test(Language.Config(minimum,true,true,3724)==minimum,"three-line default stays byte-identical");
    string compact="SET locale\"enUS\"\r\nSET realmlist\"old.example\"\r\n";
    Test(Language.Config(compact,true,true,3724)=="SET locale \"koKR\"\r\nSET realmlist \"127.0.0.1\"\r\nSET installLocale \"koKR\"\r\n",
        "insert absent installLocale, normalize compact settings and preserve line order");
    string keep="SET gxWindow \"1\"\n# SET installLocale \"enGB\"\nSET localeBackup \"enGB\"\n";
    Test(Language.Config(keep,true,true,3724)==keep+minimum.Replace("\r\n","\n"),
         "insert both missing locale keys without touching comments, LF or unrelated settings");
    Test(Language.Config(gb,false,true,3724)==gb+"SET realmlist \"127.0.0.1\"\n"&&
         Language.Config("",false,true,3724)=="SET realmlist \"127.0.0.1\"\r\n",
         "no Korean assets keeps the original language and creates no locale key");
    Test(Language.Config("SET realmlist \"private.example\"\n",true,false,3724)==
         "SET realmlist \"private.example\"\nSET locale \"koKR\"\nSET installLocale \"koKR\"\n",
         "Korean setup with local connection unselected preserves the realm");
    Test(Reject(()=>Language.Config("SET locale \"enUS\n",true,true,3724))&&
         Reject(()=>Language.Config("SET installLocale \"enUS\n",true,true,3724))&&
         Reject(()=>Language.Config("SET realmlist \"x\" extra",true,true,3724))&&
         Reject(()=>Language.Config(gb,true,true,65536)),"broken setting or invalid port fails before write");
    Test(Language.Config("SET locale \"enUS\"\nSET Locale \"enGB\"\n",true,true,3724)
      =="SET locale \"koKR\"\nSET Locale \"koKR\"\nSET installLocale \"koKR\"\nSET realmlist \"127.0.0.1\"\n","all duplicated language assignments agree");
    Test(Language.Config("SET installLocale \"enUS\"\nSET INSTALLLOCALE \"enGB\"\n",true,false,3724)
      =="SET installLocale \"koKR\"\nSET INSTALLLOCALE \"koKR\"\nSET locale \"koKR\"\n","all duplicated install locale keys agree");
    var clientPage=new Core();clientPage.ClientSettings(true);
    Test(clientPage.ClientSelected&&clientPage.On.Contains("remember")&&clientPage.On.Contains("local")&&
         !clientPage.On.Contains("locale"),"client settings waits for actual Korean data and remembers the game");
    var keepRealm=new Core();keepRealm.ClientSettings(false);
    Test(keepRealm.ClientSelected&&!keepRealm.On.Contains("local")&&!keepRealm.On.Contains("locale"),
         "disabling the connection choice keeps automatic language inspection independent");
    var standard=GameConnection.Parse(next);
    var changedPort=GameConnection.Parse(korean);
    Test(standard.Local(3724)&&!standard.CanFix(3724)&&standard.CanFix(36724)&&!standard.Local(36724)&&
      standard.Summary(36724).Contains("포트 다름"),"detect a local client using the default port against a different login port");
    Test(!changedPort.CanFix(36724)&&changedPort.CanFix(3724)&&!standard.SameTarget(changedPort)&&
      GameConnection.Parse(Language.Config(korean,false,true,3724)).Local(3724),"changed local port requires a new confirmation, verified return to default");
    Test(!standard.CanFix(0)&&!standard.Local(0)&&!standard.CanFix(65536)&&!before.CanFix(0)&&
      !GameConnection.Parse("SET realmlist localhost:0").CanFix(3724)&&!GameConnection.Parse("SET realmlist localhost:65536").CanFix(3724),"invalid client or login port cannot be repaired automatically");
    Test(!GameConnection.Parse("SET realmlist other.invalid:3724").CanFix(36724)&&
      !GameConnection.Parse(next+"SET portal localhost:3724\n").CanFix(36724)&&
      !GameConnection.Parse(next+"SET portal localhost:1118\n").Local(3724)&&
      !GameConnection.Parse(next+"SET realmlist localhost:4242\n").CanFix(36724),"custom, conflicting or mixed profiles never trigger a local port rewrite");
    var broken=GameConnection.Parse(next+"SET portal \"truncated\n");
    Test(broken.Conflicting&&!broken.Local(3724)&&!broken.CanFix(36724),"malformed portal blocks local confirmation and repair");
    var custom=old.Replace("logon.stormforge.gg:1118","example.invalid:1118");
    Test(Language.Config(custom,false,true,3724)==custom&&!GameConnection.Parse(custom).Local(3724)&&
      !GameConnection.Parse(custom).CanRepair,"retain a custom portal and do not imply local login");
    Test(!GameConnection.Parse(old+"SET realmlist \"different.invalid\"\n").CanRepair&&
      !GameConnection.Parse(old.Replace("127.0.0.1","example.invalid")).CanRepair,"no automatic repair of mixed custom realms");
    Test(GameConnection.Parse("SET portal\"other.example:1118\"\n").OtherPortal&&
      !Language.Config("SET portal\"logon.stormforge.gg:1118\"\n",false,true,3724).Contains("stormforge"),
      "recognize compact quoted portal settings before confirming local login");
    var comments=Language.Config("# SET portal \"unchanged\"\n set PoRtAl LOGON.STORMFORGE.GG:1118   # note\n",false,true,3724);
    Test(comments.Contains("# SET portal \"unchanged\"")&&comments.Contains("# note")&&!comments.Contains("STORMFORGE")&&
       !comments.Contains("\r"),"portal cleanup preserves comments and line endings");
    Test(!GameConnection.Parse("SET portal \"logon.stormforge.gg:1118.invalid\"\n").CanRepair,
      "no substring match of similar portal names");
    Test(GameConnection.IsSF("Wow-SF_wod-64.exe")&&!GameConnection.IsSF("Wow-64.exe"),"tell SF and standard file names apart");
    Test(!Native.SelectionActive(0)&&!Native.SelectionActive(4)&&Native.SelectionActive(1)&&Native.SelectionActive(3),
      "only an active console selection blocks command input");
  }
  static void WorldWaitChecks(){
    var timed=new WorldWait();
    timed.Reset(true);
    Test(timed.Wait(0,0,false,false,0)&&timed.Wait(172,0,false,false,16384)&&
      timed.Wait(352,0,false,false,16384)&&!timed.Wait(353,0,false,false,16384),"shutdown flush extends wait only while progressing");
    timed.Reset(true);
    Test(timed.Wait(0,0,false,false,0)&&!timed.Wait(181,0,false,false,500),"small writes do not mask a stalled shutdown");
    timed.Reset();
    Test(timed.Wait(0,0,false,false,0)&&!timed.Wait(601,0,false,false,65536),"writes cannot extend world startup");
    timed.Reset();
    Test(timed.Wait(0,0)&&timed.Wait(600,0)&&!timed.Wait(601,0),"no disk progress retains normal world timeout");
    timed.Reset();
    Test(timed.Wait(0,null)&&!timed.Wait(601,null),"unknown I/O cannot extend startup");
    timed.Reset();
    Test(timed.Wait(1,30000)&&timed.Wait(580,100000)&&timed.Wait(612,210000)&&
      timed.Wait(725,310000)&&timed.Wait(892,600000),"recent measured world reads extend a slow launch");
    Test(!timed.Wait(1073,600000),"stalled world does not wait indefinitely");
    timed.Reset();
    Test(!timed.Wait(601,50000000),"new process cannot inherit an earlier read delta");
    timed.Reset();
    Test(timed.Wait(0,0)&&timed.Wait(600,1)&&!timed.Wait(601,2),"tiny transfers do not imply progress");
    timed.Reset();
    Test(timed.Wait(10,1)&&timed.Wait(590,600000)&&!timed.Wait(1801,9000000),"hard limit even when reading");
    timed.Reset(true);
    Test(timed.Wait(0,0)&&timed.Wait(180,0)&&!timed.Wait(181,0),"idle shutdown keeps the 3 minute cutoff");
    timed.Reset(true);
    Test(timed.Wait(0,null)&&!timed.Wait(181,null),"unmeasurable shutdown does not invent progress");
    timed.Reset(true);
    Test(timed.Wait(0,0)&&timed.Wait(165,100000)&&timed.Wait(300,120000)&&timed.Wait(360,120000),
      "same world reading after a shutdown request can finish normally");
    Test(!timed.Wait(481,120000),"shutdown expires when sustained reads stop");
    timed.Reset(true);
    Test(timed.Wait(175,null,true)&&timed.Wait(354,null,true)&&!timed.Wait(356,null,true),
      "port closing grants one grace period, never a new one for every tick");
    timed.Reset(true);
    Test(timed.Wait(150,null,true)&&timed.Wait(310,null,true,true)&&timed.Wait(360,null,true,true)&&
         !timed.Wait(491,null,true,true),"shutdown log marker counts exactly once");
    timed.Reset(true);
    Test(timed.Wait(0,0)&&timed.Wait(180,500)&&!timed.Wait(181,550),"tiny shutdown reads do not count");
    timed.Reset(true);
    bool slow=timed.Wait(0,0);
    for(int i=5;i<=1800;i+=5)slow&=timed.Wait(i,(ulong)i*20000);
    Test(slow&&!timed.Wait(1801,46000000,true,true),"busy world shutdown has a hard 30 minute cutoff");
    timed.Reset(true);
    Test(!timed.Wait(181,20000000),"a different PID cannot inherit previous shutdown activity");
    timed.Reset();
    Test(timed.Wait(600,null,true,true)&&!timed.Wait(601,null,true,true),"stale shutdown signals never extend launch");
    using(var p=System.Diagnostics.Process.GetCurrentProcess()){
      Test(WorldWait.ReadBytes(p).HasValue,"process read measurement available");
    }
  }
  static void InstallAndPlayChecks(string path){
    const long floor=50L*1024*1024*1024;
    foreach(bool server in new[]{true,false}){
      string kind=server?"server":"game";
      foreach(long transfer in new[]{0L,server?Package.Server.Bytes+Package.World.Bytes:Package.Client.Bytes}){
        long work=DirectInstall.RequiredSpace(server,transfer)+4096*(server?41000L:512L);
        var under=new InstallSpace(floor-1,work);
        Test(!under.Allowed&&under.Needed==floor&&IoBlocked(()=>under.Require())&&
          !under.FreeText.StartsWith("50"),kind+" blocks even one byte under the Windows 50 GB floor, download "+transfer);
        var edge=new InstallSpace(floor,work);
        Test(edge.Allowed&&edge.Needed==floor,kind+" allows exactly 50 GB with reserve included, download "+transfer);
        edge.Require();
      }
    }
    Test(!new InstallSpace(floor,floor).Allowed&&new InstallSpace(floor,floor).Needed==floor+SafeFiles.Reserve,
      "a larger real installation and its reserve take priority");
    Test(IoBlocked(()=>new InstallSpace(-1,1)),"unknown capacity cannot be treated as sufficient");
    var probe=Path.Combine(path,"install-capacity","missing","nested");
    var actual=InstallSpace.Inspect(probe,true,0);
    Test(actual.Free>0&&!Directory.Exists(probe),"lookup checks the existing volume without creating the destination");
    Test(IoBlocked(()=>InstallSpace.Inspect(@"\\invalid\share\install",false,0)),"network path cannot fall back to the system drive");
    using(var self=System.Diagnostics.Process.GetCurrentProcess()){
      var file=self.MainModule.FileName;
      var srv=new Service("월드 서버",file,Path.GetDirectoryName(file),36885);
      var owners=new Dictionary<int,HashSet<int>>();
      srv.Check(self,file,owners);
      using(var same=System.Diagnostics.Process.GetProcessById(self.Id))srv.Check(same,file,owners);
      srv.Match(owners);
      Test(srv.Pid==self.Id&&srv.State==ServiceState.Starting&&!srv.Blocked,"same PID and start time are one service");
    }
    Test(RealmRoute.Parse(new[]{"1\t8085\t1"},1)==8085,"one standard local realm");
    foreach (var rows in new[]{new string[0],new[]{"1\t8085\t1","2\t8090\t1"},new[]{"1\t8085\t0"},
      new[]{"2\t8085\t1"},new[]{"1\t0\t1"},new[]{"1\t65536\t1"},new[]{"1\tbad\t1"}})
      Test(RealmRoute.Parse(rows,1)==0,"no automatic offer on ambiguous or unsupported login records");
    var root=Path.Combine(path,"game-start-guard");
    var rt=new ServerRuntime(root);
    Directory.CreateDirectory(rt.Repack);
    Directory.CreateDirectory(Path.Combine(root,"KO_Patch"));
    string record=Path.Combine(root,@"KO_Patch\map-worker-choice.txt");
    File.WriteAllText(record,"8.1-map-workers-v1 keep\r\n");
    Test(MapWorkers.Reviewed(root)&&!MapWorkers.Automatic(root,"4"),"legacy keep stays manual");
    MapWorkers.SetAutomatic(root,"4",true);
    Test(MapWorkers.Automatic(root,"4")&&!MapWorkers.Automatic(root,"3")&&MapWorkers.Reviewed(root),
      "manual adjustment supersedes a previous automatic value");
    MapWorkers.SetAutomatic(root,"4",false);
    Test(!MapWorkers.Automatic(root,"4")&&MapWorkers.Reviewed(root),"switching off preserves manual choices");
    File.WriteAllText(record,"invalid");
    Test(!MapWorkers.Automatic(root,"4"),"incorrect settings markers must not grant automatic control");
    WorldWarmup.Probe instant=delegate(ServerRuntime server,ref ConsoleMark row,out string[] lines){
      lines=new[]{"EC> server info","Diff: 171 ms (loop period) | World::Update cost: 0.00 ms last, 182.56 ms avg over 300 ticks","EC>"};
      return null;
    };
    var gate=new PlayGate(instant);
    rt.ScanProblem=rt.Problem=rt.WorldProblem=null;
    rt.Config["Appender.Server"]="2,2,0,Server.log,w";
    rt.Login["Appender.Auth"]="2,2,0,Auth.log,w";
    var sql=rt.Sql;var auth=rt.Auth;var world=rt.World;
    DateTime born=DateTime.UtcNow.AddMinutes(-1);
    long now=100;
    Action check=()=>{gate.Refresh(rt,now);now+=1100;};
    check();Test(!gate.Allows(rt),"off blocks play");
    Test(Roster.ForWorld(rt,gate,new Snap{Ok=true}).Off,"offline overrides any last roster");
    int id=10;
    foreach(var service in rt.All){
      service.Pid=id++;service.Since=born;service.State=ServiceState.Starting;
      check();Test(!gate.Allows(rt),service.Name+" loading blocks play");
      service.State=ServiceState.Ready;
      check();Test(!gate.Allows(rt),service.Name+" port without current startup evidence blocks play");
    }
    var a=Path.Combine(rt.Repack,"Auth.log");var w=Path.Combine(rt.Repack,"Server.log");
    string login="Started auth database connection pool.\r\nUpdating Realm List...\r\nAdded realm \"QA\" at 127.0.0.1:8085.\r\n";
    string init="World initialized in 0 minutes 25 seconds\r\n";
    string online="Emucoach 5.4.8 Rev: 8.1 (worldserver-daemon) ready...\r\n  EmuCoach MoP Repack v8.1 is ONLINE - players can log in now.\r\n  Realm: QA   World port: 8085\r\n";
    File.WriteAllText(a,login);
    File.WriteAllText(w,init);
    check();Test(!gate.Allows(rt),"world init is earlier than log-in readiness");
    now+=16000;check();
    Test(gate.Unavailable&&!gate.Allows(rt),"a missing online announcement remains unconfirmed, not ready after a timeout");
    File.WriteAllText(w,init+online.Replace("8085","80850"));
    check();check();Test(!gate.Allows(rt),"wrong world port in the log");
    File.WriteAllText(w,init+online);File.SetLastWriteTimeUtc(w,born.AddSeconds(-1));
    check();check();Test(!gate.Allows(rt),"previous world log cannot unlock play");
    File.WriteAllText(w,init+online);
    File.SetLastWriteTimeUtc(a,born.AddSeconds(-1));
    check();check();Test(!gate.Allows(rt),"previous auth log cannot unlock play");
    File.WriteAllText(a,login);
    check();Test(!gate.Allows(rt),"first sight of online waits for a stable service set");
    check();Test(gate.Allows(rt),"all three and current login and world evidence enable play");

    // The real 8.1 world can print ONLINE well before its first update finishes.
    string[] good={"EC> server info","Diff: 171 ms (loop period) | World::Update cost: 0.00 ms last, 182.56 ms avg over 300 ticks","EC>"};
    int sent=0,reads=0;
    string[] response=null;
    string unavailable=null;
    var cold=new PlayGate(delegate(ServerRuntime server,ref ConsoleMark row,out string[] result){
      result=null;reads++;
      if(unavailable!=null)return unavailable;
      if(row==null){sent++;row=new ConsoleMark(120,9001,7,new string[0]);return null;}
      result=response;
      return null;
    });
    // Attaching to a world that has already completed the whole cold-start
    // interval should use the same 10 second check as a game launch.
    var oldBirth=DateTime.UtcNow.AddHours(-1);
    foreach(var service in rt.All)service.Since=oldBirth;
    File.SetLastWriteTimeUtc(w,oldBirth.AddMinutes(1));
    cold.Refresh(rt,0);cold.Refresh(rt,800);cold.Refresh(rt,10799);
    Test(cold.Warming&&sent==1,"reconnecting keeps the full ten second response window");
    cold.Refresh(rt,10800);
    Test(cold.Silent(rt)&&!cold.Allows(rt)&&sent==1,"older confirmed ONLINE log never restarts the five minute loader");
    cold.WorldAnswer(rt,world.Pid,world.Since,true);
    cold.Reset();sent=reads=0;response=good;
    cold.Refresh(rt,0);cold.Refresh(rt,800);cold.Refresh(rt,1500);
    Test(cold.Allows(rt)&&sent==1,"old world still accepts timely replies");
    cold.Reset();sent=reads=0;response=null;
    File.SetLastWriteTimeUtc(w,DateTime.UtcNow);
    cold.Refresh(rt,0);cold.Refresh(rt,800);cold.Refresh(rt,11800);
    Test(cold.Warming&&!cold.Silent(rt)&&sent==1,"old process but recent log still gets the cold window");
    foreach(var service in rt.All)service.Since=born;
    cold.Reset();sent=reads=0;
    cold.Refresh(rt,0);cold.Refresh(rt,800);
    Test(!cold.Allows(rt)&&cold.Warming&&sent==1&&!cold.BeginMeasurement(),"ONLINE not enough; no parallel F5 command during warm-up");
    var raw=new Snap{Ok=true,WorldPid=world.Pid};
    raw.All.Add(new Ent{Bot=true,Team=67,InWorld=true,Map=870});
    var joining=Roster.ForWorld(rt,cold,raw);
    Test(joining.Checking&&!joining.Ok&&!joining.Off&&joining.All.Count==0,"no population during first world probe");
    cold.Refresh(rt,11000);cold.Refresh(rt,85000);
    Test(!cold.Allows(rt)&&cold.Warming&&sent==1&&reads==3&&cold.Hint.Contains("대기"),"single pending startup probe even through long HDD wait");
    response=good;
    cold.Refresh(rt,88000);
    Test(!cold.Allows(rt)&&cold.Warming,"do not count a stale slow reply as immediate readiness");
    cold.Refresh(rt,91000);cold.Refresh(rt,92000);
    Test(cold.Allows(rt)&&!cold.Warming&&sent==2&&!cold.NeedsConsent,"fresh quick reply completes cold start");
    Test(Roster.ForWorld(rt,cold,raw).Checking,"memory read before the first positive answer cannot be replayed");
    var emptyLive=new Snap{WorldPid=world.Pid,Ok=true};
    Test(Roster.ForWorld(rt,cold,emptyLive)==emptyLive&&global::Main.PlayerText(false,emptyLive,DateTime.UtcNow)=="접속자 0명","confirmed empty live roster remains zero");
    var counted=new Snap{WorldPid=world.Pid,Ok=true};
    counted.All.AddRange(raw.All);
    Test(Roster.ForWorld(rt,cold,counted)==counted&&FieldReport.Factions(counted,DateTime.UtcNow,true).Contains("호드 1"),"responding world preserves bot count and faction");
    Test(Roster.ForWorld(rt,cold,new Snap{WorldPid=world.Pid+1,Ok=true}).Checking,"foreign world cannot supply a map");
    Test(Roster.State(Roster.ForWorld(rt,cold,new Snap()))=="조회 실패","reader failure remains distinct");
    cold.Refresh(rt,120000);
    Test(sent==2&&reads==6,"no idle polling after startup");
    cold.Reset();sent=0;response=null;
    cold.Refresh(rt,130000);cold.Refresh(rt,131000);
    cold.Refresh(rt,131000+WorldWarmup.Limit+10);
    Test(cold.Silent(rt)&&!cold.Allows(rt)&&!cold.Warming&&sent==1&&cold.BeginMeasurement(),"unanswered cold start stays blocked and permits F5 recovery");
    var stuck=Roster.ForWorld(rt,cold,counted);
    Test(stuck.Unverified&&!stuck.Checking&&!stuck.Off&&!stuck.Ok&&stuck.All.Count==0&&
      !FieldReport.Fresh(stuck,DateTime.UtcNow),"no coordinates or counts on silent world");
    Test(global::Main.PlayerText(false,stuck,DateTime.UtcNow)=="접속 미확인"&&
      global::Main.BotText(false,stuck,DateTime.UtcNow)=="접속 봇 미확인","dashboard and diagnostics do not conflate timeout with zero");
    Test(Roster.Heading(stuck)=="월드 응답 미확인"&&Roster.Groups(stuck,true).Single().B=="실시간 집계 대기"&&
      Roster.Groups(stuck,false).Single().B=="실시간 집계 대기"&&FieldReport.Factions(stuck,DateTime.UtcNow,true)==Roster.State(stuck),
      "all-map, dungeon totals and field factions withhold last counts");
    var savedView=new SavedWorldState();
    var logPoint=new MeterPoint(rt,new LiveWorld(rt,savedView),savedView,stuck,null,false,null);
    Test(logPoint.Phase=="응답 미확인"&&logPoint.Bots=="—"&&logPoint.Users=="—","performance journal separates an unanswered world from zero");
    cold.EndMeasurement();
    cold.WorldAnswer(rt,world.Pid,world.Since,true);
    cold.Refresh(rt,490000);cold.Refresh(rt,491000);
    Test(cold.Allows(rt)&&!cold.Silent(rt),"manual fresh response can recover startup");
    Test(Roster.ForWorld(rt,cold,counted).Checking&&Roster.ForWorld(rt,cold,new Snap{Ok=true,WorldPid=world.Pid}).Ok,
      "a new reply requires a new sample");
    cold.Reset();unavailable="콘솔 사용 불가";
    cold.Refresh(rt,500000);cold.Refresh(rt,501000);
    Test(cold.NeedsConsent&&cold.Allows(rt)&&!cold.Warming,"unavailable console is not a verified server answer");
    Test(Roster.ForWorld(rt,cold,counted).Unverified,"console consent never confirms player counts");
    cold.Reset();unavailable=null;sent=0;
    response=new[]{good[0],good[1].Replace("300 ticks","0 ticks"),good[2]};
    cold.Refresh(rt,510000);cold.Refresh(rt,511000);cold.Refresh(rt,512000);
    Test(cold.Warming&&!cold.Allows(rt),"zero ticks after startup is not readiness");
    response=good;cold.Refresh(rt,515000);cold.Refresh(rt,516000);
    Test(cold.Allows(rt)&&sent==2,"startup retries only after completed, non-measurable reply");
    cold.Reset();sent=0;response=null;
    cold.Refresh(rt,520000);cold.Refresh(rt,521000);world.Pid++;
    response=good;cold.Refresh(rt,522000);cold.Refresh(rt,523000);
    Test(!cold.Allows(rt)&&sent==2,"pending console row cannot move between processes");
    world.Pid--;
    cold.Reset();sent=0;response=null;
    cold.Refresh(rt,530000);cold.Refresh(rt,531000);
    File.WriteAllText(a,login.Replace("8085","9085"));File.SetLastWriteTimeUtc(a,born.AddSeconds(5));cold.Refresh(rt,532000);
    Test(!cold.Warming&&!cold.Allows(rt)&&cold.Unavailable&&cold.BeginMeasurement(),"lost route ends the pending startup probe and releases diagnostics");
    cold.EndMeasurement();File.WriteAllText(a,login);File.SetLastWriteTimeUtc(a,born.AddSeconds(6));
    response=good;cold.Refresh(rt,533000);cold.Refresh(rt,534000);
    Test(sent==2&&!cold.Allows(rt),"a recovered route needs a current answer");
    cold.Refresh(rt,535000);
    Test(cold.Allows(rt),"current answer unlocks a recovered route");
    cold.Reset();sent=0;response=new[]{good[0],good[1].Replace("300 ticks","0 ticks"),good[2]};
    for(int step=0;step<30;step++)cold.Refresh(rt,540000+1000*step);
    Test(sent==3&&cold.Silent(rt)&&!cold.Allows(rt)&&!cold.Warming,"three empty responses cap retries and leave recovery to F5");
    long readySession=gate.Session;
    gate.WorldAnswer(rt,world.Pid,world.Since,false);
    check();check();
    Test(!gate.Allows(rt)&&gate.Unavailable&&gate.Hint.Contains("월드 지연 조회")&&gate.Session!=readySession,
      "a timed out world is still blocked even when log and TCP remain ready");
    Test(Roster.ForWorld(rt,gate,new Snap{Ok=true,WorldPid=world.Pid}).Unverified,"even freshly read memory cannot override a timed-out F5");
    gate.WorldAnswer(rt,world.Pid,world.Since.AddSeconds(-1),true);
    gate.WorldAnswer(rt,world.Pid+1,world.Since,true);
    gate.Reset();check();check();
    Test(!gate.Allows(rt),"no recovery from stale answers or a UI-only reset");
    gate.WorldAnswer(rt,world.Pid,world.Since,true);
    check();check();Test(gate.Allows(rt),"a matching live reply restores play");
    Test(Roster.ForWorld(rt,gate,new Snap{Ok=true,WorldPid=world.Pid}).Ok,"current samples return after F5 recovery");
    gate.WorldAnswer(rt,world.Pid,world.Since,false);
    world.Since=born.AddSeconds(3);check();check();
    Test(gate.Allows(rt),"a new world does not inherit a hung session");
    world.Since=born;check();check();
    // The login service publishes the destination the client will use next.
    // A different, valid realm must not mask a bad entry for this world.
    var previous=gate.Session;
    File.WriteAllText(a,login.Replace(":8085.",":8095.")+"Added realm \"Other\" at 127.0.0.1:8085.\r\n");
    check();check();
    Test(!gate.Allows(rt)&&gate.Unavailable&&gate.Hint.Contains("8095")&&gate.Hint.Contains("8085")&&gate.Session!=previous,"wrong advertised world port for the matching realm");
    File.AppendAllText(a,"Updated realm \"QA\" at localhost:8085.\r\n");
    check();Test(!gate.Allows(rt),"corrected row still needs two samples");
    check();Test(gate.Allows(rt),"updated login address matches current world");
    File.AppendAllText(a,"Updated realm \"QA\" at 127.0.0.1:8195.\r\n");
    check();Test(!gate.Allows(rt)&&gate.Unavailable,"a later address change revokes a cached launch");
    File.WriteAllText(a,login.Replace("\"QA\"","\"Another realm\""));
    check();check();Test(!gate.Allows(rt),"unrelated realm name cannot prove login readiness");
    File.WriteAllText(a,login.Replace(":8085.",":80850."));
    check();check();Test(!gate.Allows(rt),"no prefix match for malformed advertised port");
    File.WriteAllText(a,login+"Added realm \"QA\" at 127.0.0.1:8185.\r\n");
    check();check();Test(!gate.Allows(rt),"duplicate names with ambiguous ports cannot prove readiness");
    File.WriteAllText(a,login.Replace("127.0.0.1:8085","example.invalid:8185"));
    check();check();Test(gate.Allows(rt),"external port forwarding is not a local route repair");
    File.WriteAllText(a,login);check();check();
    var session=gate.Session;
    foreach(var s in rt.All){
      s.Pid++;
      Test(!gate.Allows(rt),"changed PID invalidates button before next tick "+s.Name);
      check();Test(!gate.Allows(rt),"changed PID needs new evidence "+s.Name);
      check();Test(gate.Allows(rt),"reconfirmed process set "+s.Name);
      s.Since=s.Since.AddSeconds(s==sql?-1:1);
      Test(!gate.Allows(rt),"reused PID invalidates previous start time "+s.Name);
      check();check();
    }
    Test(gate.Allows(rt)&&session!=gate.Session,"new session never completes a previous click");
    foreach(var state in new[]{ServiceState.Starting,ServiceState.Off,ServiceState.Conflict,ServiceState.Unknown}){
      auth.State=state;check();Test(!gate.Allows(rt),"auth "+state+" revokes permission");
      auth.State=ServiceState.Ready;check();check();
    }
    sql.Since=auth.Since.AddSeconds(2);check();check();Test(!gate.Allows(rt)&&gate.Unavailable,"SQL restart cannot reuse previous connection evidence");
    sql.Since=born.AddSeconds(-2);check();check();
    rt.ScanProblem="unknown";check();Test(!gate.Allows(rt),"listener scan failure blocks play");
    rt.ScanProblem=null;check();check();
    rt.WorldProblem="unverified";check();Test(!gate.Allows(rt),"world file failure blocks play");
    rt.WorldProblem=null;check();check();
    File.AppendAllText(w,"Halting process...\r\n");
    check();check();Test(!gate.Allows(rt),"shutdown record revokes the button even before listener closure");
    File.WriteAllText(w,init+online);File.WriteAllText(a,login+"Closing down DatabasePool 'auth'.\r\n");
    check();check();Test(!gate.Allows(rt),"auth shutdown record blocks");
    Directory.CreateDirectory(Path.Combine(rt.Repack,"logs"));
    rt.Config["LogsDir"]="logs";
    rt.Config["Appender.Server"]="2,2,0,Current.log,w";
    File.WriteAllText(Path.Combine(rt.Repack,"logs","Current.log"),init+online);
    File.WriteAllText(a,login);
    check();check();Test(gate.Allows(rt),"configured log directory and filename");
    rt.Login["Appender.Auth"]="2,2,0,Auth.log,a";
    check();check();Test(!gate.Allows(rt),"appended evidence from an unbounded previous session is not current");
  }

  static void FreshDatabaseTests(string path){
    Test(Core.TransferProgress(0,2000000)==0&&Core.TransferProgress(1500000,2000000)==75,
      "DB transfer progress reports the bytes sent");
    Test(Core.TransferProgress(1999999,2000000)==99&&Core.TransferProgress(2000000,2000000)==-1,
      "writing the final byte cannot mark a pending SQL operation complete");
    var parent=Path.Combine(path,"first-install");
    var stage=SafeFiles.Stage(parent);
    var dest=Path.Combine(parent,"MOPPREMIUM");
    var rt=new ServerRuntime(stage,true);
    Func<string,bool,bool> batched=(publish,backup)=>rt.SqlArguments(publish,backup).Contains(" --sync-binlog=64");
    Test(!batched(dest,false)&&!batched(null,true)&&!batched(stage,true),"no batching before backup, without publication or when editing in place");
    Test(!new ServerRuntime(stage).SqlArguments(dest,true).Contains("sync-binlog")&&
      !new ServerRuntime(dest,true).SqlArguments(dest,true).Contains("sync-binlog"),"ordinary startup and an existing installation retain the MySQL defaults");
    Test(!batched(Path.Combine(path,"MOPPREMIUM"),true)&&!batched(Path.Combine(parent,"another"),true),
      "no batching for a different installation root");
    Test(batched(dest,true)&&rt.SqlArguments(dest,true).Contains("--bind-address=127.0.0.1 --mysqlx=OFF --port="+rt.Sql.Port)
      &&rt.SqlArguments(dest,true)==rt.SqlArguments(null,false)+" --sync-binlog=64","only a private fresh install writer batches binary log flushes");
    Directory.CreateDirectory(dest);
    Test(!batched(dest,true),"an existing destination cannot use fresh-install settings");
    var db=Path.Combine(stage,@"Database\_Server\mysql\data");
    Directory.CreateDirectory(db);
    var index=Path.Combine(db,"binlog.index");
    var existing=Path.Combine(db,"binlog.000007");
    var fresh=Path.Combine(db,"binlog.000008");
    File.WriteAllText(index,".\\binlog.000007\n");
    File.WriteAllText(existing,"preserve");
    var batch=new InstallLogBatch(stage);
    Test(IoBlocked(()=>batch.Finish()),"an old binary log alone is not evidence of successful writes");
    File.AppendAllText(index,".\\binlog.000008\n");
    File.WriteAllText(fresh,"checked");
    using(var lockNew=new FileStream(fresh,FileMode.Open,FileAccess.Read,FileShare.None))
      Test(IoBlocked(()=>batch.Finish()),"an in-use new log blocks publication");
    using(var lockIndex=new FileStream(index,FileMode.Open,FileAccess.Read,FileShare.None))
      Test(IoBlocked(()=>batch.Finish()),"an in-use log index blocks publication");
    using(var lockOld=new FileStream(existing,FileMode.Open,FileAccess.Read,FileShare.None))
      Test(batch.Finish()==1,"old binary logs are not opened for write");
    Test(File.ReadAllText(existing)=="preserve"&&File.ReadAllText(fresh)=="checked","a disk flush does not edit the binary log");
    File.WriteAllText(fresh,"");
    Test(IoBlocked(()=>batch.Finish()),"empty log blocks installation");
    Test(IoBlocked(()=>new InstallLogBatch(dest)),"non-staging folders cannot be sealed as new installations");
  }
  static void WorldShutdownTests(){
    var id=new DateTime(2026,12,31,0,1,2);
    var ack="모든 캐릭터를 저장했습니다.";
    string[] prior={"before","","EC> server info","last line"};
    var s=new SaveReceipt(20,id,new ConsoleMark(120,9001,14,prior));
    Test(!s.Confirmed&&!s.Ready(60)&&s.Matches(20,id)&&!s.Matches(20,id.AddSeconds(1))&&!s.Matches(21,id),"save receipt bound to the original process, time alone never unlocks shutdown");
    Test(!s.Observe(10,new[]{"before","","EC> server info","last line","EC> saveall"})&&!s.Confirmed,"save command still in flight");
    Test(!s.Observe(10,prior.Concat(new[]{"saveall","그런 명령어가 없습니다","EC>"}).ToArray()),"unrecognized world save does not count");
    Test(!s.Observe(10,prior.Concat(new[]{"save",ack,"EC>"}).ToArray())&&
         !s.Observe(10,prior.Concat(new[]{"EC> saveall","로그 "+ack,"EC>"}).ToArray()),"require exact saveall echo and response");
    Test(!s.Observe(10,prior.Concat(new[]{"saveall","EC>","saveall",ack,"EC>"}).ToArray()),"another command cannot confirm a failed save");
    Test(!s.Observe(10,new[]{"before","","saveall",ack,"EC>"})&&!s.Observe(10,prior.Concat(new[]{"EC>","saveall",ack,"EC>"}).ToArray()),"old or displaced echo cannot confirm save");
    Test(s.Observe(10,prior.Concat(new[]{"saveall",ack,"EC>"}).ToArray())&&s.Confirmed&&!s.Ready(4)&&s.Ready(5),"Korean 8.1 save receipt retains cancellation period");
    var old=new SaveReceipt(20,id,new ConsoleMark(120,40,39,prior));
    Test(!old.Observe(33,new[]{"before","","EC> server info","last line","saveall","unknown","EC>"}),"scrolled error cannot count");
    Test(old.Observe(33,prior.Concat(new[]{"EC> saveall","All players saved.","EC>"}).ToArray()),"original string 15 in a scrolled console");
    var stale=new SaveReceipt(20,id,new ConsoleMark(120,40,39,new[]{"a","b","saveall",ack}));
    Test(!stale.Observe(31,new[]{"a","b","saveall",ack,"a","b","saveall",ack,"EC>"}),"ambiguous repeated output cannot confirm save");
    Test(!ConsoleMark.Idle(7,"EC> sav")&&ConsoleMark.Idle(0,"")&&ConsoleMark.Idle(4,"EC>")&&!ConsoleMark.Idle(0,"EC>"),"preserve other console input");
    string p=AiStartup.PromptKey;
    Func<string,WorldDocument> doc=t=>new WorldDocument(t,"");
    string cfg="PlayerBots.AI.Enabled = 1\r\n"+p+"  =  1   # keep\r\nPlayerBots.AI.Model = \"local.gguf\"\r\n";
    var live=doc(cfg);
    Test(AiStartup.CanUseSaved(live,true)&&!AiStartup.CanUseSaved(live,false),"offer saved AI only with a known local model");
    Test(live.Render(new Dictionary<string,string>{{p,"0"}},false)==cfg.Replace("  =  1","  =  0"),"do not touch model, AI choice or other options suppressing startup question");
    Test(AiStartup.CanUseSaved(doc(cfg.Replace("Enabled = 1","Enabled = 0")),false),"AI off needs no model");
    Test(!AiStartup.CanUseSaved(doc(cfg+p+"=1\n"),true)&&!AiStartup.CanUseSaved(doc(cfg.Replace("  =  1","  =  0")),true)&&
         !AiStartup.CanUseSaved(doc(cfg.Replace("Enabled = 1","Enabled = 2")),true)&&!AiStartup.CanUseSaved(doc(p+"=1\n"),true),"unknown, duplicate or already settled settings are not silently overwritten");
  }
  static void States(string path){
    Test(GameIme.Pulse(1,false)&&!GameIme.Pulse(0,false)&&!GameIme.Pulse(0x8001,false)&&
         !GameIme.Pulse(1,true)&&!GameIme.Pulse(0x8000,false),"right Alt short and held inputs");
    Test(Enumerable.Range(0,128).All(m=>GameIme.Desired(m,m)==(m^1)&&GameIme.Desired(m,m^1)==-1)
         &&GameIme.Desired(-1,0)==-1&&GameIme.Desired(0,-1)==-1,"IME preserves native changes and ignores unavailable input");
    var ctrlChannel=E81Channel.For("control");
    var talkChannel=E81Channel.For("chat");
    var controlStep=new ReleaseStatus{Channel=ctrlChannel};
    var chatStep=new ReleaseStatus{Channel=talkChannel};
    var hints=E81Channel.All.Select(c=>new ReleaseStatus{Channel=c,Installed=c.Floor,Info=new E81Info{Channel=c,Version=c.Floor},Confirmed=true}).ToArray();
    var hintLauncher=hints.Single(s=>s.Channel.Id=="launcher");
    var hintAddon=hints.Single(s=>s.Channel.Id=="chat");
    Test(ReleaseStatus.UpdateHint(null).Contains("다시 확인")&&ReleaseStatus.UpdateHint(hints).Contains("10분"),"idle and unavailable hints are distinct");
    hintLauncher.Info.Version=new Version(99,0,0);
    Test(ReleaseStatus.UpdateHint(hints).Contains("통합 채팅 종료")&&!ReleaseStatus.UpdateHint(hints).Contains("게임을"),"only the launcher needs chat closed");
    hintAddon.Info.Version=new Version(99,0,0);
    string bothHint=ReleaseStatus.UpdateHint(hints);
    Test(bothHint.Contains("통합 채팅")&&bothHint.Contains("게임을 종료"),"both pending updates show both requirements");
    hintLauncher.Confirmed=false;
    Test(ReleaseStatus.UpdateHint(hints).Contains("다시 확인"),"unknown release does not become successful");
    hintLauncher.Confirmed=true;hintLauncher.Info.Version=hintLauncher.Installed;
    Test(!ReleaseStatus.UpdateHint(hints).Contains("통합 채팅")&&ReleaseStatus.UpdateHint(hints).Contains("게임을 종료"),"only addons require closing game");
    hintAddon.Installed=null;
    Test(!ReleaseStatus.UpdateHint(hints).Contains("게임을 종료"),"uninstalled addon is not a pending update");
    var pair=new[]{controlStep,chatStep};
    Test(BotPair.Guide(pair).Contains("선택해 설치"),"offer both addons on a clean client");
    controlStep.Installed=BotPair.Control;
    Test(BotPair.Guide(pair).Contains("봇 대화")&&BotPair.Guide(pair).Contains("공개 채널"),"offer absent chat without automatic install");
    chatStep.Installed=new Version(5,1,4);
    Test(BotPair.Guide(pair).Contains("5.3.0"),"explain missing bridge when chat lags");
    chatStep.Installed=BotPair.Chat;
    Test(BotPair.Guide(pair).Contains("파티 연동은 지원")&&BotPair.Guide(pair).Contains("대화 탭"),"legacy pair still supports party speech");
    controlStep.Installed=BotPair.ChatTabControl;
    Test(BotPair.Guide(pair).Contains("5.5.0"),"new control needs a matching chat tab");
    chatStep.Installed=BotPair.ChatTabChat;controlStep.Installed=BotPair.Control;
    Test(BotPair.Guide(pair).Contains("1.6.0"),"new chat needs a matching control tab");
    controlStep.Installed=BotPair.ChatTabControl;
    Test(!BotPair.Guide(pair).Contains("갱신")&&BotPair.Detail(ctrlChannel,pair).Contains("/봇 대화"),"current pair guide");
    Test(BotPair.Guide(pair).Contains("게임 안에서")&&BotPair.Detail(ctrlChannel,pair).Contains("확인할 수 없습니다"),"file state is distinct from in-game enablement");
    Test(BotPair.Prefer(talkChannel,new Version(5,1,4),BotPair.Chat)&&BotPair.Prefer(ctrlChannel,null,BotPair.Control),"prefer newer embedded bot files offline");
    Test(!BotPair.Prefer(ctrlChannel,BotPair.Control,BotPair.Control)&&!BotPair.Prefer(talkChannel,new Version(5,3,1),BotPair.Chat),"never shadow same or newer signed cache");
    Test(!BotPair.Has(E81Channel.For("gm"))&&BotPair.Prefer(E81Channel.For("gm"),new Version(1,2,1),new Version(1,2,2))&&!BotPair.Prefer(E81Channel.For("ko"),null,BotPair.Chat),"bot pair handling isolated from other channels");
    WorldShutdownTests();
    FreshDatabaseTests(path);
    InstallAndPlayChecks(path);
    InstallCompatibilityTests(path);
    WorldWaitChecks();
    FeedbackChecks(path);
    InstallMediaChecks(path);
    HomeAndSetup(path);
    var v=new InstallState{Server=Present.Yes,Game=Present.Yes,Korean=Present.Yes,Model=Present.Yes,EnabledAI=true,Ai=true};
    var r=E81Channel.All.Select(c=>new ReleaseStatus{Channel=c,Info=new E81Info{Channel=c,Version=c.Floor},Installed=c.Floor,Confirmed=true}).ToArray();
    Func<bool,BeforeStart> gate=game=>LaunchCheck.Inspect(v,r,game,true).Result;
    Test(gate(true)==BeforeStart.Ready&&gate(false)==BeforeStart.Ready,"guard allows completed installs");
    v.Server=Present.No;Test(gate(false)==BeforeStart.MissingServer,"missing server route");
    v.Server=Present.Failed;Test(gate(false)==BeforeStart.Failed,"failed install check never becomes missing");
    v.Server=Present.Checking;Test(gate(false)==BeforeStart.Checking,"checking is not installed");
    v.Server=Present.Yes;v.Korean=Present.No;Test(gate(false)==BeforeStart.MissingKo,"mandatory Korean");
    v.Korean=Present.Failed;Test(gate(false)==BeforeStart.Failed,"Korean data unreadable");
    v.Korean=Present.Yes;v.Game=Present.No;Test(gate(true)==BeforeStart.MissingGame&&gate(false)==BeforeStart.Ready,"server and game are independent");
    v.Game=Present.Yes;v.Ai=false;v.Model=Present.No;v.EnabledAI=false;
    Test(gate(true)==BeforeStart.Ready,"off is never changed by game start");
    v.EnabledAI=true;Test(LaunchCheck.Inspect(v,r,true,true).Required.SequenceEqual(new[]{"ai"}),"AI on with missing model");
    Test(gate(false)==BeforeStart.InstallModel,"server needs the configured AI model");
    v.Model=Present.Failed;Test(gate(true)==BeforeStart.Failed&&gate(false)==BeforeStart.Failed,"failed AI check");
    v.Model=Present.Yes;v.Ai=true;
    var controller=r.Single(k=>k.Channel.Id=="control");
    controller.Installed=null;
    Test(LaunchCheck.Inspect(v,r,true,true).Required.SequenceEqual(new[]{"control"}),"install the missing controller only");
    controller.Installed=controller.Info.Version;
    r[1].Installed=null;r[2].Missing=true;
    Test(LaunchCheck.Inspect(v,r,true,true).Required.SequenceEqual(new[]{"gm","chat"}),"both addon packages requested, no extras");
    r[1].Installed=r[1].Info.Version;r[2].Missing=false;r[2].Modified=true;
    Test(gate(true)==BeforeStart.Install&&!r[2].Pending,"changed file needs consent, never silently replaced");
    r[2].Modified=false;r[1].Confirmed=false;
    Test(gate(false)==BeforeStart.Offline&&gate(true)==BeforeStart.Failed,"offline cannot masquerade as latest");
    Test(ReleaseNotice.Describe(r,false,false,false,"").Text.Contains("실패"),"cached manifest is not confirmed");
    r[1].Confirmed=true;
    Test(ReleaseNotice.Describe(r,false,false,false,"").Text.Contains("없습니다"),"no update on verified results");
    Test(ReleaseNotice.Describe(r,true,false,false,"").Text.Contains("확인 중"),"checking badge");
    Test(ReleaseNotice.Describe(r,false,true,false,"").Caution,"failure badge");
    r[1].Installed=new Version(0,9,0);
    Test(gate(false)==BeforeStart.Update&&gate(true)==BeforeStart.Install,"server routes to updates and game asks for consent");
    Test(ReleaseNotice.Describe(r,false,false,false,"").Text.Contains("게시일 확인 실패"),"no fabricated date");
    string meta="{\"tag_name\":\"test\",\"draft\":false,\"prerelease\":false,\"published_at\":\"2025-05-06T09:01:02Z\"}";
    Func<string,DateTimeOffset?> parse=t=>ReleaseDates.Parse(new MemoryStream(Encoding.UTF8.GetBytes(t)),"test");
    Test(!parse(meta.Replace("false","true")).HasValue&&!parse(meta.Replace("test","else")).HasValue&&
         !parse(meta.Replace("2025","XXXX")).HasValue&&!parse("{}").HasValue,"reject preview, wrong tag or missing date");
    r[1].Published=parse(meta);
    Test(r[1].Published.HasValue&&ReleaseNotice.Describe(r,false,false,false,"").Text.Contains(ReleaseDates.LocalDay(r[1].Published.Value)),"date from verified release tag");
    Test(!ArchiveSource.Allowed(new Uri("https://drive.google.com.example.invalid/"))&&!ArchiveSource.Allowed(new Uri("http://drive.google.com/"))&&
         ArchiveSource.Allowed(new Uri("https://drive.usercontent.google.com/download")),"pinned Drive destination");
    Test(ArchiveSource.ValidRange(206,"bytes 30-99/100",70,30,100)&&!ArchiveSource.ValidRange(200,null,70,30,100)&&
         !ArchiveSource.ValidRange(206,"bytes 31-99/100",69,30,100),"reject mismatched resume");
    Test(InstallState.CheckServer(path)==Present.No&&InstallState.CheckGame(null)==Present.No,"empty location not installed");
    Test(!InstallState.Text(Present.Failed).Contains("설치")&&!InstallState.Text(Present.Checking).Contains("설치"),"no checkmark during failure or checking");
    var snap=new Snap{Ok=true};
    Test(global::Main.PlayerText(false,snap,snap.At)=="접속자 0명","zero confirmed");
    Test(global::Main.PlayerText(true,snap,snap.At)=="서버 꺼짐"&&Roster.State(new Snap{Off=true})=="서버 꺼짐","stopped is not zero");
    Test(global::Main.PlayerText(false,snap,snap.At.AddSeconds(7))=="조회 실패"&&Roster.State(new Snap())=="조회 실패","stale and failure never count");
    Test(global::Main.PlayerText(false,null,snap.At)=="접속 확인 중","pending roster");
    snap.All.Add(new Ent{Name="하늘",Map=36,Team=469,InWorld=true});
    snap.All.Add(new Ent{Name="대지",Map=36,Team=67,InWorld=true});
    snap.All.Add(new Ent{Name="돌",Map=36,Bot=true,InWorld=true});
    snap.All.Add(new Ent{Name="옮김",Map=36,InWorld=false});
    snap.All.Add(new Ent{Name="대륙",Map=870,Bot=true,InWorld=true});
    Test(global::Main.BotText(false,snap,snap.At)=="접속 봇 2명"&&global::Main.BotText(false,new Snap{Ok=true,At=snap.At},snap.At)=="접속 봇 0명","online bot text uses only fresh bot records");
    Test(global::Main.BotText(true,snap,snap.At).Contains("꺼짐")&&global::Main.BotText(false,null,snap.At).Contains("확인 중")&&
      global::Main.BotText(false,snap,snap.At.AddSeconds(7)).Contains("조회 실패")&&global::Main.BotText(false,new Snap(),snap.At).Contains("실패"),
      "bot count distinguishes off, pending, failed and stale");
    Test(BotLayout.Choices.Select(c=>c.Sum).SequenceEqual(new[]{74,155,310})&&BotLayout.Choices.All(c=>
      c.Update.EndsWith("WHERE zone_type_flags=1")&&!c.Update.Contains("force_enable")&&!c.Update.Contains("DELETE")),"only type 1 counts are edited");
    Test(IoBlocked(()=>BotLayout.Identify(new List<string>()))&&IoBlocked(()=>BotLayout.Identify(Enumerable.Repeat("1",74).ToList())),
      "unknown, incomplete or custom layouts never accepted");
    Test(BotLayout.Explain(BotLayout.Half,BotLayout.Low,"0").Contains("켜지 않습니다")&&
      BotLayout.Explain(BotLayout.Low,BotLayout.Default,"300").Contains("실제 접속 수"),"explain limits and preserve opt-out");
    var groups=Roster.Groups(snap,true);
    Test(snap.Players==3&&global::Main.PlayerText(false,snap,snap.At)=="접속자 3명","exclude bots, include connected players in transit");
    Test(groups.Count(g=>!g.Head)==1&&groups[0].A.Contains("죽음의 폐광")&&groups[0].B=="유저 2명   ·   봇 1명","same map totals without guessing instance ID");
    Test(Roster.Groups(snap,false).Any(g=>g.A=="판다리아"&&g.B.Contains("봇 1명")),"continent still present");
    Test(Roster.Matches(snap.All[0],"얼라이언스")&&Roster.Matches(snap.All[0],"하늘")&&Roster.Matches(snap.All[2],"죽음의 폐광"),"find by faction, name and place");
    Test(Roster.Faction(snap.All[1])=="호드"&&Roster.Faction(snap.All[2]).Contains("확인 불가")&&Roster.Place(snap.All[3]).Contains("확인 중"),"unknown faction and in-transit location");
    Test(!Roster.Groups(new Snap{Off=true},true)[0].B.Contains("0명")&&!Roster.Groups(new Snap(),true)[0].B.Contains("0명")&&
         Roster.Groups(new Snap{Ok=true},true)[0].B.Contains("유저 0명"),"other maps distinguish stopped, failed, empty");
    var world=new ServerRuntime(path);
    world.World.State=ServiceState.Ready;world.World.Pid=123;world.WorldProblem=null;
    var id=new LiveWorld(world);
    Func<int,LoadSample> sample=i=>new LoadSample{World=id,At=i,Cpu=10,Ram=40,Gpu=2,Vram=12,WorldCpu=3,WorldRam=16,Model=ModelState.Loaded};
    var chart=new LoadHistory();
    var h=chart.Add(sample(0));
    Test(h.Pc==Level.Checking&&h.Server==Level.Checking,"warmup");
    for(int i=2;i<=12;i+=2)h=chart.Add(sample(i));
    Test(h.Overall==Level.Good&&h.Bot==Level.Good&&h.AI==Level.Good,"healthy only with full observations");
    var burst=sample(14);burst.Cpu=99;
    Test(chart.Add(burst).Pc==Level.Checking,"one CPU burst does not alarm");
    for(int i=16;i<=56;i+=2){var s=sample(i);if(i%4==0)s.Cpu=95;else s.Gpu=100;h=chart.Add(s);}
    Test(h.Pc!=Level.High&&h.Server!=Level.High,"independent spikes do not accumulate");
    for(int i=58;i<=76;i+=2){var s=sample(i);s.Vram=96;h=chart.Add(s);}
    Test(h.Pc==Level.Medium&&h.AI==Level.Medium&&h.Bot==Level.Medium,"sustained medium warning");
    for(int i=78;i<=90;i+=2){var s=sample(i);s.Vram=96;h=chart.Add(s);}
    Test(h.Pc==Level.High&&h.Server==Level.Good&&h.AI==Level.High&&h.ModelLine.Contains("여유 부족"),"sustained video pressure, no claim of model failure");
    var absent=sample(92);absent.Vram=null;h=chart.Add(absent);
    Test(h.Overall==Level.Unknown&&h.AI==Level.Unknown&&Health.Percent(null)=="확인 불가","missing VRAM clears old warning without claiming normal");
    Test(chart.Add(sample(105)).Pc==Level.Checking,"reset history after gap");
    for(int i=107;i<=141;i+=2){var s=sample(i);s.WorldCpu=75;s.Cpu=86;h=chart.Add(s);}
    Test(h.Server==Level.High&&h.Headline.Contains("서버 과부하"),"world process sustained load");
    world.World.Pid=456;var restarted=sample(143);restarted.World=new LiveWorld(world);
    Test(chart.Add(restarted).Server==Level.Checking,"new process cannot inherit previous world pressure");
    var engines=new Dictionary<string,double>{{"pid_1_L_eng_0_engtype_3D",12},{"pid_2_L_eng_0_engtype_3D",17},{"pid_8_L_eng_1_engtype_Copy",9},{"pid_7_B_eng_0_engtype_3D",99}};
    Test(GpuCounters.Busiest(engines,"L")==29&&!GpuCounters.Busiest(engines,"X").HasValue,"busiest engine matches only selected adapter");
    string pre="Model name from config: "+Core.Model+"\n";
    Func<string,ModelState> parseModel=z=>ModelLog.Parse(new StringReader(z));
    Test(parseModel(pre+"CUDA out of memory\nFailed to load model")==ModelState.VideoMemoryError,"explicit VRAM failure");
    Test(parseModel(pre+"Out of memory\nFailed to load model")==ModelState.MemoryError&&parseModel(pre+"Failed to load model")==ModelState.Error,"general failures do not blame VRAM");
    Test(parseModel(pre+"CUDA out of memory\nEmbedded LLM initialized successfully with model: "+Core.Model)==ModelState.Loaded,"successful fallback");
    Test(parseModel(pre+"World initialized in 40s\nCUDA out of memory\nFailed to load model")==ModelState.Unknown,"ignore unrelated later errors");
  }
}
