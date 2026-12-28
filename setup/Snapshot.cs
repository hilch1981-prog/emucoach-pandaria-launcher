using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

// A snapshot is written under the selected repack only. New and replaced files have separate entries.
sealed partial class Snapshot {
  internal readonly string Root,Client,Where;
  internal string PublishedRoot,PublishedClient;
  readonly HashSet<string> saved=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  internal bool Used {get{return Directory.Exists(Where);}}
  internal Snapshot(string root,string client){
    Root=SafeFiles.Full(root); Client=string.IsNullOrWhiteSpace(client)?null:SafeFiles.Full(client);
    Where=Path.Combine(Root,"KO_Patch","backup",DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,5));
  }
  internal void Note(string text) {
    SafeFiles.NoLinks(Root,Where);
    Directory.CreateDirectory(Where);
    File.AppendAllText(Path.Combine(Where,"복구 목록.txt"),text+Environment.NewLine,new UTF8Encoding(true));
  }
  string Relative(string file) {
    var f=SafeFiles.Full(file);
    if(Client!=null && f.StartsWith(Client+"\\",SafeFiles.Ci)) {
      SafeFiles.NoLinks(Client,f);return @"Client\"+f.Substring(Client.Length+1);
    }
    SafeFiles.NoLinks(Root,f);
    if(f.StartsWith(Where+"\\",SafeFiles.Ci))throw new IOException("백업 폴더를 변경 대상으로 선택할 수 없습니다.");
    return @"MOPPREMIUM\"+f.Substring(Root.Length+1);
  }
  internal void Save(string target) {
    string rel=Relative(target);
    if(saved.Contains(rel))return;
    if(!Used)Note("원본 파일 백업    "+DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"\r\n서버    "+(PublishedRoot??Root)+(Client==null?"":"\r\n게임    "+(PublishedClient??Client))+"\r\n");
    bool old=File.Exists(target);
    if(old) {
      string backup=SafeFiles.Under(Where,rel);
      SafeFiles.NoLinks(Root,backup);
      SafeFiles.Space(Where,new FileInfo(target).Length);
      Directory.CreateDirectory(Path.GetDirectoryName(backup));
      File.Copy(target,backup,false);
      if(new FileInfo(target).Length!=new FileInfo(backup).Length)throw new IOException("원본을 백업하지 못했습니다.");
    }
    Note((old?"교체    ":"신규    ")+rel);
    saved.Add(rel);
  }
  internal void Replace(string dest,byte[] value) {
    if(File.Exists(dest) && new FileInfo(dest).Length==value.Length && File.ReadAllBytes(dest).SequenceEqual(value))return;
    Save(dest);
    SafeFiles.Atomic(dest,value);
  }
  internal void Commit(string file,string target) {
    Save(target);
    Directory.CreateDirectory(Path.GetDirectoryName(target));
    if(File.Exists(target))File.Replace(file,target,null);else File.Move(file,target);
  }
  internal void Cold(ServerRuntime rt,WorkReport w,bool protectFixes) {
    Action check=()=>{
      rt.Poll();
      if(rt.Busy||rt.Conflict||rt.Issue!=null)throw new IOException("DB가 완전히 종료된 뒤 다시 시도하세요. "+rt.Issue);
    };
    check();
    string data=Path.Combine(rt.Db,@"mysql\data");
    SafeFiles.NoLinks(Root,data);
    w.Send("DB의 원본 파일을 확인하고 있습니다.",-1);
    var files=SafeFiles.Walk(data).Select(p=>new FileInfo(p)).ToArray();
    long size=files.Sum(x=>x.Length),copied=0;
    if(size<=0||files.Length<20)throw new InvalidDataException("백업할 서버 DB가 완전하지 않습니다.");
    SafeFiles.Space(Root,protectFixes?checked(size*2):size);
    string backup=Path.Combine(Where,@"MOPPREMIUM\Database\_Server\mysql\data");
    SafeFiles.NoLinks(Root,backup);
    if(!Used)Note("원본 파일 백업    "+DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"\r\n서버    "+(PublishedRoot??Root)+(Client==null?"":"\r\n게임    "+(PublishedClient??Client))+"\r\n");
    Note("DB 원본 백업 시작    "+files.Length+"개    "+size+" bytes");
    Directory.CreateDirectory(backup);
    foreach(string d in Directory.EnumerateDirectories(data,"*",SearchOption.AllDirectories)) {
      string part=d.Substring(data.Length+1);
      if(protectFixes)dbFolders.Add(part);
      Directory.CreateDirectory(SafeFiles.Under(backup,part));
    }
    var watch=Stopwatch.StartNew();
    foreach(var f in files) {
      w.Check();
      if(watch.ElapsedMilliseconds>1000){check();watch.Restart();}
      string dest=SafeFiles.Under(backup,f.FullName.Substring(data.Length+1));
      using(var input=new FileStream(f.FullName,FileMode.Open,FileAccess.Read,FileShare.Read,1<<17))
        using(var output=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None,1<<17)){
          input.CopyTo(output,1<<17);
          if(input.Length!=f.Length || output.Length!=f.Length)throw new IOException("DB 백업 파일 크기가 다릅니다.");
        }
      if(protectFixes){
        string hash=ServerFiles.Hash(f.FullName);
        if(ServerFiles.Hash(dest)!=hash)throw new IOException("DB 백업의 SHA-256이 원본과 다릅니다.");
        dbHashes.Add(f.FullName.Substring(data.Length+1),hash);
      }
      copied+=f.Length;
      w.Send("DB 원본 백업",copied,size);
    }
    check();
    if(files.Any(f=>File.GetLastWriteTimeUtc(f.FullName)!=f.LastWriteTimeUtc) || SafeFiles.Walk(data).Count()!=files.Length)
      throw new IOException("백업 중 DB 원본이 변경되었습니다. 서버 상태를 확인하세요.");
    if(protectFixes){
      dbSize=copied;
      File.WriteAllLines(Path.Combine(Where,"DB-sha256.txt"),dbHashes.Select(x=>x.Value+"  "+x.Key),new UTF8Encoding(true));
    }
    File.WriteAllText(Path.Combine(Where,"DB-backup.ok"),files.Length+" / "+copied);
    Note("DB 원본 백업 완료    MOPPREMIUM\\Database\\_Server\\mysql\\data");
  }
}
