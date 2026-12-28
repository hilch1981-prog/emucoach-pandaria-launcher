using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

// Only the live Snapshot that made this cold copy can restore it. The marker is a
// stop signal after interruptions, never an input path for an automatic restore.
sealed partial class Snapshot {
  const string DataPart=@"Database\_Server\mysql\data";
  readonly Dictionary<string,string> dbHashes=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  readonly List<string> dbFolders=new List<string>();
  long dbSize;
  string Marker {get{return E81Feed.Local(Root,"db-fix.pending");}}
  internal bool RolledBack {get;private set;}
  internal static void CheckInterrupted(string root) {
    if(File.Exists(E81Feed.Local(root,"db-fix.pending")))
      throw new IOException("이전 DB 수정이 완료되지 않았습니다. KO_Patch의 백업과 db-fix.pending 기록을 확인하세요.");
  }
  internal void BeginFix() {
    if(dbHashes.Count<20||!File.Exists(Path.Combine(Where,"DB-backup.ok")))throw new IOException("DB 전체 백업을 먼저 확인하세요.");
    CheckInterrupted(Root);
    Directory.CreateDirectory(Path.GetDirectoryName(Marker));
    using(var stream=new FileStream(Marker,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
      byte[] b=Encoding.UTF8.GetBytes(Path.GetFileName(Where));
      stream.Write(b,0,b.Length);stream.Flush(true);
    }
  }
  internal void FinishFix() {
    string marker=Marker;
    if(!File.Exists(marker)||File.ReadAllText(marker)!=Path.GetFileName(Where))
      throw new IOException("DB 작업 기록이 변경되었습니다. 백업을 확인하세요.");
    File.Delete(marker);
  }
  internal void RestoreBeforeFix(ServerRuntime rt,WorkReport w) {
    string data=SafeFiles.Under(Root,DataPart);
    string backup=SafeFiles.Under(Where,@"MOPPREMIUM\"+DataPart);
    string staged=SafeFiles.Under(Where,"restore-data");
    string failed=SafeFiles.Under(Where,"failed-data");
    Action check=()=>{
      rt.Poll();
      if(rt.Busy||rt.Conflict||rt.Issue!=null||!ServerFiles.SamePath(Root,rt.Root)||
         !ServerFiles.SamePath(data,Path.Combine(rt.Db,@"mysql\data"))||
         !ServerFiles.SamePath(Path.GetDirectoryName(Where),SafeFiles.Under(Root,@"KO_Patch\backup")))
        throw new IOException("복구할 서버와 DB의 종료 상태를 확인하세요.");
      foreach(string dir in new[]{data,backup,staged,failed})SafeFiles.NoLinks(Root,dir);
      if(File.ReadAllText(Marker)!=Path.GetFileName(Where))throw new IOException("DB 복구 기록이 다릅니다.");
    };
    check();
    if(dbHashes.Count<20||dbSize<=0||Directory.Exists(staged)||Directory.Exists(failed)||
       !Directory.Exists(data)||!Directory.Exists(Path.Combine(backup,"mysql"))||
       !File.Exists(Path.Combine(Where,"DB-backup.ok"))||SafeFiles.Walk(backup).Count()!=dbHashes.Count)
      throw new IOException("이번 작업의 전체 DB 백업을 확인할 수 없습니다.");
    SafeFiles.Space(Root,dbSize);
    Note("DB 수정 중단    백업 검증과 복구 시작");
    Directory.CreateDirectory(staged);
    foreach(string dir in dbFolders)Directory.CreateDirectory(SafeFiles.Under(staged,dir));
    long done=0;
    foreach(var pair in dbHashes) {
      string src=SafeFiles.Under(backup,pair.Key),dest=SafeFiles.Under(staged,pair.Key);
      SafeFiles.NoLinks(Root,src);SafeFiles.NoLinks(Root,dest);
      File.Copy(src,dest,false);
      if(ServerFiles.Hash(dest)!=pair.Value)throw new IOException("복구 사본의 SHA-256이 다릅니다. 원본을 유지합니다.");
      done+=new FileInfo(dest).Length;
      w.Send("DB 복구 사본 확인",done,dbSize);
    }
    if(done!=dbSize||SafeFiles.Walk(staged).Count()!=dbHashes.Count||SafeFiles.Walk(data).Count()<20)
      throw new IOException("DB 복구 사본을 확인하세요.");
    check();
    Directory.Move(data,failed);
    try{Directory.Move(staged,data);}
    catch{
      if(!Directory.Exists(data)&&Directory.Exists(failed)){
        SafeFiles.NoLinks(Root,failed);SafeFiles.NoLinks(Root,data);
        Directory.Move(failed,data);
      }
      throw;
    }
    RolledBack=true;
    Note("DB 전체 복구 완료    "+dbHashes.Count+"개 SHA-256 확인    오류 시점 자료는 failed-data에 보관");
    FinishFix();
  }
}
