using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Runtime.InteropServices;

static partial class Discovery {
  internal static string Root;
  internal static string AppBase {get{return SafeFiles.Full(AppDomain.CurrentDomain.BaseDirectory);}}
  internal static bool IsServer(string p) {
    if(string.IsNullOrWhiteSpace(p))return false;
    return File.Exists(Path.Combine(p,"Repack","worldserver.conf")) && File.Exists(Path.Combine(p,"Repack","authserver.exe")) &&
      File.Exists(Path.Combine(p,"Repack","authserver.conf")) && File.Exists(Path.Combine(p,@"Database\_Server\mysql\bin\mysqld.exe")) &&
      Directory.Exists(Path.Combine(p,@"Database\_Server\mysql\data\mysql"));
  }
  internal static string Normalize(string p) {
    if(string.IsNullOrWhiteSpace(p))return null;
    p=SafeFiles.Full(File.Exists(p)?Path.GetDirectoryName(p):p);
    foreach(var x in new[]{p,Path.Combine(p,"MOPPREMIUM"),Path.GetDirectoryName(p)})
      if(IsServer(x))return x;
    return null;
  }
  internal const string GameExe="Wow.exe";
  internal const string MissingGameExe="빌드 18414의 32비트 Wow.exe와 Data 폴더가 필요합니다. 간편 설치에서 게임 폴더를 선택하거나 클라이언트를 설치하세요.";
  // Recognize older names for saved links, running-game locks and media reuse only.
  internal static readonly string[] GameFiles = {
    GameExe,"Wow-64.exe","Mists of Pandaria.exe",
    "Wow-SF-64.exe","Wow-SF.exe","Wow-SF_wod-64.exe","Wow-SF_wod.exe"
  };
  internal static bool KnownClient(string path) {
    try {
      if(!File.Exists(path)||!GameFiles.Contains(Path.GetFileName(path),StringComparer.OrdinalIgnoreCase))return false;
      var f=FileVersionInfo.GetVersionInfo(path);
      return f.FileMajorPart==5 && f.FileMinorPart==4 && f.FileBuildPart==8 && f.FilePrivatePart==18414 &&
             Directory.Exists(Path.Combine(Path.GetDirectoryName(path),"Data"));
    }catch{return false;}
  }
  // Do not accept a renamed 64-bit image as Wow.exe. A version resource is
  // shared by both builds. Locally customized x86 clients need no pinned hash.
  internal static bool ValidExe(string path) {
    if(!KnownClient(path)||!String.Equals(Path.GetFileName(path),GameExe,SafeFiles.Ci))return false;
    try {
      if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return false;
      using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
      using(var reader=new BinaryReader(file)){
        if(file.Length<64||reader.ReadUInt16()!=0x5a4d)return false;
        file.Position=60;
        int header=reader.ReadInt32();
        if(header<64||header>file.Length-26)return false;
        file.Position=header;
        if(reader.ReadUInt32()!=0x4550||reader.ReadUInt16()!=0x14c)return false;
        file.Position=header+20;
        int size=reader.ReadUInt16(),flags=reader.ReadUInt16();
        return size>=2 && file.Length-file.Position>=size && (flags&0x2002)==2 && reader.ReadUInt16()==0x10b;
      }
    }catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
  }
  internal static bool GameFolder(string dir) {
    return !String.IsNullOrWhiteSpace(dir)&&Directory.Exists(Path.Combine(dir,"Data"))&&
           GameFiles.Any(name=>File.Exists(Path.Combine(dir,name)));
  }
  internal static string ClientAt(string folder) {
    if(string.IsNullOrWhiteSpace(folder))return null;
    // Even a stale link to a removed Wow-64.exe must stay in the same folder.
    if(!Directory.Exists(folder)){
      if(!GameFiles.Contains(Path.GetFileName(folder),StringComparer.OrdinalIgnoreCase))return null;
      folder=Path.GetDirectoryName(Path.GetFullPath(folder));
    }
    string file=Path.Combine(folder,GameExe);
    return ValidExe(file)?file:null;
  }
  static readonly Regex skip=new Regex(@"^(?:backup.*|백업.*|.*백업|(?:KO_Patch|System Volume Information|Windows|Program Files.*|AppData|Users|ProgramData|PerfLogs|\.git|node_modules|\.pandaria-.*|\.p[a-f0-9]{12}|work|test|old|__MACOSX|data|database|repack|interface|cache|maps|mmaps|vmaps|dbc|addons|logs|bin|boot|crashes))$",RegexOptions.IgnoreCase);
  static readonly Regex relevant=new Regex(@"(wow|판다리아|팬더리아|pandaria|emucoach|mop|18414|5[._]4[._]8|클라이언트|서버|client|server|game|게임|블리자드|warcraft|^다운로드|downloads)",RegexOptions.IgnoreCase);
  internal static IEnumerable<string> Children(string dir,bool focused) {
    try {
      return new DirectoryInfo(dir).EnumerateDirectories()
        .Where(x=>(x.Attributes&(FileAttributes.ReparsePoint|FileAttributes.Hidden|FileAttributes.System))==0 && !skip.IsMatch(x.Name) &&
              (!focused || relevant.IsMatch(x.Name))).OrderByDescending(x=>relevant.IsMatch(x.Name))
        .ThenBy(x=>x.Name).Take(focused?100:250).Select(x=>x.FullName).ToArray();
    }catch{return new string[0];}
  }
  internal static IEnumerable<string> Folders(string dir,int depth,int max,bool focused) {
    if(!Directory.Exists(dir))yield break;
    var q=new Queue<KeyValuePair<string,int>>();
    q.Enqueue(new KeyValuePair<string,int>(dir,0));
    while(q.Count>0 && max-->0) {
      var a=q.Dequeue();
      yield return a.Key;
      if(a.Value>=depth)continue;
      foreach(var d in Children(a.Key,focused))q.Enqueue(new KeyValuePair<string,int>(d,a.Value+1));
    }
  }
  static int Score(string c) {
    int value=c.IndexOf("EmuCoach",StringComparison.OrdinalIgnoreCase)>=0?50:0;
    if(Language.Installed(Path.GetDirectoryName(c)))value+=100;
    return value;
  }
  internal static string FindIn(string dir,int depth) {
    return Folders(dir,depth,480,false).Select(ClientAt).Where(x=>x!=null).OrderByDescending(Score).FirstOrDefault();
  }
  internal static string Game(string root) {
    try {
      var bases=new List<string>();
      var d=new DirectoryInfo(root);
      for(int i=0;i<5 && d!=null;i++,d=d.Parent){
        if(i<2) {
          if(ClientAt(d.FullName)!=null)bases.Add(d.FullName);
          bases.AddRange(Children(d.FullName,true).Where(x=>!IsServer(x)));
        }
        foreach(var n in new[]{"02_클라이언트","클라이언트","Client","Pandaria-18414","MOP-5.4.8.18414-enUS-Repack-v4"})
          bases.Add(Path.Combine(d.FullName,n));
      }
      var games=bases.Distinct(StringComparer.OrdinalIgnoreCase).Where(Directory.Exists)
        .SelectMany(p=>Folders(p,2,45,false)).Distinct(StringComparer.OrdinalIgnoreCase)
        .Select(ClientAt).Where(x=>x!=null);
      return games.OrderByDescending(Score).FirstOrDefault();
    } catch{return null;}
  }
  [DllImport("shell32.dll")] static extern int SHGetKnownFolderPath(ref Guid id,uint flags,IntPtr token,out IntPtr path);
  internal static string Downloads {
    get{
      IntPtr p=IntPtr.Zero;
      try {
        var id=new Guid("374DE290-123F-4565-9164-39C4925E467B");
        if(SHGetKnownFolderPath(ref id,0,IntPtr.Zero,out p)==0)return Marshal.PtrToStringUni(p);
      }catch{}finally{if(p!=IntPtr.Zero)Marshal.FreeCoTaskMem(p);}
      return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads");
    }
  }
  internal static IEnumerable<string> MainDirs(string root) {
    var dirs=new List<string>();
    if(!string.IsNullOrEmpty(root)) {
      dirs.Add(root);
      var up=Path.GetDirectoryName(root);
      if(!string.IsNullOrEmpty(up))dirs.Add(up);
      dirs.Add(Path.Combine(root,@"Repack\ai_models"));
    }
    dirs.Add(AppBase);dirs.Add(Path.GetDirectoryName(AppBase));dirs.Add(Downloads);
    foreach(var d in dirs.Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase)){
      if(!Directory.Exists(d))continue;
      yield return d;
      foreach(var c in Children(d,true).Take(18))yield return c;
    }
  }
  // Offer a single playable x86 image per folder. Do not fingerprint local games.
  internal static string[] Alternatives(string game,IEnumerable<string> discovered,WorkReport work,Dictionary<string,string> labels=null,int authPort=0){
    return Candidates(game,discovered,work,labels,authPort,null);
  }
  // Invoked only when the user asks for another game. The process snapshot
  // catches installations in arbitrary folders without a full drive scan.
  internal static string[] RunningAlternatives(string game,WorkReport work,Dictionary<string,string> labels,int authPort){
    return OpenCandidates(game,Language.OpenClients(),work,labels,authPort);
  }
  internal static string[] OpenCandidates(string game,IEnumerable<string> files,WorkReport work,Dictionary<string,string> labels,int authPort){
    var live=new HashSet<string>(files.Where(f=>KnownClient(f)&&!ServerFiles.SamePath(game,f)),StringComparer.OrdinalIgnoreCase);
    if(live.Count==0)return new string[0];
    return Candidates(game,live,work,labels,authPort,live);
  }
  static string[] Candidates(string game,IEnumerable<string> discovered,WorkReport work,Dictionary<string,string> labels,int authPort,HashSet<string> live){
    var options=new List<string>();
    var proven=new List<string>();
    var listed=new List<string>();
    // A running legacy client identifies its folder, not the process we will launch.
    string current=string.IsNullOrWhiteSpace(game)?null:Path.GetDirectoryName(game);
    var dirs=discovered.Where(c=>!String.IsNullOrWhiteSpace(c)).Select(Path.GetDirectoryName);
    foreach(var folder in dirs.Distinct(StringComparer.OrdinalIgnoreCase)){
      LoginTrace.Record? record=null;
      work.Check();
      string candidate=Path.Combine(folder,GameExe);
      if(ServerFiles.SamePath(folder,current)||!ValidExe(candidate))continue;
      if(InstallState.CheckGameFiles(candidate,false)!=Present.Yes)continue;
      if(labels!=null){
        if(!record.HasValue)record=LoginTrace.FolderRecord(candidate,DateTime.Now,authPort);
        string history=record==LoginTrace.Record.Entered?"폴더에 로컬 입장 기록 · ":
          record==LoginTrace.Record.Characters?"폴더에 로컬 캐릭터 목록 기록 · ":"";
        string activity=live==null?"":live.Contains(candidate)?"실행 중 · ":"같은 폴더의 다른 파일 실행 중 · ";
        labels[candidate]=activity+history+"Wow.exe · 32비트";
      }
      if(record==LoginTrace.Record.Entered)proven.Add(candidate);
      else if(record==LoginTrace.Record.Characters)listed.Add(candidate);
      else options.Add(candidate);
    }
    return proven.Concat(listed).Concat(options).ToArray();
  }
  // Length is only a candidate filter. The installer validates the pinned digest
  // before an archive can be extracted, including browser duplicate filenames.
  internal static string ArchiveIn(Package pkg,string folder) {
    if(string.IsNullOrEmpty(folder)||!Directory.Exists(folder))return null;
    string f=Path.Combine(folder,pkg.Name);
    if(pkg.Size(f))return f;
    if(pkg==Package.Model) {
      f=Path.Combine(folder,"kakaocorp.kanana-1.5-2.1b-instruct-2505.Q4_K_M.gguf");
      if(pkg.Size(f))return f;
    }
    try{
      string pattern=Path.GetFileNameWithoutExtension(pkg.Name)+" (*)"+Path.GetExtension(pkg.Name);
      return Directory.EnumerateFiles(folder,pattern).Where(x=>x.EndsWith(Path.GetExtension(pkg.Name),SafeFiles.Ci)).FirstOrDefault(pkg.Size);
    }catch(IOException){return null;}catch(UnauthorizedAccessException){return null;}
  }
  internal static string Archive(Package pkg,string root) {
    foreach(var d in MainDirs(root)) {
      string f=ArchiveIn(pkg,d);
      if(f!=null)return f;
    }
    return null;
  }
  internal static string WorldSource(string root) {
    string current=Path.Combine(root,"Repack",ServerFiles.World);
    if(File.Exists(current))return current;
    var z=Archive(Package.World,root);
    if(z!=null)return z;
    return MainDirs(root).Select(d=>Path.Combine(d,ServerFiles.World)).FirstOrDefault(File.Exists);
  }
  internal static IEnumerable<string> InUse() {
    var r=new List<string>();
    foreach(var p in Process.GetProcessesByName("worldserver_patched"))using(p){
      try {string path=Normalize(Path.GetDirectoryName(p.MainModule.FileName));if(path!=null)r.Add(path);}catch{}
    }
    return r;
  }
  internal static string[] Scan(bool games,string selected,WorkReport w) {
    var list=new List<string>();
    var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    if(!games&&string.IsNullOrEmpty(selected))list.AddRange(InUse());
    var dirs=new List<string>();
    if(!string.IsNullOrEmpty(selected))dirs.Add(selected);
    else{
      dirs.AddRange(MainDirs(null));
      foreach(var drive in DriveInfo.GetDrives().Where(d=>d.DriveType==DriveType.Fixed && d.IsReady))
        dirs.Add(drive.RootDirectory.FullName);
    }
    foreach(var dir in dirs.Distinct(StringComparer.OrdinalIgnoreCase)) {
      foreach(var d in Folders(dir,selected!=null?8:7,selected!=null?6000:1500,selected==null)) {
        w.Check();
        if(!seen.Add(d))continue;
        if(games) {var c=ClientAt(d);if(c!=null)list.Add(c);}
        else if(IsServer(d)){
          try {ServerFiles.RequireBase(d,false);list.Add(d);}catch(IOException){}catch(InvalidDataException){}catch(UnauthorizedAccessException){}
        }
      }
    }
    list=list.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    return games?list.OrderByDescending(Score).ToArray():list.ToArray();
  }
}
static class Language {
  // 18414 client archives. Size and Hash always describe the complete MPQ
  // without the optional ptv3 map. The old digest identifies a known local
  // cache for backup and upgrade, never proof of completeness.
  internal class Item {
    internal string Name,Hash,OldCache;
    internal long Size;
    internal int Build;
    internal int Blocks { get{return (int)((Size+16383)/16384);} }
    internal int Bitmap { get{return (Blocks+7)/8;} }
    internal long WithMap { get{return Size+Bitmap+24;} }
  }
  internal static readonly Item[] Items=ReadList();
  internal static readonly long Bytes=Items.Sum(x=>x.Size);
  static Item[] ReadList() {
    var items=new List<Item>();
    using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("koKR.list"))using(var r=new StreamReader(s,Encoding.UTF8)) {
      while(!r.EndOfStream){var line=r.ReadLine();if(string.IsNullOrWhiteSpace(line))continue;
        string[] v=line.Trim().Split('|');
        if(v.Length!=5||!ValidName(v[0])||!Regex.IsMatch(v[2],@"\A[0-9A-F]{64}\z")||!Regex.IsMatch(v[4],@"\A[0-9A-F]{64}\z"))
          throw new InvalidDataException("한글 자료 목록을 확인하세요.");
        var item=new Item{Name=v[0],Size=long.Parse(v[1]),Hash=v[2],Build=int.Parse(v[3]),OldCache=v[4]};
        if(item.Size<=0||item.Size>450000000||item.Build<15890||item.Build>18414)
          throw new InvalidDataException("한글 자료의 크기와 빌드를 확인하세요.");
        items.Add(item);
      }
    }
    if(items.Count!=24||items.Select(x=>x.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=24||items.Sum(x=>x.Size)!=1252053846L)
      throw new InvalidDataException("한글 자료 목록이 손상되었습니다.");
    return items.ToArray();
  }
  internal static bool ValidName(string name){
    return name!=null&&Regex.IsMatch(name,@"\A(?:(?:expansion[1-4]-)?speech-koKR|locale-koKR|wow-update-koKR-[0-9]{5})\.MPQ\z");
  }
  internal static string Folder(string client){return Path.Combine(client,"Data","koKR");}
  // Files in streaming clients may be preallocated to their final length.
  // Check only actual blocks. Unused high bits can be either zero or set.
  internal static bool FullMap(Stream stream,Item item) {
    if(stream.Length!=item.WithMap)return false;
    stream.Position=item.Size;
    var tail=new byte[item.Bitmap+24];
    for(int pos=0;pos<tail.Length;){
      int n=stream.Read(tail,pos,tail.Length-pos);if(n==0)return false;pos+=n;
    }
    int at=item.Bitmap;
    if(BitConverter.ToUInt32(tail,at)!=0x33767470||BitConverter.ToInt32(tail,at+4)!=3||
       BitConverter.ToInt32(tail,at+8)!=item.Build||BitConverter.ToInt64(tail,at+12)!=item.Size||
       BitConverter.ToInt32(tail,at+20)!=16384)return false;
    for(int i=0;i<at-1;i++)if(tail[i]!=255)return false;
    int last=(1<<((item.Blocks-1)%8+1))-1;
    return (tail[at-1]&last)==last;
  }
  internal static bool CorrectSize(string folder,Item item) {
    try{
      var f=new FileInfo(Path.Combine(folder,item.Name));
      if(!f.Exists||(f.Attributes&FileAttributes.ReparsePoint)!=0)return false;
      if(f.Length==item.Size)return true;
      if(f.Length!=item.WithMap)return false;
      using(var s=new FileStream(f.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
        return FullMap(s,item);
    }catch{return false;}
  }
  internal static bool Complete(string folder) {return Directory.Exists(folder)&&Items.All(i=>CorrectSize(folder,i));}
  internal static bool Verify(string file,Item item,bool audit) {
    return Verify(file,item,audit,null);
  }
  // Check the exact bytes being copied, including when a source changes
  // between preview and save. Verify the final game file independently.
  internal static bool Verify(string file,Item item,bool audit,Stream copy) {
    if(!File.Exists(file)||(File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)return false;
    DateTime stamp=File.GetLastWriteTimeUtc(file);
    using(var s=new FileStream(file,FileMode.Open,FileAccess.Read,audit?FileShare.ReadWrite|FileShare.Delete:FileShare.Read,1<<20,FileOptions.SequentialScan)){
      long length=s.Length;
      if(length!=item.Size&&!FullMap(s,item))return false;
      s.Position=0;
      using(var sha=new System.Security.Cryptography.SHA256Cng()){
        long left=item.Size;
        byte[] block=new byte[(int)Math.Min(left,1<<20)];
        while(left>0){
          int n=s.Read(block,0,(int)Math.Min(left,block.Length));
          if(n==0)return false;
          sha.TransformBlock(block,0,n,null,0);
          if(copy!=null)copy.Write(block,0,n);
          left-=n;
        }
        sha.TransformFinalBlock(block,0,0);
        if(copy!=null&&length>item.Size)s.CopyTo(copy);
        if(File.GetLastWriteTimeUtc(file)!=stamp||s.Length!=length)
          throw new IOException("점검 중 게임 자료가 바뀌었습니다. 게임을 종료한 뒤 다시 확인하세요.");
        return BitConverter.ToString(sha.Hash).Replace("-","")==item.Hash;
      }
    }
  }
  internal static bool Matches(string folder,Item item,bool audit){
    return Verify(Path.Combine(folder,item.Name),item,audit);
  }
  // The on-disk client can include user MPQ patches. An existing file does
  // not need to match the stock archive's length or digest. A known streaming
  // bitmap with missing blocks is incomplete even when the file is preallocated.
  internal static bool LocalArchive(string dir,Item item){
    var f=new FileInfo(Path.Combine(dir,item.Name));
    if(!f.Exists||f.Length==0||(f.Attributes&FileAttributes.ReparsePoint)!=0)return false;
    if(f.Length!=item.WithMap)return true;
    using(var stream=f.Open(FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
    using(var reader=new BinaryReader(stream)){
      stream.Position=stream.Length-24;
      return reader.ReadUInt32()!=0x33767470||FullMap(stream,item);
    }
  }
  internal static string Stamp(string file){
    var f=new FileInfo(file);
    if(!f.Exists||(f.Attributes&FileAttributes.ReparsePoint)!=0)return null;
    return f.Length+"/"+f.LastWriteTimeUtc.Ticks+"/"+f.CreationTimeUtc.Ticks;
  }
  internal static bool Installed(string dir){
    if(string.IsNullOrEmpty(dir))return false;
    string target=Folder(dir);
    try{return Directory.Exists(target)&&Items.All(i=>LocalArchive(target,i));}
    catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
  }
  static IEnumerable<string> Locations(string dir) {
    if(string.IsNullOrWhiteSpace(dir))yield break;
    foreach(string p in new[]{Folder(dir),Path.Combine(dir,"koKR"),dir})
      if(Directory.Exists(p))yield return p;
  }
  internal static string Source(string dir) {
    return Locations(dir).FirstOrDefault(Complete);
  }
  // A partial source can repair an existing installation. The actual missing
  // set is recalculated in Core. Verify the source of every new copy.
  internal static string Supplement(string dir,string target){
    return Locations(dir).FirstOrDefault(p=>Items.Any(i=>CorrectSize(p,i))&&
      Items.All(i=>CorrectSize(p,i)||target!=null&&LocalArchive(target,i)));
  }
  internal static string Missing(string dir,string target){
    var source=Locations(dir).OrderByDescending(p=>Items.Count(i=>File.Exists(Path.Combine(p,i.Name)))).FirstOrDefault();
    var needed=Items.Where(i=>target==null||!LocalArchive(target,i)).ToArray();
    var absent=needed.Where(i=>source==null||!File.Exists(Path.Combine(source,i.Name))).ToArray();
    var wrong=needed.Where(i=>source!=null&&File.Exists(Path.Combine(source,i.Name))&&!CorrectSize(source,i)).ToArray();
    if(absent.Length==Items.Length)
      return "여기에서 호환되는 한글 자료를 찾지 못했습니다.\n선택을 취소하고 ‘연결 저장’을 누르면 필요한 파일을 자동으로 받습니다.";
    if(absent.Length+wrong.Length==0)return "한글 자료를 확인하지 못했습니다. ‘재점검’을 누르거나 다른 한글판 게임 폴더를 선택하세요.";
    return "한국어 파일 누락 "+absent.Length+"개, 크기 불일치 "+wrong.Length+"개입니다.\n"+
      "선택을 취소한 뒤 ‘연결 저장’을 눌러 필요한 파일을 받으세요.";
  }
  internal static string[] FindSources(string root,string file,WorkReport w){
    string target=Discovery.ValidExe(file)?Folder(Path.GetDirectoryName(file)):null;
    var candidates=new List<string>();
    if(target!=null){
      var parent=Directory.GetParent(Path.GetDirectoryName(file));
      if(parent!=null)candidates.AddRange(Discovery.Folders(parent.FullName,2,120,false));
    }
    string near=Discovery.Game(root);
    if(near!=null)candidates.Add(Path.GetDirectoryName(near));
    candidates.AddRange(Discovery.MainDirs(root));
    candidates.AddRange(Discovery.Scan(true,null,w).Select(Path.GetDirectoryName));
    var found=new List<string>();
    foreach(var folder in candidates.Distinct(StringComparer.OrdinalIgnoreCase)){
      w.Check();
      var src=Source(folder);
      if(src!=null&&(target==null||!ServerFiles.SamePath(target,src)))found.Add(src);
    }
    return found.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
  }
  // Match one setting at a time. Never consume the next line or change comments,
  // graphics, account names, or the spelling/spacing of other settings.
  static Regex Assignment(string name,bool values){
    string pattern=@"^(?<key>[ \t]*SET[ \t]+"+Regex.Escape(name)+@")(?=[ \t""\r\n]|$)";
    if(values)pattern+=@"(?<gap>[ \t]+|(?=""))(?:""(?<value>[^""\r\n]*)""|(?<value>[^""\s#;]+))(?<tail>[ \t]*(?:(?:#|;|//)[^\r\n]*)?)(?=\r?$)";
    return new Regex(pattern,RegexOptions.IgnoreCase|RegexOptions.Multiline|RegexOptions.CultureInvariant);
  }
  internal static string Setting(string text,string name) {
    var matches=Assignment(name,true).Matches(text);
    return matches.Count==0?"":matches[matches.Count-1].Groups["value"].Value;
  }
  internal static string Set(string text,string name,string value) {
    var re=Assignment(name,true);
    int count=Assignment(name,false).Matches(text).Count;
    if(text.IndexOf('\0')>=0||re.Matches(text).Count!=count)
      throw new InvalidDataException("Config.wtf의 "+name+" 설정을 읽지 못했습니다. 원본을 보존했습니다.");
    if(count==0){
      string nl=text.Contains("\r\n") || !text.Contains("\n")?"\r\n":"\n";
      return text+(text.Length==0 || text.EndsWith("\n")?"":nl)+"SET "+name+" \""+value+"\""+nl;
    }
    return re.Replace(text,m=>{
      string gap=m.Groups["gap"].Value;
      if(gap.Length>0&&m.Groups["value"].Value==value)return m.Value;
      return m.Groups["key"].Value+(gap.Length==0?" ":gap)+"\""+value+"\""+m.Groups["tail"].Value;
    });
  }
  internal static string Config(string current,bool ko,bool local,int auth) {
    if(ko){
      current=Set(current,"locale","koKR");
      current=Set(current,"installLocale","koKR");
    }
    if(local){
      if(auth<1||auth>65535)throw new InvalidDataException("서버 로그인 포트를 확인하세요.");
      current=GameConnection.CleanLocalPortal(current);
      current=Set(current,"realmlist",auth==3724?"127.0.0.1":"127.0.0.1:"+auth);
    }
    return current;
  }
  static readonly HashSet<string> Executables=new HashSet<string>(
    Discovery.GameFiles.Select(Path.GetFileNameWithoutExtension),StringComparer.OrdinalIgnoreCase);
  internal static string[] OpenClients(){
    var known=new List<string>();
    Process[] processes;
    try{processes=Process.GetProcesses();}catch{return known.ToArray();}
    try{
      foreach(var p in processes){
        try{
          if(!Executables.Contains(p.ProcessName))continue;
          string file=p.MainModule.FileName;
          if(!p.HasExited&&new DriveInfo(Path.GetPathRoot(file)).DriveType==DriveType.Fixed&&Discovery.KnownClient(file))
            known.Add(file);
        }catch(Exception){ /* An inaccessible or exited process is not a candidate. */ }
      }
    }finally{foreach(var p in processes)p.Dispose();}
    return known.ToArray();
  }
  // On-demand only. Respect the existing fail-closed installer lock below.
  // Do not include a process ID, filename or the other location in the text.
  internal static string RunningSummary(string selected) {
    int ignored;return RunningSummary(selected,out ignored);
  }
  internal static string RunningSummary(string selected,out int current) {
    current=0;
    bool same=false,folder=false,other=false,unknown=false;
    try{
      var processes=Process.GetProcesses();
      try{
        foreach(var p in processes){
          try{
            if(!Executables.Contains(p.ProcessName))continue;
            string file=p.MainModule.FileName;
            if(ServerFiles.SamePath(file,selected)){current=same?0:p.Id;same=true;}
            else if(Discovery.KnownClient(file)){
              if(ServerFiles.SamePath(Path.GetDirectoryName(file),Path.GetDirectoryName(selected)))folder=true;
              else other=true;
            }
          }catch(InvalidOperationException){}catch{unknown=true;}
        }
      }finally{foreach(var p in processes)p.Dispose();}
    }catch{return "확인 불가";}
    return RunningLabel(same,folder,other,unknown);
  }
  internal static string RunningLabel(bool same,bool folder,bool other,bool unknown){
    if(same&&folder)return "선택한 파일과 같은 폴더의 다른 파일이 모두 실행 중 · 기록 공유";
    if(same&&other)return "선택한 파일 실행 중 · 다른 폴더의 게임도 실행 중";
    if(same)return "선택한 실행 파일 사용 중";
    if(folder&&other)return "같은 폴더와 다른 폴더에서 각각 다른 18414 파일 실행 중";
    if(other)return "다른 폴더의 18414 게임 실행 중";
    if(folder)return "같은 폴더의 다른 18414 파일 실행 중";
    return unknown?"확인 불가":"실행 중인 18414 게임 미확인";
  }
  internal static bool Running(string folder) {
    if(string.IsNullOrWhiteSpace(folder))return false;
    // A single fresh process snapshot covers all seven compatible client names.
    // Release every handle, including unvisited processes when a match is found.
    var processes=Process.GetProcesses();
    try{
      foreach(var p in processes){
        try{
          if(!Executables.Contains(p.ProcessName))continue;
          if(ServerFiles.SamePath(Path.GetDirectoryName(p.MainModule.FileName),folder))return true;
        }catch(InvalidOperationException){}catch {return true;}
      }
      return false;
    }finally{foreach(var p in processes)p.Dispose();}
  }
}
