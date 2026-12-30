using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

// Only the signed launcher's list is authoritative. The helper uses a legacy
// distribution service and checks many data files by length alone. Check the
// exact bytes of every output, including the auxiliary programs, before use.
static partial class Client18414 {
  internal const string ToolVersion="1.0.15";
  internal const string ToolUrl="https://github.com/mangostools/WoWClientRebuilder/releases/download/v"+ToolVersion+"/WoWClientRebuilder_x64_Release.zip";
  const int ArchiveBytes=1428716;
  const string ToolHash="26571CAA021B20796C2A7815D6AA330F56168777D67CFCF83AEAC1E7E3F065A5";
  internal const string Arguments="client 5.4.8 --locale koKR --region EU --realmlist 127.0.0.1 --yes payload";
  // Produced by v1.0.15 for the exact parameters above. Never use a journal
  // supplied with a previous game, an archive or a third-party download.
  internal const string Header="#wcr region=EU\n#wcr manifest=wow-18414-E68C6C849BBD16D2A8A153AFC865062F.mfil\n"+
    "#wcr recipe=6F39094A90283CBD966A2786A4F87B4A\n#wcr torrent=\n";
  internal sealed class Entry {
    internal readonly string Path,Hash;
    internal readonly long Length;
    internal Entry(string path,long length,string hash){
      if(string.IsNullOrWhiteSpace(path)||path.Contains("..")||path.StartsWith("/")||path.EndsWith("/")||
         !Regex.IsMatch(path,@"\A[A-Za-z0-9_. /-]+\z")||!Regex.IsMatch(hash,@"\A[0-9A-F]{64}\z")||length<=0)
        throw new InvalidDataException("게임 설치 목록 형식을 확인하세요.");
      Path=path;Length=length;Hash=hash;
    }
    internal string FileIn(string dir){return SafeFiles.Under(dir,Path);}
  }
  internal static readonly Entry[] Media,Binaries,Tools;
  static readonly Entry[] Prefs;
  internal static readonly long DataBytes;
  static Client18414(){
    var sets=new Dictionary<string,List<Entry>>();
    foreach(string key in new[]{"tool","bin","data","prefs"})sets.Add(key,new List<Entry>());
    using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Client18414.list"))
    using(var lines=new StreamReader(stream,Encoding.UTF8)){
      while(!lines.EndOfStream){
        string[] p=lines.ReadLine().Split('|');
        if(p.Length!=4||!sets.ContainsKey(p[0]))throw new InvalidDataException("18414 파일 목록을 확인하세요.");
        sets[p[0]].Add(new Entry(p[1],long.Parse(p[2],System.Globalization.CultureInfo.InvariantCulture),p[3]));
      }
    }
    Tools=sets["tool"].ToArray();Binaries=sets["bin"].ToArray();Prefs=sets["prefs"].ToArray();
    Media=sets["data"].Concat(Language.Items.Select(i=>new Entry("Data/koKR/"+i.Name,i.Size,i.Hash))).ToArray();
    DataBytes=Media.Sum(x=>x.Length);
    if(Tools.Length!=13||Binaries.Length!=23||Prefs.Length!=2||DataBytes!=23260311727L||Media.Length!=55||
       Binaries.Sum(x=>x.Length)!=105223788L||Tools.Sum(x=>x.Length)!=3468096L||
       Media.Concat(Binaries).Concat(Prefs).Select(x=>x.Path).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=80||
       Media.Any(x=>!x.Path.EndsWith(".MPQ")||(!x.Path.StartsWith("Data/")&&!x.Path.StartsWith("Updates/"))||x.Path.Contains("enUS")))
      throw new InvalidDataException("한국어 게임 설치 목록이 일치하지 않습니다.");
  }
  internal static bool AcceptManifest(string name){
    return Media.Any(x=>string.Equals(name,x.Path,StringComparison.OrdinalIgnoreCase));
  }
  internal static void VerifyTool(byte[] bytes){
    if(bytes==null||bytes.Length!=ArchiveBytes||ServerFiles.Hash(new MemoryStream(bytes,false))!=ToolHash)
      throw new InvalidDataException("설치 도구의 SHA-256이 다릅니다. 도구를 실행하지 않았습니다.");
  }
  internal static void UnpackTool(string dir,byte[] bytes,WorkReport work){
    VerifyTool(bytes);
    var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    using(var archive=new ZipArchive(new MemoryStream(bytes,false),ZipArchiveMode.Read)){
      if(archive.Entries.Count!=Tools.Length)throw new InvalidDataException("설치 도구 구성이 다릅니다.");
      foreach(var file in archive.Entries){
        work.Check();
        var pin=Tools.SingleOrDefault(x=>x.Path==file.FullName);
        if(pin==null||file.Length!=pin.Length||!names.Add(pin.Path))throw new InvalidDataException("등록되지 않은 설치 도구입니다.");
        string outFile=pin.FileIn(dir);
        SafeFiles.NoLinks(dir,outFile);
        using(var input=file.Open())using(var output=new FileStream(outFile,FileMode.CreateNew,FileAccess.Write,FileShare.None))
          work.Pump(input,output,"설치 도구 준비",0,pin.Length,pin.Length);
      }
    }
  }
  internal static bool CompatibleData(long expected,long length){
    return expected>0&&(length==expected||length==expected+24+((expected+16383)/16384+7)/8);
  }
  // Newly restored clients must have exactly the expected outputs, not
  // left-over files from a failed transfer or a second executable source.
  internal static void Validate(string dir,WorkReport work){
    work.Check();SafeFiles.NoLinks(Path.GetDirectoryName(dir),dir);
    var expected=Binaries.Concat(Prefs).Concat(Media).ToArray();
    var known=new HashSet<string>(expected.Select(x=>x.FileIn(dir)),StringComparer.OrdinalIgnoreCase);
    foreach(string file in SafeFiles.Walk(dir))
      if(!known.Remove(file))throw new InvalidDataException("새 게임에 예상하지 못한 파일이 있습니다. 설치를 중단했습니다.");
    foreach(var item in expected){
      work.Check();
      string file=item.FileIn(dir);
      if(known.Contains(file)||!File.Exists(file)||new FileInfo(file).Length!=item.Length)
        throw new InvalidDataException("게임 파일 누락 또는 크기 오류  ·  "+item.Path);
    }
    int index=0;
    foreach(var item in expected){
      work.Check();
      using(var stream=new FileStream(item.FileIn(dir),FileMode.Open,FileAccess.Read,FileShare.Read,1048576,FileOptions.SequentialScan)){
        string title="게임 원본 검사  "+(++index)+" / "+expected.Length+"  ·  "+Path.GetFileName(item.Path);
        if(work.Hash(stream,title)!=item.Hash)
          throw new InvalidDataException("게임 원본 확인값이 달라 설치하지 않았습니다.  "+item.Path);
      }
    }
    string exe=Path.Combine(dir,"Wow-64.exe");
    if(!Discovery.ValidExe(exe)||!Discovery.ValidExe(Path.Combine(dir,"Wow.exe"))||
       GameBinary.Inspect(exe)!=GameBinary.Kind.Original64||InstallState.CheckGame(exe)!=Present.Yes)
      throw new InvalidDataException("한국어판 5.4.8 빌드 18414를 확인하지 못했습니다.");
  }
}
