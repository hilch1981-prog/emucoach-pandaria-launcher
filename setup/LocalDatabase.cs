using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

// A single, non-reconnecting mysql session. Keep credentials and SQL out of the command line and launcher logs.
// Only numeric results, server paths in hex and completion markers are returned by our queries.
sealed class LocalDatabase : IDisposable {
  readonly ServerRuntime rt;
  readonly Process client;
  readonly int pid;
  readonly DateTime since;
  readonly string end="done_"+Guid.NewGuid().ToString("N");
  readonly bool offline;
  bool disposed;
  internal LocalDatabase(ServerRuntime server,bool beforeWorld) {
    rt=server;offline=beforeWorld;
    ServerFiles.RequireBase(rt.Root,false);
    var psi=rt.MySqlCommand(false);
    pid=rt.Sql.Pid;since=rt.Sql.Since;
    Check();
    if(!string.Equals(rt.DbInfo[4],"auth",StringComparison.OrdinalIgnoreCase))
      throw new IOException("EmuCoach 8.1의 로그인 DB 설정을 확인하세요.");
    psi.Arguments="--no-defaults --batch --raw --unbuffered --skip-reconnect --binary-mode --local-infile=0 "+
      psi.Arguments.Substring("--no-defaults ".Length);
    client=Process.Start(psi);
    if(client==null)throw new IOException("로컬 DB 도구를 시작할 수 없습니다.");
    try{
      // Drain the diagnostic pipe. SQL errors may contain private fields and must never be shown or logged verbatim.
      client.ErrorDataReceived+=delegate{};
      client.BeginErrorReadLine();
      if(!Core.MatchesData(One("SELECT HEX(@@datadir)"),Path.Combine(rt.Db,@"mysql\data")))
        throw new IOException("연결된 DB가 이 서버의 DB 폴더와 다릅니다.");
      Exec("SET SESSION innodb_lock_wait_timeout=4; SET SESSION lock_wait_timeout=4");
    }catch {Dispose();throw;}
  }
  internal void Check(){
    rt.Poll();
    if(!rt.Sql.Ready||rt.Sql.Pid!=pid||rt.Sql.Since!=since||rt.Conflict||rt.Problem!=null)
      throw new IOException("서버의 DB 연결이 바뀌었습니다. 다시 시도하세요.");
    if(offline&&!rt.World.Off)throw new IOException("월드가 켜져 있어 임시 파티 기록을 변경할 수 없습니다.");
  }
  internal List<string> Query(string sql,int max) {
    try {
      if(disposed||client.HasExited)throw new IOException();
      var result=new List<string>();
      client.StandardInput.WriteLine(sql+";");
      client.StandardInput.WriteLine("SELECT '"+end+"';");
      client.StandardInput.Flush();
      var elapsed=Stopwatch.StartNew();
      while(elapsed.ElapsedMilliseconds<12000) {
        Task<string> line=client.StandardOutput.ReadLineAsync();
        if(!line.Wait(12000)||line.Result==null)break;
        if(line.Result==end)return result;
        if(result.Count>=max)break;
        result.Add(line.Result);
      }
    }catch(Exception ex){
      if(!(ex is IOException||ex is InvalidOperationException||ex is AggregateException))throw;
    }
    throw new IOException("로컬 DB에서 요청을 확인하지 못했습니다. DB 상태와 권한을 확인하고 다시 시도하세요.");
  }
  internal void Exec(string sql){Query(sql,0);}
  internal string One(string sql){
    var result=Query(sql,1);
    if(result.Count!=1)throw new IOException("DB 결과를 확인할 수 없습니다. 다시 점검하세요.");
    return result[0];
  }
  internal void RequireTables(string schema,params string[] tables){
    // Only fixed internal schema and table names are used.
    string list="('"+string.Join("','",tables)+"')";
    string condition="TABLE_SCHEMA='"+schema+"' AND TABLE_NAME IN "+list;
    if(One("SELECT COUNT(*) FROM information_schema.tables WHERE "+condition+" AND ENGINE='InnoDB'")!=tables.Length.ToString() ||
       One("SELECT COUNT(*) FROM information_schema.triggers WHERE EVENT_OBJECT_SCHEMA='"+schema+"' AND EVENT_OBJECT_TABLE IN "+list)!="0")
      throw new IOException("서버 DB의 구조가 기본 8.1과 다릅니다. 변경할 테이블과 트리거를 확인하세요.");
  }
  internal void Commit(){
    Check();Exec("COMMIT");
  }
  public void Dispose(){
    if(disposed)return;
    disposed=true;
    // An unfinished transaction is rolled back by MySQL when this session disconnects.
    try {client.StandardInput.Close();}catch{}
    try {if(!client.WaitForExit(1500)&&!client.HasExited)client.Kill();}catch{}
    client.Dispose();
  }
}
