using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;

// On 8.1 temporary bots receive new runtime identifiers on boot. Their party members can
// remain after the core drops a party definition and reuses its number on the next boot.
static class TransientParties {
  const string Columns="guid,memberGuid,memberFlags,subgroup,roles";
  // Restrict the cleanup to the first 1,000 temporary slots used by this launcher.
  const string Candidates=@"SELECT m.guid,m.memberGuid,m.memberFlags,m.subgroup,m.roles
    FROM characters.group_member m
    LEFT JOIN characters.groups g ON g.guid=m.guid
    WHERE m.memberGuid BETWEEN 400000000 AND 400000999
    AND (g.guid IS NULL OR (g.groupType=0 AND g.leaderGuid BETWEEN 400000000 AND 400000999
      AND NOT EXISTS (SELECT 1 FROM characters.characters c WHERE c.guid=g.leaderGuid)
      AND NOT EXISTS (SELECT 1 FROM characters.playerbot_characters p WHERE p.guid=g.leaderGuid)))
    AND NOT EXISTS (SELECT 1 FROM characters.group_instance i WHERE i.guid=m.guid)
    AND NOT EXISTS (SELECT 1 FROM characters.lfg_data l WHERE l.guid=m.guid)
    AND NOT EXISTS (SELECT 1 FROM characters.group_member x
      LEFT JOIN characters.characters c ON c.guid=x.memberGuid
      LEFT JOIN characters.playerbot_characters p ON p.guid=x.memberGuid
      WHERE x.guid=m.guid AND (x.memberGuid NOT BETWEEN 400000000 AND 400000999 OR
        x.memberFlags<>0 OR x.subgroup<>0 OR x.roles<>0 OR c.guid IS NOT NULL OR p.guid IS NOT NULL))
    ORDER BY m.guid,m.memberGuid FOR UPDATE";
  static string Archive(string root,List<string> members) {
    var folder=SafeFiles.Under(root,@"KO_Patch\backup\BotParties");
    SafeFiles.NoLinks(root,folder);
    string path=Path.Combine(folder,DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N").Substring(0,8)+".sql");
    var data=new StringBuilder("-- EmuCoach 8.1 / transient bot party archive, UTC "+DateTime.UtcNow.ToString("s")+
      "\r\n-- Review offline only. Party IDs may already have been reused. Stop on the first error.\r\nSTART TRANSACTION;\r\n");
    foreach(var row in members) {
      if(!Regex.IsMatch(row,@"\A[0-9]{1,10}\t400000[0-9]{3}\t0\t0\t0\z"))
        throw new IOException("임시 봇 파티 기록을 확인하지 못해 변경을 멈췄습니다.");
      data.AppendLine("INSERT INTO characters.group_member ("+Columns+") VALUES ("+row.Replace('\t',',')+");");
    }
    data.AppendLine("COMMIT;");
    var bytes=Encoding.UTF8.GetBytes(data.ToString());
    SafeFiles.Atomic(path,bytes);
    if(!File.ReadAllBytes(path).SequenceEqual(bytes))throw new IOException("임시 봇 파티 백업을 확인할 수 없습니다.");
    return path;
  }
  internal static int Prepare(ServerRuntime server) {
    server.Poll();
    if(!server.World.Off||server.Issue!=null||!server.Sql.Ready)
      throw new IOException("월드 시작 전 DB와 월드 상태를 다시 확인하세요.");
    if(!string.Equals(server.Get("CharacterDatabaseInfo").Split(';').Last(),"characters",StringComparison.OrdinalIgnoreCase)){
      server.Log("사용자 지정 캐릭터 DB · 임시 봇 파티 자동 정리 생략");
      return 0;
    }
    using(var db=new LocalDatabase(server,true)){
      if(db.One("SELECT EXISTS(SELECT 1 FROM characters.group_member WHERE memberGuid BETWEEN 400000000 AND 400000999)")=="0")return 0;
      db.RequireTables("characters","group_member","groups","characters","playerbot_characters","group_instance","lfg_data");
      db.Exec("SET TRANSACTION ISOLATION LEVEL SERIALIZABLE; START TRANSACTION");
      var pending=db.Query(Candidates,50000);
      if(pending.Count==0){db.Exec("ROLLBACK");return 0;}
      string path=Archive(server.Root,pending);
      db.Check();
      // Only delete the exact locked rows present in the verified archive.
      for(int i=0;i<pending.Count;i+=200) {
        var rows=pending.Skip(i).Take(200).Select(row=>"("+row.Replace('\t',',')+")").ToArray();
        string count=db.One("DELETE FROM characters.group_member WHERE ("+Columns+") IN ("+
          string.Join(",",rows)+"); SELECT ROW_COUNT()");
        if(count!=rows.Length.ToString())throw new IOException("봇 파티 상태가 바뀌어 이번 정리를 취소했습니다.");
      }
      // Validate with the same ownership exclusions while the locks are held.
      if(db.Query(Candidates,50000).Count!=0)
        throw new IOException("임시 봇 파티원 기록이 남아 변경을 취소했습니다. 월드를 시작하지 않았습니다.");
      db.Check();
      db.Commit();
      server.Log("월드 시작 전 임시 봇 파티원 "+pending.Count+"건 정리  ·  백업 KO_Patch\\backup\\BotParties\\"+Path.GetFileName(path));
      return pending.Count;
    }
  }
}
