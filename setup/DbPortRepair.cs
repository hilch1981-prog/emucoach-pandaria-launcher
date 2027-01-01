using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

static class DbPortRepair {
  // Only active local connection strings may change. Preserve comments, BOM and line endings.
  internal static byte[] Change(byte[] original,bool world,int oldPort,int next){
    var utf=new UTF8Encoding(false,true);
    string text=utf.GetString(original);
    var keys=new HashSet<string>(StringComparer.OrdinalIgnoreCase){"LoginDatabaseInfo"};
    if(world)keys.UnionWith(new[]{"WorldDatabaseInfo","CharacterDatabaseInfo","ArchiveDatabaseInfo"});
    string result=Regex.Replace(text,@"(?im)^\uFEFF?[ \t]*(\w+DatabaseInfo)[ \t]*=[^\r\n]*",line=>{
      var m=Regex.Match(line.Value,@"^[^=]*=[ \t]*""(?:127\.0\.0\.1|localhost);([0-9]+);[^"";]+;[^"";]*;[^"";]+""[ \t]*(?:[#;].*)?$",RegexOptions.IgnoreCase);
      if(!keys.Remove(line.Groups[1].Value)||!m.Success||m.Groups[1].Value!=oldPort.ToString())
        throw new IOException("DB 연결 설정이 중복되거나 일치하지 않아 변경하지 않았습니다.");
      var port=m.Groups[1];
      return line.Value.Remove(port.Index,port.Length).Insert(port.Index,next.ToString());
    });
    keys.Remove("ArchiveDatabaseInfo");
    if(keys.Count!=0)throw new IOException("필수 DB 연결 설정이 없습니다.");
    return utf.GetBytes(result);
  }

  static bool Eligible(ServerRuntime rt){
    return rt.Sql.State==ServiceState.Conflict && rt.Sql.Other>0 && !rt.Sql.Duplicate &&
      !rt.Busy && rt.Auth.Off && rt.World.Off && rt.Problem==null && rt.WorldProblem==null && rt.ScanProblem==null;
  }
  static TcpListener Reserve(ServerRuntime rt,int oldPort,int owner,int requested){
    HashSet<int> owners;
    var ports=TcpOwners.Listeners();
    if(!Eligible(rt)||rt.Sql.Port!=oldPort||rt.Sql.Other!=owner||
       !ports.TryGetValue(oldPort,out owners)||owners.Count!=1||!owners.Contains(owner))
      throw new IOException("DB 포트 점유 상태가 변경됐습니다. 다시 확인하세요.");
    for(int i=13306;i<=13355;i++){
      if((requested!=0&&requested!=i)||i==rt.Auth.Port||i==rt.World.Port||ports.ContainsKey(i))continue;
      var l=new TcpListener(IPAddress.Loopback,i);
      try{l.ExclusiveAddressUse=true;l.Start();return l;}
      catch(SocketException){l.Stop();}
    }
    throw new IOException("사용 가능한 DB 포트를 확보하지 못했습니다. 다시 시도하세요.");
  }

  internal static bool Resolve(ServerRuntime rt,Func<string,bool> confirm){
    if(!Eligible(rt))return true; // Other problems stay subject to normal startup checks.
    Snapshot.CheckInterrupted(rt.Root);
    ServerFiles.RequireBase(rt.Root,false);
    int oldPort=rt.Sql.Port, owner=rt.Sql.Other;
    var files=new[]{rt.AuthConf,rt.WorldConf};
    string data=Path.Combine(rt.Db,@"mysql\data\ibdata1");
    foreach(string f in files.Concat(new[]{data}))SafeFiles.NoLinks(rt.Root,f);
    var before=files.Select(File.ReadAllBytes).ToArray();
    var probe=Reserve(rt,oldPort,owner,0);
    int next;
    try{next=((IPEndPoint)probe.LocalEndpoint).Port;}finally{probe.Stop();}
    var after=new[]{Change(before[0],false,oldPort,next),Change(before[1],true,oldPort,next)};
    if(!confirm("다른 프로그램(PID "+owner+")이 DB "+oldPort+"번 포트를 사용 중입니다.\r\n\r\n"+
       "이 설치의 서버 설정 두 개를 KO_Patch\\backup에 백업하고 DB 포트만 "+next+"번으로 바꿀까요?\r\n"+
       "다른 프로그램과 계정 데이터, 로그인·월드 포트는 그대로 둡니다.\r\n아니요를 선택하면 서버 시작을 취소합니다."))return false;

    var backup=new Snapshot(rt.Root,null);
    int written=0;
    try{
      rt.Reload(true);rt.Poll();
      Snapshot.CheckInterrupted(rt.Root);
      SafeFiles.NoLinks(rt.Root,data);
      using(File.Open(data,FileMode.Open,FileAccess.Read,FileShare.None)){
        var reserved=Reserve(rt,oldPort,owner,next);
        try{
          for(int i=0;i<files.Length;i++){
            SafeFiles.NoLinks(rt.Root,files[i]);
            if(!File.ReadAllBytes(files[i]).SequenceEqual(before[i]))throw new IOException("서버 설정이 변경됐습니다. 다시 확인하세요.");
            backup.Save(files[i]);
          }
          for(int i=0;i<files.Length;i++){
            if(!File.ReadAllBytes(files[i]).SequenceEqual(before[i]))throw new IOException("서버 설정이 변경됐습니다.");
            backup.Replace(files[i],after[i]);
            written++;
          }
        } finally {reserved.Stop();}
        rt.Reload(true);rt.Poll();
        if(rt.Issue!=null||rt.Sql.Port!=next||!rt.Sql.Off||rt.Busy)
          throw new IOException("변경한 DB 포트를 확인할 수 없습니다.");
        backup.Note("DB "+oldPort+" → "+next);
      }
    } catch(Exception e){
      bool restored=true;
      while(written>0){
        int i=--written;
        try{
          SafeFiles.NoLinks(rt.Root,files[i]);
          if(File.ReadAllBytes(files[i]).SequenceEqual(after[i]))SafeFiles.Atomic(files[i],before[i]);
          else restored=false;
        } catch {restored=false;}
      }
      rt.Reload(true);rt.Poll();
      if(!restored)throw new IOException("자동 복원 실패. 서버 시작 전 설정 백업을 확인하세요. "+backup.Where,e);
      throw;
    }
    rt.Log("DB 포트 변경 "+oldPort+" → "+next+"    백업 "+backup.Where);
    return true;
  }
}
