using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Globalization;
using System.Collections.Generic;

// 8.1 uses one security value for BOTH .gm on and .gm off. Clear saved GM
// state while the world is down before enforcing the command threshold.
// world.command is MyISAM here. Never assume that a SQL rollback covers it.
static class MiniBarView {
  internal const int Staff=8;
  static string Archive(string root,string kind,string body){
    var path=SafeFiles.Under(root,@"KO_Patch\backup\GMView\"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+kind+"-"+Guid.NewGuid().ToString("N").Substring(0,10)+".sql");
    SafeFiles.NoLinks(root,path);
    var bytes=Encoding.ASCII.GetBytes("-- Review before running. Keep login and world offline.\r\n"+body);
    SafeFiles.Atomic(path,bytes);
    if(!File.ReadAllBytes(path).SequenceEqual(bytes))throw new IOException("GM 설정 백업을 확인할 수 없습니다.");
    return path;
  }
  internal static void ArchiveRole(string root,AccountInfo a){
    if(a.Id==0||a.Realm<=0||a.Worlds!=1||a.Level<=AccountStore.MiniBar||!AccountStore.Valid(a.Name))
      throw new IOException("이 계정의 원래 GM 범위를 확인해 주세요.");
    string key="id="+a.Id+" AND RealmID="+a.Realm+" AND gmlevel=7";
    string guard=" AND EXISTS (SELECT 1 FROM auth.account WHERE id="+a.Id+" AND HEX(UPPER(username))='"+BitConverter.ToString(Encoding.ASCII.GetBytes(a.Name)).Replace("-","")+"' AND online=0)";
    string values=a.Scope<0?"RealmID=-1,gmlevel="+a.Global:"gmlevel="+a.Scope;
    Archive(root,"role","UPDATE auth.account_access SET "+values+" WHERE "+key+guard+";\r\n");
  }
  static string[] Commands(LocalDatabase db){
    return db.Query("SELECT name,security FROM world.command WHERE name IN ('gm','gm visible','wp show') ORDER BY name",3).ToArray();
  }
  static bool Restricted(string[] rows){return rows.SequenceEqual(new[]{"gm\t8","gm visible\t8","wp show\t8"});}
  internal static bool Stock(string[] rows){return rows.SequenceEqual(new[]{"gm\t4","gm visible\t4","wp show\t6"});}
  internal static string SchemaProblem(ServerRuntime rt,LocalDatabase db,int realm,uint changing=0){
    if(realm<1||rt.DbInfo[4]!="auth"||rt.Get("CharacterDatabaseInfo").Split(';').Last()!="characters"||
       rt.Get("WorldDatabaseInfo").Split(';').Last()!="world"||
       db.One("SELECT COUNT(*) FROM auth.realmlist")!="1"||
       db.One("SELECT COUNT(*) FROM auth.realmlist WHERE id="+realm+" AND gamebuild=18414")!="1")
      return "단일 18414 기본 DB에서만 GM 시야를 제한할 수 있습니다.";
    if(rt.Get("GM.LoginState")!="2"&&rt.Get("GM.LoginState")!="0")return "월드 설정에서 GM.LoginState를 0 또는 2로 설정하세요.";
    if(rt.Get("GM.Visible")!="2"&&rt.Get("GM.Visible")!="1")return "월드 설정에서 GM.Visible을 1 또는 2로 설정하세요.";
    var rows=Commands(db);
    if(!Stock(rows)&&!Restricted(rows))return "사용자 지정 gm, gm visible 또는 wp show 권한을 유지했습니다.";
    if(Stock(rows)&&db.One("SELECT COUNT(*) FROM auth.account_access WHERE RealmID IN (-1,"+realm+") AND gmlevel BETWEEN 4 AND 6 AND id<>"+changing)!="0")
      return "별도 4~6등급 계정이 있어 공통 GM 명령 변경을 보류했습니다.";
    if(db.One("SELECT COUNT(*) FROM information_schema.tables WHERE TABLE_SCHEMA='world' AND TABLE_NAME='command' AND ENGINE IN ('MyISAM','InnoDB')")!="1"||
       db.One("SELECT COUNT(*) FROM information_schema.triggers WHERE EVENT_OBJECT_SCHEMA='world' AND EVENT_OBJECT_TABLE='command'")!="0")
      return "world.command의 사용자 지정 구조를 유지했습니다.";
    return null;
  }
  const string RestoreCommands="UPDATE world.command SET security=CASE name WHEN 'wp show' THEN 6 ELSE 4 END WHERE name IN ('gm','gm visible','wp show') AND security=8;\r\n";
  internal static void BeforeWorld(ServerRuntime rt){
    int realm;
    if(!int.TryParse(rt.Get("RealmID"),NumberStyles.None,CultureInfo.InvariantCulture,out realm)||realm<=0)return;
    using(var db=new LocalDatabase(rt,true)){
      string access="SELECT a.id FROM auth.account_access a WHERE a.gmlevel=7 AND (a.RealmID="+realm+
        " OR (a.RealmID=-1 AND NOT EXISTS(SELECT 1 FROM auth.account_access s WHERE s.id=a.id AND s.RealmID="+realm+")))";
      if(db.One("SELECT EXISTS("+access+")")=="0")return;
      string problem=SchemaProblem(rt,db,realm);
      if(problem!=null){rt.Log("GM 시야 제한 보류 · "+problem);return;}
      db.RequireTables("characters","characters");
      db.RequireTables("auth","account_access","realmlist");
      bool stock=Stock(Commands(db));
      if(stock)Archive(rt.Root,"commands",RestoreCommands);
      db.Exec("SET TRANSACTION ISOLATION LEVEL SERIALIZABLE; START TRANSACTION");
      // Effective account security uses the realm row first. Do not alter
      // administrators, ordinary players, other flags, positions or saves.
      // extra_flags 0x01 = GM, 0x10 = invisible. playerFlags 0x08 = GM.
      string from=" FROM characters.characters c LEFT JOIN auth.account_access r ON r.id=c.account AND r.RealmID="+realm+
        " LEFT JOIN auth.account_access g ON g.id=c.account AND g.RealmID=-1 WHERE COALESCE(r.gmlevel,g.gmlevel)=7 AND ((c.extra_flags & 17)<>0 OR (c.playerFlags & 8)<>0)";
      var pending=db.Query("SELECT c.guid,c.account,c.extra_flags,c.playerFlags,c.online"+from+" FOR UPDATE",5000);
      if(pending.Count>0){
        var undo=new StringBuilder();
        var changes=new List<string>();
        foreach(string row in pending){
          var fields=row.Split('\t');
          uint id,account,extra,flags;
          if(fields.Length!=5||!uint.TryParse(fields[0],out id)||!uint.TryParse(fields[1],out account)||
            !uint.TryParse(fields[2],out extra)||!uint.TryParse(fields[3],out flags)||fields[4]!="0"||id==0||account==0)
            throw new IOException("GM 캐릭터의 로그아웃과 저장 상태를 확인하세요.");
          string where=" WHERE guid="+id+" AND account="+account+" AND online=0 AND ";
          string initial="extra_flags="+extra+",playerFlags="+flags;
          string normal="extra_flags="+(extra&~17u)+",playerFlags="+(flags&~8u);
          string update="UPDATE characters.characters SET ";
          undo.AppendLine(update+initial+where+normal.Replace(","," AND ")+";");
          changes.Add(update+normal+where+initial.Replace(","," AND "));
        }
        Archive(rt.Root,"flags",undo.ToString());
        foreach(var sql in changes)if(db.One(sql+"; SELECT ROW_COUNT()")!="1")throw new IOException("GM 시야 상태가 바뀌어 적용을 중지했습니다.");
        if(db.One("SELECT COUNT(*)"+from)!="0")throw new IOException("일반 시야 저장을 확인하지 못했습니다.");
      }
      db.Commit();
      if(stock){
        db.Check();
        if(!Stock(Commands(db)))throw new IOException("GM 명령 설정이 바뀌었습니다. 다시 확인하세요.");
        db.Exec("UPDATE world.command SET security=8 WHERE (name IN ('gm','gm visible') AND security=4) OR (name='wp show' AND security=6)");
      }
      if(!Restricted(Commands(db)))throw new IOException("GM 시야 권한을 확인할 수 없습니다. KO_Patch\\backup\\GMView 백업을 확인하세요.");
      if(stock||pending.Count>0)rt.Log("미니바 GM 일반 시야 적용 · 캐릭터 "+pending.Count+"개 · gm / gm visible / wp show 8등급 · 백업 KO_Patch\\backup\\GMView");
    }
  }
}
