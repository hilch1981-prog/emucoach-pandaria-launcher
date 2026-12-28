using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
class ReleaseTests {
 static int passed;
 static void Test(bool valid,string name){if(!valid)throw new Exception(name);Console.WriteLine("PASS   "+name);passed++;}
 static bool Reject(Action a) {try{a();return false;}catch(InvalidDataException){return true;}}
 static int Main(string[] args) {
  try {
   string path=Path.GetFullPath(args[0]);Directory.CreateDirectory(path);
   if(path.Contains(@"\Repack\")||Directory.Exists(Path.Combine(path,"Database")))throw new Exception("Use an empty test folder.");
   var w=new WorkReport();
   foreach(var c in E81Channel.All){
     E81Bundle b=E81Feed.Get(path,c,w);
     Test(b!=null&&b.Origin.StartsWith("GitHub"),c.Title+" release is online");
     var info=b.Info;
     Test(E81Feed.Known(path,c).Version==info.Version,c.Id+" signed manifest "+info.Version);
     Test(E81Feed.Get(path,c,w,true).Info.Hash==info.Hash,c.Id+" offline use");
     Test(E81Feed.Get(path,c,w).Origin.Contains("보관본"),c.Id+" verified reuse");
     Test(Reject(()=>E81Info.Parse(E81Channel.All.First(o=>o!=c),info.Signed)),c.Id+" rejects crossed channels");
     byte[] bad=info.Signed.ToArray();bad[bad.Length-18]=bad[bad.Length-18]==65?(byte)66:(byte)65;
     Test(Reject(()=>E81Info.Parse(c,bad)),c.Id+" bad signature");
     Test(Reject(()=>E81Info.Parse(c,Encoding.ASCII.GetBytes(Encoding.ASCII.GetString(info.Signed).Replace("18414\n","18415\n")))),c.Id+" rejects wrong build");
     byte[] zip=File.ReadAllBytes(E81Feed.Local(path,info.Name));
     zip[zip.Length/2]^=1;
     Test(Reject(()=>new E81Bundle(info,zip,w)),c.Id+" tampered zip");
     Test(Reject(()=>E81Feed.Compare(info,new E81Info{Channel=c,Version=new Version(0,1,0),Hash=info.Hash})),c.Id+" downgrade");
     Test(Reject(()=>E81Feed.Compare(info,new E81Info{Channel=c,Version=info.Version,Hash="X"})),c.Id+" prevents republishing under same number");
     foreach(string item in new[]{"../bad.lua","foo.exe","CON.lua","folder/../a.lua","x.lua:more","folder\\bad.lua","%2E/b.dll","./a.lua","A//b.lua"})
       Test(!E81Bundle.Allowed(c,c.Folder+"/"+item),c.Id+" invalid name refused "+item);
     Test(b.Files.Keys.All(k=>E81Bundle.Allowed(c,k)),c.Id+" validated "+b.Files.Count+" files");
     var newer=new E81Info{Channel=c,Version=new Version(info.Version.Major,info.Version.Minor,info.Version.Build+1),Hash="new"};
     E81Feed.Compare(info,newer);Test(true,c.Id+" accepts next version");
   }
   foreach(string uri in new[]{"http://github.com/a","https://localhost/a","https://github.com.bad.invalid","https://github.com@bad.invalid","https://github.com:8443/a","file:///C:/test"})
     Test(!E81Feed.Trusted(new Uri(uri)),"external redirect rejected "+uri);
   Test(E81Channel.ReadToc("## Version: 5.1\r\n")==new Version(5,1,0),"old bot version");
   Test(E81Channel.ReadToc("## Version: 1.10.0\n")>new Version(1,9,9),"numeric comparison");
   Test(E81Bundle.Allowed(E81Channel.For("ko"),"sql/updates/0012_text.sql"),"numbered migrations");
   Console.WriteLine("PASS  "+passed+" GitHub tests");return 0;
  }catch(Exception e){Console.Error.WriteLine(e);return 1;}
 }
}
