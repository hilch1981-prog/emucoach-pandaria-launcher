using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

// All packages remain the user's files. Only a content-checked 8.1 source is accepted.
sealed class Package {
  internal readonly string Name, Digest, Link;
  internal readonly long Bytes;
  internal Package(string name,long size,string hash,string link) { Name=name; Bytes=size; Digest=hash; Link=link; }
  internal const string ServerUrl = "https://drive.google.com/drive/folders/1tB1i6RfegViMB7uCdjl0HTMMmhH_War4";
  internal const string ClientUrl = "https://cdn.wowlibrary.com/clients/MOP-5.4.8.18414-enUS-Repack-v4.zip";
  internal const long ClientExpanded = 24927088212L; // Uncompressed total of the 214 entries in the pinned v4 ZIP.
  internal const string ClientDriveUrl = "https://drive.google.com/file/d/1lixmTtMqvmJQpQgtEjpXddrwBfx_oyAm/view";
  internal const string ModelUrl = "https://huggingface.co/DevQuasar/kakaocorp.kanana-1.5-2.1b-instruct-2505-GGUF/blob/main/kakaocorp.kanana-1.5-2.1b-instruct-2505.Q4_K_M.gguf";
  internal static readonly Package Server = new Package("MOPPREMIUM.7z",2856484491L,"705D801ED1BF4A7E301EE25B3A0B2A66360552ED043DC6C98C124E8255FA308E",ServerUrl);
  internal static readonly Package World = new Package("worldserver_patched.7z",7678586,"5A209DA16598CD14C2D434E018424FFAB8AC62B3B0C50C5C1F96578E3EE024AD",ServerUrl);
  internal static readonly Package Client = new Package("MOP-5.4.8.18414-enUS-Repack-v4.zip",24123147237L,"BA05C9991A4DFC896383DADD44A0E8E44F6C3F95E87D10410265F9A5206F799A",ClientUrl);
  internal static readonly Package Model = new Package(Core.Model,1522796768L,Core.KananaDigest.ToUpperInvariant(),ModelUrl);
  internal bool Size(string path) {
    try { return !string.IsNullOrEmpty(path) && File.Exists(path) && new FileInfo(path).Length==Bytes; } catch { return false; }
  }
  internal FileStream Open(string path, WorkReport w) {
    if (!Size(path)) throw new InvalidDataException(Name+" 파일 크기가 다릅니다. 다운로드가 완료됐는지 확인하세요.");
    var stream = new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,1<<20,FileOptions.SequentialScan);
    try {
      if(stream.Length != Bytes || w.Hash(stream,Name+"  ·  무결성 확인")!=Digest)
        throw new InvalidDataException(Name+" 확인값이 다릅니다. 지정된 버전의 원본 파일을 다시 선택하세요.");
      stream.Position=0;
      return stream;
    } catch {stream.Dispose();throw;}
  }
}
sealed class WorkReport {
  internal Action<string,int> Progress = delegate {};
  internal volatile bool Cancel;
  readonly Stopwatch timer=Stopwatch.StartNew();
  internal void Check() { if(Cancel) throw new OperationCanceledException("작업을 취소했습니다."); }
  internal void Send(string text,int percent) { lock(timer){Progress(text,percent); timer.Restart();} }
  internal void Send(string text,long current,long total) {
    Check();
    lock(timer)if(total>0 && (timer.ElapsedMilliseconds>150 || current==total || current==0)) {
      double unit=total<1024?1d:total<1048576?1024d:1048576d;
      string suffix=unit==1?" B":unit==1024?" KB":" MB";
      Send(text+"    "+(current/unit).ToString("N0")+" / "+(total/unit).ToString("N0")+suffix,
        (int)Math.Min(100,100.0*current/total));
    }
  }
  internal string Hash(Stream input,string text) {
    long done=0,total=input.Length;
    byte[] b=new byte[1<<20];
    using(var hash=new System.Security.Cryptography.SHA256Cng()) {
      Send(text,0); int n;
      while((n=input.Read(b,0,b.Length))!=0) {
        hash.TransformBlock(b,0,n,null,0); done+=n; Send(text,done,total);
      }
      hash.TransformFinalBlock(b,0,0);
      return BitConverter.ToString(hash.Hash).Replace("-","");
    }
  }
  internal void Pump(Stream input,Stream output,string title,long offset,long total,long permitted,bool network=false) {
    int n; long count=0;
    var b=new byte[1<<19];
    while(true) {
      Check();
      try { n=input.Read(b,0,b.Length); }
      catch(IOException ex){
        if(!network)throw;
        throw new EndOfStreamException("전송 중 연결이 끊겼습니다.",ex);
      }
      if(n==0)break;
      Check();
      if(count+n>permitted) throw new InvalidDataException("파일 크기가 예상 범위를 벗어났습니다.");
      output.Write(b,0,n); count+=n; Send(title,offset+count,total);
    }
    if(count!=permitted) throw new EndOfStreamException("파일이 끝까지 전송되지 않았습니다. 다시 실행하면 이어서 진행합니다.");
  }
}
static class SafeFiles {
  internal static readonly StringComparison Ci=StringComparison.OrdinalIgnoreCase;
  internal static string Full(string p) {
    string s=Path.GetFullPath(p);
    return s.Length==Path.GetPathRoot(s).Length ? s:s.TrimEnd('\\','/');
  }
  internal static string Under(string root,string part) {
    string dir=Full(root).TrimEnd('\\')+"\\";
    if(string.IsNullOrWhiteSpace(part) || part.IndexOf(':')>=0 || part.IndexOfAny(Path.GetInvalidPathChars())>=0 || Path.IsPathRooted(part))
      throw new InvalidDataException("상대 파일 경로를 확인하세요.");
    var full=Path.GetFullPath(Path.Combine(dir,part));
    if(!full.StartsWith(dir,Ci) || full.Length<=dir.Length || Path.IsPathRooted(part) || part.IndexOf(':')>=0)
      throw new InvalidDataException("대상 폴더 밖에 파일을 쓸 수 없습니다.");
    return full;
  }
  internal static void NoLinks(string baseDir,string destination) {
    var p=Full(destination);
    string root=Full(baseDir);
    if(!p.StartsWith(root.TrimEnd('\\')+"\\",Ci) && !p.Equals(root,Ci)) throw new InvalidDataException("저장 위치를 확인하세요.");
    while(!p.Equals(root,Ci)) {
      if((File.Exists(p)||Directory.Exists(p)) && (File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)
        throw new InvalidDataException("연결 폴더 또는 링크를 자동 변경하지 않습니다. 실제 폴더를 선택하세요.\n"+p);
      p=Path.GetDirectoryName(p);
      if(p==null) throw new IOException("폴더 경로를 확인하세요.");
    }
  }
  internal static void Space(string path,long bytes) {
    string name=Path.GetPathRoot(Full(path));
    if(name.Length!=3) throw new IOException("로컬 드라이브를 선택하세요.");
    long free=new DriveInfo(name).AvailableFreeSpace;
    if(free<bytes+268435456L) throw new IOException(name+" 드라이브에 여유 공간 "+((bytes+268435456L)/1073741824.0).ToString("N1")+" GB 이상이 필요합니다.");
  }
  internal static void Atomic(string target,byte[] b) {
    Directory.CreateDirectory(Path.GetDirectoryName(target));
    string temp=target+"."+Guid.NewGuid().ToString("N").Substring(0,10)+".tmp";
    try {
      using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {stream.Write(b,0,b.Length);stream.Flush(true);}
      if(File.Exists(target)) File.Replace(temp,target,null); else File.Move(temp,target);
    } finally {if(File.Exists(temp))File.Delete(temp);}
  }
  internal static string StageName(string parent) {
    return Under(parent,".pandaria-"+Guid.NewGuid().ToString("N").Substring(0,12));
  }
  internal static string Stage(string parent) {
    Directory.CreateDirectory(parent);
    string path=StageName(parent);
    if(Directory.Exists(path)) throw new IOException("임시 폴더가 사용 중입니다.");
    Directory.CreateDirectory(path);
    return path;
  }
  // Only a newly created installation scratch directory may be removed by the extractor.
  internal static void ClearStage(string parent,string stage) {
    try {
      if(!ServerFiles.SamePath(Path.GetDirectoryName(Full(stage)),Full(parent)) ||
           !Regex.IsMatch(Path.GetFileName(stage),@"^\.pandaria-[a-f0-9]{12}$") || !Directory.Exists(stage)) return;
      NoLinks(parent,stage);
      foreach(var path in Walk(stage)) if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0) return;
      Directory.Delete(stage,true);
    } catch(IOException) {} catch(UnauthorizedAccessException) {}
  }
  internal static IEnumerable<string> Walk(string root) {
    var stack=new Stack<string>(); stack.Push(root);
    while(stack.Count>0) {
      foreach(string f in Directory.EnumerateFileSystemEntries(stack.Pop())) {
        var a=File.GetAttributes(f);
        if((a&FileAttributes.ReparsePoint)!=0) throw new IOException("링크 파일은 자동 처리하지 않습니다.\n"+f);
        if((a&FileAttributes.Directory)!=0)stack.Push(f);else yield return f;
      }
    }
  }
}
static class Install {
  internal static string Engine() {
    foreach(var d in new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)})
      if(!string.IsNullOrWhiteSpace(d) && File.Exists(Path.Combine(d,"7-Zip","7z.exe"))) return Path.Combine(d,"7-Zip","7z.exe");
    var t=Path.Combine(Environment.SystemDirectory,"tar.exe");
    if(File.Exists(t))return t;
    throw new FileNotFoundException("7z 압축을 풀려면 7-Zip을 설치하거나 직접 압축을 푼 뒤 서버 폴더를 선택하세요.");
  }
  internal static void Seven(Package pkg,string archive,string stage,WorkReport w) {
    if(pkg!=Package.World && pkg!=Package.Server)throw new ArgumentException("지원하지 않는 압축 형식입니다.");
    using(pkg.Open(archive,w)) {
      string exe=Engine(), src=Path.GetFullPath(archive);
      bool tar=exe.EndsWith(@"\tar.exe",SafeFiles.Ci);
      string args=tar ? "-xf \""+src+"\" -C \""+stage+"\"" : "x -y -bso0 -bsp0 -bse0 -o\""+stage+"\" \""+src+"\"";
      var info=new ProcessStartInfo(exe,args){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=stage};
      w.Check();
      w.Send(pkg.Name+"  ·  압축을 풀고 있습니다.",-1);
      using(var p=Process.Start(info)) {
        var sw=Stopwatch.StartNew();
        while(!p.WaitForExit(450)) {
          if(w.Cancel) {
            // The child has access only to our verified archive and new staging directory.
            if(!p.HasExited){try{p.Kill();}catch(InvalidOperationException){}p.WaitForExit();}
            w.Check();
          }
          w.Send(pkg.Name+"  ·  압축 푸는 중    "+(int)sw.Elapsed.TotalSeconds+"초",-1);
        }
        if(p.ExitCode!=0)throw new IOException("압축 해제에 실패했습니다. 경로를 짧게 선택하고 7-Zip과 남은 공간을 확인하세요. ("+p.ExitCode+")");
      }
    }
  }
  internal static string Server(string archive,string parent,WorkReport w,Action<string,string> prepare) {
    string dest=SafeFiles.Under(parent,"MOPPREMIUM");
    if(Directory.Exists(dest)||File.Exists(dest))throw new IOException("이곳에 이미 MOPPREMIUM이 있습니다. 기존 서버를 연결하거나 다른 상위 폴더를 선택하세요.");
    if(dest.Length>DirectInstall.MaxServerPath)throw new IOException("서버 폴더 이름이 깁니다. 예를 들어 D:\\Pandaria를 선택하세요.");
    SafeFiles.Space(parent,13301673072L);
    var s=SafeFiles.Stage(parent);
    try {
      Seven(Package.Server,archive,s,w);
      var root=Path.Combine(s,"MOPPREMIUM");
      var stock=Path.Combine(root,"Repack","worldserver.exe");
      if(!Discovery.IsServer(root)|| !File.Exists(stock) || !ServerFiles.KnownMapBuild(stock,ServerFiles.Hash(stock)))throw new InvalidDataException("8.1 원본 서버 설치 구성을 확인할 수 없습니다.");
      w.Check();
      // The cold backup contains deep MySQL paths. Remove one directory level
      // before patching to keep long Korean paths within the Framework limit.
      string scratch=SafeFiles.StageName(parent);
      Directory.Move(root,scratch);
      try{
        prepare(scratch,dest);
        w.Check();
        Directory.Move(scratch,dest);
        w.Send("서버 설치 및 한글 패치 완료",100);
        return dest;
      }finally{
        // Never remove a staged DB while a service may still be using it.
        if(Directory.Exists(scratch)&&Idle(scratch))SafeFiles.ClearStage(parent,scratch);
      }
    }finally{SafeFiles.ClearStage(parent,s);}
  }
  static bool Idle(string root){
    try{
      var rt=new ServerRuntime(root);rt.Poll();
      return rt.ScanProblem==null&&!rt.Busy;
    }catch{return false;}
  }
  internal static string ExtractGame(Stream verified,string parent,WorkReport w,Action<string,string> prepare) {
    string dest=SafeFiles.Under(parent,"Pandaria-18414");
    if(Directory.Exists(dest)||File.Exists(dest))throw new IOException("Pandaria-18414가 이미 있습니다. 기존 파일을 선택하거나 다른 상위 폴더를 선택하세요.");
    var s=SafeFiles.Stage(parent);
    try {
      ExtractZip(verified,s,w);
      string c=Discovery.FindIn(s,5);
      if(c==null)throw new InvalidDataException("게임 ZIP에서 빌드 18414 실행 파일과 Data 폴더를 찾지 못했습니다. 이미 압축을 풀었다면 ‘폴더 선택’으로 연결하세요.");
      w.Check();
      string published=SafeFiles.Under(dest,c.Substring(s.Length+1));
      prepare(c,published);
      w.Check();
      Directory.Move(s,dest);
      w.Send("클라이언트와 애드온 설치 완료",100);
      return published;
    } finally {SafeFiles.ClearStage(parent,s);}
  }
  internal static void ExtractZip(Stream stream,string stage,WorkReport w) {
    using(var z=new ZipArchive(stream,ZipArchiveMode.Read,true)) {
      long size=0,done=0;
      if(z.Entries.Count>300000)throw new InvalidDataException("압축 안에 파일이 너무 많습니다.");
      foreach(var e in z.Entries) {
        if(e.Length<0 || e.Length>80L*1073741824-size) throw new InvalidDataException("게임 압축 파일의 용량을 확인하세요.");
        size+=e.Length;
      }
      SafeFiles.Space(stage,size);
      foreach(var e in z.Entries) {
        w.Check();
        string rel=e.FullName.Replace('/','\\');
        if(rel.StartsWith("\\") || rel.TrimEnd('\\').Split('\\').Any(x=>x==""||x=="."||x==".."||x.EndsWith(" ")||x.EndsWith(".")||
           Regex.IsMatch(x,@"^(con|prn|aux|nul|com[0-9]|lpt[0-9])(\.|$)",RegexOptions.IgnoreCase)))throw new InvalidDataException("압축 안에 허용되지 않는 이름이 있습니다.");
        string dest=SafeFiles.Under(stage,rel);
        if(dest.Length>248)throw new IOException("파일 경로가 깁니다. 설치 위치를 드라이브 바로 아래로 옮겨 주세요.");
        SafeFiles.NoLinks(stage,dest);
        if(rel.EndsWith("\\")){Directory.CreateDirectory(dest);continue;}
        Directory.CreateDirectory(Path.GetDirectoryName(dest));
        using(var input=e.Open())using(var output=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None))
          w.Pump(input,output,"게임 파일 압축 푸는 중",done,size,e.Length);
        done+=e.Length;
      }
    }
  }
  internal static byte[] World(string path,string root,WorkReport w) {
    if(string.IsNullOrEmpty(path))throw new FileNotFoundException("서버 다운로드에서 worldserver_patched.7z도 받아 선택하세요.");
    if(path.EndsWith(".7z",SafeFiles.Ci)) {
      string temp=SafeFiles.Stage(root);
      try {
        Seven(Package.World,path,temp,w);
        return World(Path.Combine(temp,ServerFiles.World),root,w);
      } finally {SafeFiles.ClearStage(root,temp);}
    }
    if(!Path.GetFileName(path).Equals(ServerFiles.World,SafeFiles.Ci) || !File.Exists(path) ||
       (new FileInfo(path).Length!=38254080 && new FileInfo(path).Length!=38255104))throw new InvalidDataException("8.1용 worldserver_patched.exe 파일을 다시 확인하세요.");
    byte[] b=File.ReadAllBytes(path);
    string digest=ServerFiles.Hash(new MemoryStream(b));
    if(digest==ServerFiles.PatchedHash)return b;
    if(digest!=ServerFiles.BeforeShutdownFix)throw new InvalidDataException("지정된 8.1 월드 파일과 확인값이 다릅니다. 기존 파일을 유지했습니다.");
    // Apply only the shutdown fix r1 used in the existing installation. Neither input nor result is run here.
    int[,] ranges={{0x12e,2},{0x144,4},{0x178,4},{0x1cc,4},{0x2b0,4},{0x320,40},{0x23563bc,36},{0xb0a11,4},{0x1066b63,4},{0x106c565,4},{38254080,1024}};
    Array.Resize(ref b,38255104);
    using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream("Shutdown81.r1"))
      using(var reader=new BinaryReader(input)){
        for(int i=0;i<ranges.GetLength(0);i++){
          int len=ranges[i,1];
          Buffer.BlockCopy(reader.ReadBytes(len),0,b,ranges[i,0],len);
        }
        if(input.Position!=input.Length) throw new InvalidDataException("종료 수정 파일 오류");
      }
    if(ServerFiles.Hash(new MemoryStream(b))!=ServerFiles.PatchedHash) throw new InvalidDataException("종료 수정본 검증 실패. 서버의 월드 파일을 유지했습니다.");
    return b;
  }
}
