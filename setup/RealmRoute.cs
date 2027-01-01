using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

// 8.1 sends realmlist.port to the game after login. It can differ from
// WorldServerPort even if all three listeners are up. Only propose a change
// for one local 18414 realm, before auth and world have started.
static partial class RealmRoute {
  const string Local = "gamebuild=18414 AND LOWER(address) IN ('127.0.0.1','localhost') "+
    "AND (server_remote_path IS NULL OR server_remote_path='')";
  static int Id(ServerRuntime rt) {
    int id;
    return rt.DbInfo!=null&&rt.DbInfo[4]=="auth"&&
      int.TryParse(rt.Get("RealmID"),NumberStyles.None,CultureInfo.InvariantCulture,out id)&&id>0?id:0;
  }
  internal static int Parse(string[] rows,int id) {
    if(rows.Length!=1||id<=0)return 0;
    int p;
    var fields=rows[0].Split('\t');
    return fields.Length==3&&fields[0]==id.ToString(CultureInfo.InvariantCulture)&&fields[2]=="1"&&
      int.TryParse(fields[1],NumberStyles.None,CultureInfo.InvariantCulture,out p)&&p>0&&p<=65535?p:0;
  }
  static int Read(LocalDatabase db,int id,bool locked){
    var rows=db.Query("SELECT id,port,IF("+Local+",1,0) FROM auth.realmlist ORDER BY id LIMIT 2"+
      (locked?" FOR UPDATE":""),2);
    return Parse(rows.ToArray(),id);
  }
  static string Change(int id,int from,int to){
    return "UPDATE auth.realmlist SET port="+to+" WHERE id="+id+" AND port="+from+" AND "+Local;
  }
  static string Backup(string root,int id,int before,int after){
    string path=SafeFiles.Under(root,@"KO_Patch\backup\RealmPort\"+
      DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N").Substring(0,8)+".sql");
    SafeFiles.NoLinks(root,path);
    byte[] bytes=Encoding.UTF8.GetBytes("-- EmuCoach 8.1 local realm. Review with auth and world offline.\r\n"+
      Change(id,after,before)+";\r\n");
    SafeFiles.Atomic(path,bytes);
    if(!File.ReadAllBytes(path).SequenceEqual(bytes))throw new IOException("기존 포트의 백업을 확인하지 못했습니다.");
    return path;
  }
  static void Verify(ServerRuntime rt,LocalDatabase db,int id,int port,int sqlPid,DateTime sqlStart){
    db.Check();
    var current=new ServerRuntime(rt.Root);
    current.Poll();
    if(current.Issue!=null||Id(current)!=id||current.World.Port!=port||current.Sql.Port!=rt.Sql.Port||
       !current.Auth.Off||!current.World.Off||!current.Sql.Ready||current.Sql.Pid!=sqlPid||current.Sql.Since!=sqlStart)
      throw new IOException("설정이나 서버 상태가 달라졌습니다. 접속 포트를 다시 확인하세요.");
  }
  internal static bool Prepare(ServerRuntime rt,Func<string,bool> allow){
    int id=Id(rt),port=rt.World.Port,sqlPid=rt.Sql.Pid;
    DateTime started=rt.Sql.Since;
    string requested=Requested(rt.Root);
    if(id<=0||!rt.Auth.Off||!rt.World.Off||!rt.Sql.Ready||rt.Issue!=null){
      if(requested!="")throw new IOException("초대 설정을 확인할 수 없습니다. 로그인과 월드를 끄고 DB와 RealmID를 확인하세요.");
      return true;
    }
    if(requested!="")return PrepareHost(rt,requested,allow);
    int original;
    try {
      using(var db=new LocalDatabase(rt,true))original=Read(db,id,false);
    } catch(IOException) {
      // Do not change custom schemas or block an otherwise working install.
      // PlayGate independently checks the running server's actual log.
      rt.Log("서버 목록 사전 조회 불가 · 설정을 유지하고 실행 후 접속 기록을 확인합니다.");
      return true;
    }
    if(original==0||original==port)return true;
    rt.Log("로컬 서버 목록 "+original+"번 · 월드 "+port+"번 · 변경 전 사용자 확인");
    if(!allow("로그인 후 연결이 끊길 수 있습니다.\n\n서버 목록은 "+original+"번을 안내하지만 월드 설정은 "+port+"번입니다.\n"+
       "기존 값을 백업하고 이 PC의 서버 목록을 "+port+"번으로 맞출까요?\n\n"+
       "아니요를 누르면 값을 유지하고 로그인과 월드 시작을 멈춥니다."))return false;
    using(var db=new LocalDatabase(rt,true)){
      Verify(rt,db,id,port,sqlPid,started);
      db.RequireTables("auth","realmlist");
      db.Exec("SET TRANSACTION ISOLATION LEVEL SERIALIZABLE; START TRANSACTION");
      if(Read(db,id,true)!=original)throw new IOException("서버 목록이 달라져 포트 수정을 중단했습니다.");
      string backup=Backup(rt.Root,id,original,port);
      if(db.One(Change(id,original,port)+"; SELECT ROW_COUNT()")!="1"||Read(db,id,true)!=port)
        throw new IOException("접속 포트 변경을 확인하지 못해 취소했습니다.");
      Verify(rt,db,id,port,sqlPid,started);
      db.Commit();
      if(Read(db,id,false)!=port)throw new IOException("저장한 포트를 다시 확인하지 못했습니다. 서버 목록을 확인하세요.");
      rt.Log("서버 목록 포트 "+original+" → "+port+" 확인 · 백업 KO_Patch\\backup\\RealmPort\\"+Path.GetFileName(backup));
    }
    return true;
  }
}
