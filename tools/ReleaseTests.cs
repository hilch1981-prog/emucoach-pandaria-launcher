using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
partial class ReleaseTests {
 static int passed;
 static void Test(bool valid,string name){if(!valid)throw new Exception(name);Console.WriteLine("PASS   "+name);passed++;}
 static bool Reject(Action a) {try{a();return false;}catch(InvalidDataException){return true;}}
 static int Main(string[] args) {
  try {
   string path=Path.GetFullPath(args[0]);Directory.CreateDirectory(path);
   if(path.Contains(@"\Repack\")||Directory.Exists(Path.Combine(path,"Database")))throw new Exception("Use an empty test folder.");
   string coinFile=Path.Combine(path,"coin.lua");
   DateTime launch=DateTime.UtcNow.AddMinutes(-4);
   long stamp=(long)(DateTime.UtcNow-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalSeconds;
   string request="\t[\"coinRequest82\"] = \""+stamp+"|123|999999|000000A1|시험|Local QA\",";
   File.WriteAllText(coinFile,request);
   var coin=CoinRequest.Read(coinFile,"test7",launch);
   Test(coin!=null&&coin.Account=="TEST7"&&coin.Character=="시험"&&coin.Realm=="Local QA"&&coin.Guid==161&&coin.Amount==999999,"coin request identity and maximum");
   Test(coin.Claim(path)&&!coin.Claim(path),"same coin request claimed once across restarts");
   Test(CoinRequest.Read(coinFile,"../bad",launch)==null,"reject invalid account path");
   Test(CoinRequest.Read(coinFile,"test7",DateTime.UtcNow.AddSeconds(3))==null,"reject request from previous game");
   foreach(string invalid in new[]{request.Replace("999999","1000000"),request.Replace("999999","0"),request.Replace("999999","1.5"),
            request.Replace("000000A1","00000000"),request.Replace("시험","'"),request.Replace(stamp.ToString(),(stamp-130).ToString()),
            request.Replace(stamp.ToString(),(stamp+60).ToString()),request.Replace("Request82","Request81")}){
     File.WriteAllText(coinFile,invalid);
     Test(CoinRequest.Read(coinFile,"test7",launch)==null,"invalid coin request rejected");
   }
   string gameDir=Path.Combine(path,"receipt-check");
   string mainToc=Path.Combine(gameDir,@"Interface\AddOns\GMminibar-LoA\GMminibar-LoA.toc");
   string receiptDir=Path.Combine(gameDir,@"Interface\AddOns\EC81CoinReceipt");
   string clientExe=Path.Combine(gameDir,"Wow.exe");
   CoinRequest.Prepare(clientExe);
   Test(!Directory.Exists(receiptDir),"skip receipt addon without minibar");
   Directory.CreateDirectory(Path.GetDirectoryName(mainToc));
   File.WriteAllText(mainToc,"## Interface: 50400");
   CoinRequest.Prepare(clientExe);
   Test(File.ReadAllText(Path.Combine(receiptDir,"EC81CoinReceipt.toc")).Contains("## LoadOnDemand: 1"),"receipt loads only on request");
   coin.WriteReceipt(gameDir,new CoinRequest.Quote{Balance=1000001});
   string dataFile=Path.Combine(receiptDir,"Result.lua");
   Test(File.ReadAllText(dataFile).Trim()=="EC81CoinResult = \""+stamp+"-123|161|999999|1000001\"","numeric receipt with confirmed balance");
   CoinRequest.Prepare(clientExe);
   Test(File.ReadAllText(dataFile).Trim()=="EC81CoinResult = nil","clear receipt on launch");
   States(path);
   var w=new WorkReport();
   foreach(var c in E81Channel.All){
     var manifestUri=new Uri(E81Feed.ManifestUrl(c));
     Test(E81Feed.Trusted(manifestUri)&&manifestUri.GetLeftPart(UriPartial.Path)==c.Releases+"/latest/download/EmuCoach-8.1.update"&&
          manifestUri.Query.StartsWith("?recheck=")&&manifestUri.AbsoluteUri!=E81Feed.ManifestUrl(c),c.Id+" independent latest metadata request");
     E81Bundle b=E81Feed.Get(path,c,w);
     Test(b!=null&&b.Origin.StartsWith("정식 배포"),c.Title+" release is online");
     var info=b.Info;
     if(c.Id=="launcher"&&args.Length==2&&args[1]=="--published"){
       Test(info.Version==LauncherUpdate.Current,"latest public launcher matches this release build");
       var setup=LauncherUpdate.CheckSetup(w);
       Test(setup.Version==info.Version&&setup.Hash==info.Hash,"setup and existing install agree on latest signed launcher");
       var link=c.Releases+"/latest/download/PandariaLauncher-EmuCoach-8.1.zip";
       Test(E81Bundle.Digest(E81Feed.Fetch(link,info.Size,w,"최신 ZIP 확인"))==info.Hash,
            "forum download is identical to the signed versioned launcher");
     }
     var publication=ReleaseDates.Published(info,w);
     Test(publication.HasValue,c.Id+" exact stable release date "+publication);
     Test(E81Feed.Known(path,c).Version==info.Version,c.Id+" signed manifest "+info.Version);
     Test(E81Feed.Get(path,c,w,true).Info.Hash==info.Hash,c.Id+" offline use");
     Test(E81Feed.Get(path,c,w).Origin.Contains("보관본"),c.Id+" verified reuse");
     Test(Reject(()=>E81Info.Parse(E81Channel.All.First(o=>o!=c),info.Signed)),c.Id+" rejects crossed channels");
     byte[] bad=info.Signed.ToArray();bad[bad.Length-18]=bad[bad.Length-18]==65?(byte)66:(byte)65;
     Test(Reject(()=>E81Info.Parse(c,bad)),c.Id+" bad signature");
     Test(Reject(()=>E81Info.Parse(c,Encoding.ASCII.GetBytes(Encoding.ASCII.GetString(info.Signed).Replace("18414\n","18415\n")))),c.Id+" rejects wrong build");
     byte[] zip=File.ReadAllBytes(E81Feed.Local(path,info.Name));
     if(c.Id=="ko"){
       var early=Path.Combine(path,"verify-before-extraction");
       var first=E81Feed.Local(early,info.Name);
       SafeFiles.Atomic(first,zip);
       Test(E81Feed.VerifiedPackage(early,info).SequenceEqual(zip),"pin signed Korean package for long extraction");
       var damaged=zip.ToArray();damaged[0]^=1;SafeFiles.Atomic(first,damaged);
       Test(Reject(()=>E81Feed.VerifiedPackage(early,info)),"changed local copy blocked before extracting server");
       const string archive="sql/updates/"+WorldDataFix.ArchiveFile;
       if(info.Version>=new Version(2,4,3)){
         string content=E81Bundle.Utf.GetString(b.Files[archive]);
         Test(WorldDataFix.ForFile(archive,content).Archive&&
             IoBlocked(()=>E81Bundle.CheckLauncher(archive,content,new Version(3,4,4))),
              "real signed objective migration requires archive support");
       }
     }
     zip[zip.Length/2]^=1;
     Test(Reject(()=>new E81Bundle(info,zip,w)),c.Id+" tampered zip");
     Test(Reject(()=>E81Feed.Compare(info,new E81Info{Channel=c,Version=new Version(0,1,0),Hash=info.Hash})),c.Id+" downgrade");
     Test(Reject(()=>E81Feed.Compare(info,new E81Info{Channel=c,Version=info.Version,Hash="X"})),c.Id+" prevents republishing under same number");
     foreach(string item in new[]{"../bad.lua","foo.exe","CON.lua","folder/../a.lua","x.lua:more","folder\\bad.lua","%2E/b.dll","./a.lua","A//b.lua"})
       Test(!E81Bundle.Allowed(c,c.Folder+"/"+item),c.Id+" invalid name refused "+item);
     Test(b.Files.Keys.All(k=>E81Bundle.Allowed(c,k)),c.Id+" validated "+b.Files.Count+" files");
     if(c.IsAddon) {
       string client=Path.Combine(path,"test-"+Guid.NewGuid().ToString("N"));
       string game=Path.Combine(client,"Wow-64.exe");
       string addons=Path.Combine(client,@"Interface\AddOns");
       var state=new ReleaseStatus{Channel=c,Info=info,Installed=info.Version};
       state.InspectFiles(game,b);
       Test(!state.Pending,c.Id+" leaves uninstalled addon alone");
       string toc=c.Toc(game);
       Directory.CreateDirectory(Path.GetDirectoryName(toc));
       File.WriteAllBytes(toc,b.Files[c.Folder+"/"+c.Folder+".toc"]);
       state.InspectFiles(game,b);
       Test(state.Pending&&state.Missing&&!state.Newer,c.Id+" detects missing files in current version");
       var job=new Core{Root=path,Client=client,Backup=new Snapshot(path,client)};
       job.Releases.Add(c.Id,b);
       int changes=job.Addon(c.Id,true);
       Test(changes==b.Files.Count-1,c.Id+" restores missing files");
       var custom=SafeFiles.Under(addons,b.Files.Keys.First(k=>k.EndsWith(".lua")));
       File.AppendAllText(custom,"\n-- local change");
       string hash=ServerFiles.Hash(custom);
       state.InspectFiles(game,b);
       Test(!state.Pending&&job.Addon(c.Id,false)==0&&ServerFiles.Hash(custom)==hash,c.Id+" leaves personal edits alone");
       job.Backup=new Snapshot(path,client);job.RepairAddons=true;
       Test(job.Addon(c.Id,false)==1&&ServerFiles.Hash(custom)==hash,c.Id+" manual repair previews changed file");
       Test(job.Addon(c.Id,true)==1&&ServerFiles.Hash(custom)!=hash,c.Id+" manual repair restores changed file");
       string original=SafeFiles.Under(job.Backup.Where,@"Client\"+custom.Substring(client.Length+1));
       Test(File.Exists(original)&&ServerFiles.Hash(original)==hash,c.Id+" manual repair backs up personal edit");
     }
     var newer=new E81Info{Channel=c,Version=new Version(info.Version.Major,info.Version.Minor,info.Version.Build+1),Hash="new"};
     E81Feed.Compare(info,newer);Test(true,c.Id+" accepts next version");
     int requests=0;
     Test(E81Feed.ConfirmLatest(newer,info,()=>{requests++;return newer;})==newer&&requests==1,c.Id+" retries an older signed redirect once");
     Test(Reject(()=>E81Feed.ConfirmLatest(newer,info,()=>{requests++;return info;}))&&requests==2,c.Id+" still rejects a downgrade on retry");
     var otherDigest=new E81Info{Channel=c,Version=info.Version,Hash="changed"};
     Test(Reject(()=>E81Feed.ConfirmLatest(info,otherDigest,()=>{requests++;return info;}))&&requests==2,c.Id+" never retries a changed digest at same version");
     Test(E81Feed.ConfirmLatest(info,newer,()=>{requests++;return info;})==newer&&requests==2,c.Id+" no extra request on normal update");
   }
   foreach(string uri in new[]{"http://github.com/a","https://localhost/a","https://github.com.bad.invalid","https://github.com@bad.invalid","https://github.com:8443/a","file:///C:/test"})
     Test(!E81Feed.Trusted(new Uri(uri)),"external redirect rejected "+uri);
   Test(E81Channel.ReadToc("## Version: 5.1\r\n")==new Version(5,1,0),"old bot version");
   Test(E81Channel.ReadToc("## Version: 1.10.0\n")>new Version(1,9,9),"numeric comparison");
   Test(E81Bundle.Allowed(E81Channel.For("ko"),"sql/updates/0012_text.sql"),"numbered migrations");
   Test(WorldDataFix.IsFix("sql/updates/0002_dbfix_item.sql")&&!WorldDataFix.IsFix("sql/updates/0001_text.sql"),"recognizes distinct world fix files");
   var fix=WorldDataFix.Parse("-- verify: SELECT COUNT(*)=1 FROM sample WHERE id=7\nUPDATE world.sample SET label='한글 ; ''문장'' 확인' WHERE id=7;");
   Test(fix.Tables.SequenceEqual(new[]{"sample"})&&fix.Verification.EndsWith("id=7"),"reads scalar verification and Korean text");
   Test(WorldDataFix.Parse("INSERT INTO sample (id) VALUES(1);\nUPDATE sample SET active=1 WHERE id=1;").Tables.Count==1,"one table across multiple corrections");
   string[] refused={"UPDATE sample SET active=1;", "DELETE FROM sample;", "TRUNCATE TABLE sample;", "UPDATE auth.account SET name='test' WHERE id=1;",
     "UPDATE sample SET label='WHERE id=2';", "UPDATE sample SET a=1 WHERE k=1;COMMIT;", "UPDATE sample SET a=1 WHERE k=1",
     "-- verify: DELETE FROM sample WHERE k=1\nUPDATE sample SET a=1 WHERE id=1;", "UPDATE pandaria_ko_updates SET sha256='x' WHERE id=1;",
     "UPDATE sample SET a=1 WHERE k=1;\n-- verify: SELECT 1; SELECT 2"};
   foreach(string sql in refused)Test(Reject(()=>WorldDataFix.Parse(sql)),"invalid DB fix rejected");
   Console.WriteLine("PASS  "+passed+" launch, map, monitoring and release tests");return 0;
  }catch(Exception e){Console.Error.WriteLine(e);return 1;}
 }
}
