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

  // Exact stock names and levels from 8.1 world.command. Only these literals
  // may be inserted in SQL. Never copy a name from an untrusted DB row.
  static readonly Dictionary<string,int> Risk=LoadRisk();
  static Dictionary<string,int> LoadRisk(){
    var rules=new Dictionary<string,int>(StringComparer.Ordinal);
    foreach(string key in "ban|ban account|ban playeraccount|freeze|guard global".Split('|'))rules.Add(key,4);
    foreach(string key in "guard player|kick|lookup player account|lookup player email|lookup player ip".Split('|'))rules.Add(key,4);
    foreach(string key in "unfreeze".Split('|'))rules.Add(key,4);
    foreach(string key in "warden|warden check|warden disable|warden enable|warden group".Split('|'))rules.Add(key,5);
    foreach(string key in "warden info endscene|warden list|warden toggle".Split('|'))rules.Add(key,5);
    foreach(string key in "account addon|arena disband|ban character|ban ip|channel set ownership".Split('|'))rules.Add(key,6);
    foreach(string key in "character deleted delete|character deleted old|character deleted restore|character erase|event start".Split('|'))rules.Add(key,6);
    foreach(string key in "event stop|gobject add|gobject delete|gobject move|gobject turn".Split('|'))rules.Add(key,6);
    foreach(string key in "guard delete|guard handle|guild delete|itemdelete|linkgrave".Split('|'))rules.Add(key,6);
    foreach(string key in "npc add|npc delete|npc follow|npc move|pdump".Split('|'))rules.Add(key,6);
    foreach(string key in "pdump load|pdump write|server corpses|server exit|server idlerestart".Split('|'))rules.Add(key,6);
    foreach(string key in "server idlerestart cancel|server idleshutdown|server idleshutdown cancel|server plimit|server restart".Split('|'))rules.Add(key,6);
    foreach(string key in "server restart cancel|server set closed|server set loglevel|server set motd|server shutdown".Split('|'))rules.Add(key,6);
    foreach(string key in "server shutdown cancel|tele add|tele del|ticket delete|ticket reset".Split('|'))rules.Add(key,6);
    foreach(string key in "unban|unban account|unban character|unban ip|wp load".Split('|'))rules.Add(key,6);
    foreach(string key in "wp unload".Split('|'))rules.Add(key,6);
    foreach(string key in "account set password|bf enable|bf start|bf stop|bf switch".Split('|'))rules.Add(key,7);
    foreach(string key in "bf timer|bnetaccount|bnetaccount create|bnetaccount password|bnetaccount set".Split('|'))rules.Add(key,7);
    foreach(string key in "bnetaccount set password|character changeaccount|debug bg|debug ratedbg|disable add achievement_criteria".Split('|'))rules.Add(key,7);
    foreach(string key in "disable add battleground|disable add map|disable add mmap|disable add outdoorpvp|disable add quest".Split('|'))rules.Add(key,7);
    foreach(string key in "disable add spell|disable add vmap|disable remove achievement_criteria|disable remove battleground|disable remove map".Split('|'))rules.Add(key,7);
    foreach(string key in "disable remove mmap|disable remove outdoorpvp|disable remove quest|disable remove spell|disable remove vmap".Split('|'))rules.Add(key,7);
    foreach(string key in "gobject add temp|gobject set phase|group disband|lfg options|npc add formation".Split('|'))rules.Add(key,7);
    foreach(string key in "npc add item|npc add move|npc add temp|npc delete item|npc follow stop".Split('|'))rules.Add(key,7);
    foreach(string key in "npc set allowmove|npc set data|npc set entry|npc set factionid|npc set flag".Split('|'))rules.Add(key,7);
    foreach(string key in "npc set level|npc set link|npc set model|npc set movetype|npc set phase".Split('|'))rules.Add(key,7);
    foreach(string key in "npc set spawndist|npc set spawntime|reload|reload access_requirement|reload achievement_criteria_data".Split('|'))rules.Add(key,7);
    foreach(string key in "reload achievement_reward|reload all|reload all achievement|reload all area|reload all gossips".Split('|'))rules.Add(key,7);
    foreach(string key in "reload all item|reload all locales|reload all loot|reload all npc|reload all quest".Split('|'))rules.Add(key,7);
    foreach(string key in "reload all scripts|reload all spell|reload areatrigger_involvedrelation|reload areatrigger_tavern|reload areatrigger_teleport".Split('|'))rules.Add(key,7);
    foreach(string key in "reload auctions|reload autobroadcast|reload command|reload conditions|reload config".Split('|'))rules.Add(key,7);
    foreach(string key in "reload creature_linked_respawn|reload creature_loot_template|reload creature_onkill_reputation|reload creature_questender|reload creature_queststarter".Split('|'))rules.Add(key,7);
    foreach(string key in "reload creature_summon_groups|reload creature_template|reload creature_text|reload disables|reload disenchant_loot_template".Split('|'))rules.Add(key,7);
    foreach(string key in "reload event_scripts|reload fishing_loot_template|reload gameobject_loot_template|reload gameobject_questender|reload gameobject_queststarter".Split('|'))rules.Add(key,7);
    foreach(string key in "reload game_graveyard_zone|reload game_tele|reload gm_tickets|reload gossip_menu|reload gossip_menu_option".Split('|'))rules.Add(key,7);
    foreach(string key in "reload item_enchantment_template|reload item_loot_template|reload lfg_dungeon_rewards|reload locales_creature|reload locales_creature_text".Split('|'))rules.Add(key,7);
    foreach(string key in "reload locales_gameobject|reload locales_gossip_menu_option|reload locales_item|reload locales_npc_text|reload locales_page_text".Split('|'))rules.Add(key,7);
    foreach(string key in "reload locales_points_of_interest|reload locales_quest|reload mail_level_reward|reload mail_loot_template|reload milling_loot_template".Split('|'))rules.Add(key,7);
    foreach(string key in "reload npc_trainer|reload npc_vendor|reload page_text|reload pickpocketing_loot_template|reload points_of_interest".Split('|'))rules.Add(key,7);
    foreach(string key in "reload prospecting_loot_template|reload quest_poi|reload quest_template|reload reference_loot_template|reload reputation_reward_rate".Split('|'))rules.Add(key,7);
    foreach(string key in "reload reputation_spillover_template|reload reserved_name|reload scenes|reload skill_discovery_template|reload skill_extra_item_template".Split('|'))rules.Add(key,7);
    foreach(string key in "reload skill_fishing_base_level|reload skinning_loot_template|reload smart_scripts|reload spell_area|reload spell_bonus_data".Split('|'))rules.Add(key,7);
    foreach(string key in "reload spell_group|reload spell_group_stack_rules|reload spell_learn_spell|reload spell_linked_spell|reload spell_loot_template".Split('|'))rules.Add(key,7);
    foreach(string key in "reload spell_pet_auras|reload spell_proc|reload spell_proc_event|reload spell_required|reload spell_scripts".Split('|'))rules.Add(key,7);
    foreach(string key in "reload spell_target_position|reload spell_threats|reload trinity_string|reload vehicle_accessory|reload vehicle_template_accessory".Split('|'))rules.Add(key,7);
    foreach(string key in "reload warden_action|reload waypoint_data|reload waypoint_scripts|warden direct|warden reload".Split('|'))rules.Add(key,7);
    foreach(string key in "wp add|wp reload".Split('|'))rules.Add(key,7);
    return rules;
  }
  static string Quoted(IEnumerable<string> names){return "('"+string.Join("','",names.ToArray())+"')";}
  internal static Dictionary<string,int> Pending(IEnumerable<string> rows){
    var seen=new HashSet<string>(StringComparer.Ordinal);
    var changes=new Dictionary<string,int>(StringComparer.Ordinal);
    foreach(var row in rows){
      string[] fields=row.Split('\t');int value,original;
      if(fields.Length!=2||!Risk.TryGetValue(fields[0],out original)||!seen.Add(fields[0])||
         !int.TryParse(fields[1],NumberStyles.None,CultureInfo.InvariantCulture,out value)||
         (value!=original&&value<Staff))
        throw new IOException("관리 명령의 등급이 기본값과 다릅니다. world.command를 확인하세요.");
      if(value==original)changes.Add(fields[0],original);
    }
    if(seen.Count!=Risk.Count)throw new IOException("필수 관리 명령이 누락되었습니다. world.command를 확인하세요.");
    return changes;
  }
  static Dictionary<string,int> ReadDanger(LocalDatabase db){
    return Pending(db.Query("SELECT name,security FROM world.command WHERE name IN "+Quoted(Risk.Keys),Risk.Count));
  }
  static void RestrictDanger(ServerRuntime rt,LocalDatabase db){
    var pending=ReadDanger(db);
    if(pending.Count==0)return;
    var undo=new StringBuilder();var terms=new List<string>();
    foreach(var group in pending.GroupBy(x=>x.Value)){
      string match="name IN "+Quoted(group.Select(x=>x.Key));
      undo.AppendLine("UPDATE world.command SET security="+group.Key+" WHERE security=8 AND "+match+";");
      terms.Add("(security="+group.Key+" AND "+match+")");
    }
    Archive(rt.Root,"safety",undo.ToString());
    db.Check();
    string query="UPDATE world.command SET security=8 WHERE "+string.Join(" OR ",terms.ToArray());
    if(db.One(query+"; SELECT ROW_COUNT()")!=pending.Count.ToString(CultureInfo.InvariantCulture)||ReadDanger(db).Count!=0)
      throw new IOException("관리 명령 권한을 확인하지 못했습니다. KO_Patch\\backup\\GMView 백업을 확인하세요.");
    rt.Log("미니바 GM 보호 적용 · 관리 명령 "+pending.Count+"개 · 8등급 이상 · 백업 KO_Patch\\backup\\GMView");
  }
  static string[] Commands(LocalDatabase db){
    return db.Query("SELECT name,security FROM world.command WHERE name IN ('gm','gm visible','wp show') ORDER BY name",3).ToArray();
  }
  static bool Restricted(string[] rows){return rows.SequenceEqual(new[]{"gm\t8","gm visible\t8","wp show\t8"});}
  internal static bool Stock(string[] rows){return rows.SequenceEqual(new[]{"gm\t4","gm visible\t4","wp show\t6"});}
  static string SchemaProblem(ServerRuntime rt,LocalDatabase db,int realm){
    if(realm<1||rt.DbInfo[4]!="auth"||rt.Get("CharacterDatabaseInfo").Split(';').Last()!="characters"||
       rt.Get("WorldDatabaseInfo").Split(';').Last()!="world"||
       db.One("SELECT COUNT(*) FROM auth.realmlist")!="1"||
       db.One("SELECT COUNT(*) FROM auth.realmlist WHERE id="+realm+" AND gamebuild=18414")!="1")
      return "단일 18414 기본 DB에서만 GM 시야를 제한할 수 있습니다.";
    if(db.One("SELECT COUNT(*) FROM information_schema.tables WHERE TABLE_SCHEMA='world' AND TABLE_NAME='command' AND ENGINE IN ('MyISAM','InnoDB')")!="1"||
       db.One("SELECT COUNT(*) FROM information_schema.triggers WHERE EVENT_OBJECT_SCHEMA='world' AND EVENT_OBJECT_TABLE='command'")!="0")
      return "world.command의 사용자 지정 구조를 유지했습니다.";
    return null;
  }
  static string ViewProblem(ServerRuntime rt,LocalDatabase db,int realm,uint changing){
    if(rt.Get("GM.LoginState")!="2"&&rt.Get("GM.LoginState")!="0")return "월드 설정에서 GM.LoginState를 0 또는 2로 설정하세요.";
    if(rt.Get("GM.Visible")!="2"&&rt.Get("GM.Visible")!="1")return "월드 설정에서 GM.Visible을 1 또는 2로 설정하세요.";
    var rows=Commands(db);
    if(!Stock(rows)&&!Restricted(rows))return "사용자 지정 gm, gm visible 또는 wp show 권한을 유지했습니다.";
    if(Stock(rows)&&db.One("SELECT COUNT(*) FROM auth.account_access WHERE RealmID IN (-1,"+realm+") AND gmlevel BETWEEN 4 AND 6 AND id<>"+changing)!="0")
      return "별도 4~6등급 계정이 있어 공통 GM 명령 변경을 보류했습니다.";
    return null;
  }
  internal static string GrantProblem(ServerRuntime rt,LocalDatabase db,int realm,uint changing){
    string problem=SchemaProblem(rt,db,realm)??ViewProblem(rt,db,realm,changing);
    if(problem!=null)return problem;
    if(ReadDanger(db).Count>0&&!rt.World.Off)
      return "안전한 GM 권한 적용을 위해 월드 서버를 끈 후 다시 시도하세요.";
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
      if(problem!=null){rt.Log("GM 명령 제한 보류 · "+problem);return;}
      db.RequireTables("auth","account_access","realmlist");
      // Custom GM display settings must not leave destructive commands open.
      RestrictDanger(rt,db);
      problem=ViewProblem(rt,db,realm,0);
      if(problem!=null){rt.Log("GM 시야 제한 보류 · "+problem);return;}
      db.RequireTables("characters","characters");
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
