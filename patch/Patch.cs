using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
class Skip : Exception {
  public Skip(string m) : base(m) {}
}
class Part {
  public string Id, Name, Info;
  public bool Must;
}
class Step {
  public string Part, Id, Name, Check, Dump, Undo;
  public string[] Files;
  public bool Server;
}

partial class Core {
  public const string Ver = "3.5.0";
  public string Root, Client, Error = "";
  public HashSet<string> On = new HashSet<string>();
  public Action<string> Say = s => {};
  public Action<int> Pct = p => {};
  string P, U, W;
  static readonly bool Unix = Path.DirectorySeparatorChar == '/';
  public static readonly Part[] Parts = { new Part { Id = "ko", Name = "한글화", Info = "퀘스트, NPC, 아이템, 시스템 메시지, 도움말, 펫, 지역 이름", Must = true },
                                          new Part { Id = "names", Name = "봇 이름 한글", Info = "봇 이름 약 1만 개" },
                                          new Part { Id = "zones", Name = "봇 전 지역 배치", Info = "그늘숲에만 몰리지 않게 레벨별 지역으로 분산" },
                                          new Part { Id = "guild", Name = "길드 28개", Info = "봇이 가입할 한글 길드. 이미 길드가 있으면 건너뜀" },
                                          new Part { Id = "ah", Name = "경매장 봇", Info = "진영마다 물품 600~800개를 올리고 입찰도 함" },
                                          new Part { Id = "botfix", Name = "봇 주술사 치유 수정", Info = "치유를 못 하던 주술사 봇과 빠진 성기사 기술" },
                                          new Part { Id = "gm", Name = "GM 미니바 애드온", Info = "GM 계정용 도구 모음. 일반 유저는 필요 없음" },
                                          new Part { Id = "chat", Name = "봇 대화 애드온", Info = "실제 퀘스트로 나누는 채팅. 자기 화면에만 보임" },

                                          new Part { Id = "control", Name = "봇 제어와 던전 도우미", Info = "파티 관리, 전투 요청, 던전 상태 확인" },
                                          new Part { Id = "ai", Name = "한국어 AI 대화 모델", Info = "귓속말에 한국어로 답함. 약 1.5GB 내려받음" } };
  const string T0 =
      "locales_creature locales_quest locales_quest_objective locales_npc_text locales_gossip_menu_option locales_page_text db_script_string locales_item locales_gameobject locales_creature_text locales_points_of_interest";
  const string Swap =
      "SET @old:=(SELECT guid FROM creature WHERE id=16156 AND guid>=10253852 ORDER BY guid LIMIT 1); UPDATE creature SET guid=9857813 WHERE guid=79707 AND id=8670; UPDATE creature SET guid=10021066 WHERE guid=4656 AND id=44866; UPDATE creature SET guid=9917934 WHERE guid=23442 AND id=8661; UPDATE creature SET guid=79707 WHERE guid=@old AND id=16156; UPDATE linked_respawn SET guid=79707 WHERE guid=@old; UPDATE linked_respawn SET linkedGuid=79707 WHERE linkedGuid=@old;";
  const string GuildIn =
      "'판다리아의안개','강철호드','스톰윈드수호대','다르나서스파수대','아이언포지기사단','얼라이언스의검','은빛여명회','길니아스해방군','빛의수호자','아직도레벨업중','와우하다배고파','눕는게취미입니다','직장인길드','새벽반','낚시가최고야','위대한호드','서리늑대부족','썬더블러프대족장','센진부족','검은바위산','언더시티연합','명예로운부족','붉은용군단','버스태워주세요','로그는안봅니다','야근하고접속','치킨은살안쪄요','현실은무직'";
  public static readonly Step[] Steps = {
    new Step {
      Part = "ko", Id = "text", Name = "퀘스트, NPC, 아이템", Server = true, Dump = "world:" + T0, Files = new[] { "world:ko_patch_81", "world:ko_patch_81_reward_text" },
      Check = "SELECT (SELECT COUNT(*) FROM world.locales_quest WHERE Title_loc1<>'')>=17877 AND (SELECT COUNT(*) FROM world.locales_quest WHERE OfferRewardText_loc1<>'')>1000"
    },
    new Step {
      Part = "ko", Id = "more", Name = "2.1 추가 번역", Server = true, Files = new[] { "world:ko_more" },
      Check =
          "SELECT (SELECT COUNT(*) FROM world.locales_quest WHERE (Id=62 AND EndText_loc1='개미굴 광산 조사') OR (Id=12834 AND Title_loc1<>''))=2 AND (SELECT COUNT(*) FROM world.locales_npc_text WHERE ID=12270 AND Text0_1_loc1 LIKE '저희는%')=1"
    },
    new Step {
      Part = "ko", Id = "system", Name = "시스템 메시지와 도움말", Server = true, Dump = "world:trinity_string command;auth:autobroadcast", Files = new[] { "world:system_ko" },
      Check = "SELECT (SELECT COUNT(*) FROM world.command WHERE name='wpgps' AND help LIKE '사용법%')=1 AND (SELECT COUNT(*) FROM world.trinity_string WHERE content_loc1<>'')>1000"
    },
    new Step {
      Part = "ko", Id = "full", Name = "2.2 전체 번역", Server = true, Files = new[] { "world:ko_full" },
      Check =
          "SELECT (SELECT COUNT(*) FROM world.locales_quest WHERE (Id=39999 AND Title_loc1='일일 퀘스트') OR (Id=30449 AND OfferRewardText_loc1 LIKE '학 카드%'))=2 AND (SELECT COUNT(*) FROM world.locales_page_text WHERE entry=3130 AND Text_loc1 LIKE '%랜드그렌%')=1 AND (SELECT COUNT(*) FROM world.locales_points_of_interest WHERE entry=61029 AND icon_name_loc1<>'')=1"
    },
    new Step {
      Part = "ko", Id = "rest", Name = "시전 막대, 상점, 펫 이름", Server = true,
      Dump = "world:pet_name_generation player_text locales_battle_pay_product locales_battle_pay_group locales_battle_pay_entry locales_achievement_reward",
      Files = new[] { "world:rest_ko", "characters:pets_ko" },
      Undo =
          "UPDATE world.creature_template SET name='Water Elemental' WHERE name='물의 정령'; UPDATE characters.character_pet p JOIN characters.character_pet_names_en e ON e.id=p.id SET p.name=e.name; DROP TABLE characters.character_pet_names_en",
      Check =
          "SELECT (SELECT COUNT(*) FROM information_schema.tables WHERE table_schema='characters' AND table_name='character_pet_names_en')=1 AND (SELECT COUNT(*) FROM world.creature_template WHERE name='Water Elemental')=0"
    },
    new Step { Part = "ko", Id = "updates", Name = "추가 번역 및 월드 DB 수정", Server = true, Files = new string[0] },
    new Step { Part = "ko", Id = "my", Name = "내 수정", Server = true, Files = new[] { "world:my" } },
    new Step { Part = "ko", Id = "dbc", Name = "지역과 펫 종류 이름", Server = true },
    new Step { Part = "names", Id = "names", Name = "봇 이름", Server = true, Dump = "characters:ai_playerbot_names", Files = new[] { "characters:ko_bot_names" },
               Check = "SELECT COUNT(*)=1 FROM characters.ai_playerbot_names WHERE name_id=1 AND name='유지율'" },
    new Step {
      Part = "zones", Id = "zones", Name = "봇 지역", Server = true, Dump = "world:playerbot_zone", Files = new[] { "world:bot_zones" },
      Check =
          "SELECT (SELECT COUNT(*) FROM world.playerbot_zone WHERE zone_type_flags IN (1,16,32))>0 AND (SELECT COUNT(*) FROM world.playerbot_zone WHERE zone_type_flags IN (1,16,32) AND force_enable=0)=0"
    },
    new Step { Part = "botfix", Id = "botfix", Name = "봇 기술", Server = true, Dump = "world:playerbot_action", Files = new[] { "world:botfix" },
               Check = "SELECT COUNT(*)=0 FROM world.playerbot_action WHERE id IN (708,26302,27018,27019) AND action_type=0" },
    new Step {
      Part = "guild", Id = "guild", Name = "길드", Server = true, Files = new[] { "characters:bot_guilds", "characters:bot_guilds2" },
      Check = "SELECT COUNT(*)>=20 FROM characters.guild WHERE name IN (" + GuildIn + ")",
      Undo =
          "CREATE TEMPORARY TABLE characters.kg AS SELECT guildid FROM characters.guild WHERE guildid<=28 AND name IN (" + GuildIn +
          "); DELETE FROM characters.guild_member WHERE guildid IN (SELECT guildid FROM characters.kg); DELETE FROM characters.guild_rank WHERE guildid IN (SELECT guildid FROM characters.kg); DELETE FROM characters.guild WHERE guildid IN (SELECT guildid FROM characters.kg); UPDATE characters.characters c JOIN characters.guild_leader_names_en e ON e.guid=c.guid SET c.name=e.name; DROP TABLE characters.guild_leader_names_en"
    },
    new Step {
      Part = "ah", Id = "ah", Name = "경매장", Server = true, Dump = "characters:auctionhousebot", Files = new[] { "world:auction_world", "characters:auction" },
      Undo = "USE world; " + Swap + " UPDATE characters.characters SET name='Menandros' WHERE guid=43566 AND account=3 AND name='경매상인'",
      Check =
          "SELECT (SELECT COUNT(*) FROM characters.characters WHERE guid=43566 AND account=3)=1 AND (SELECT MIN(minitems) FROM characters.auctionhousebot WHERE auctionhouse IN (2,6,7))>=600 AND (SELECT COUNT(*) FROM world.creature WHERE (guid=79707 AND id=8670) OR (guid=4656 AND id=44866) OR (guid=23442 AND id=8661))=3"
    },
    new Step { Part = "island", Id = "island", Name = "GM의 섬 꾸미기", Server = true, Files = new[] { "world:gm_island" } },
    new Step { Part = "island_off", Id = "island_off", Name = "GM의 섬 원래대로", Server = true, Files = new[] { "world:gm_island_off" } },
    new Step { Part = "ko", Id = "conf", Name = "설정 파일", Server = true },
    new Step { Part = "gm", Id = "gm", Name = "GM 미니바" },
    new Step { Part = "chat", Id = "chat", Name = "봇 대화" },
    new Step { Part = "control", Id = "control", Name = "봇 제어 · 던전" },
  };
  internal const string Model = "kanana-1.5-2.1b-instruct-Q4_K_M.gguf", Sha = "24d3db59d0af2c85c0afc0bbc99da1174b73ef6728bce2650bd91bec28ad1c81";
  public const string Url = "https://huggingface.co/DevQuasar/kakaocorp.kanana-1.5-2.1b-instruct-2505-GGUF/resolve/main/kakaocorp.kanana-1.5-2.1b-instruct-2505.Q4_K_M.gguf";
  public const string KananaDigest = Sha;

  string Dir(params string[] a) {
    var s = Root;
    foreach (var x in a) s = Path.Combine(s, x);
    return s;
  }
  string Mk(string d) {
    Directory.CreateDirectory(d);
    return d;
  }
  string Ko {
    get { return Dir("KO_Patch"); }
  }
  string Org(string f) { return Path.Combine(Ko,"backup","original",f); }
  public string LogFile {
    get { return Path.Combine(Ko, "ko_patch_log.txt"); }
  }
  public void Log(string s) {
    try {
      if (Root != null) {SafeFiles.NoLinks(Root,LogFile);Mk(Ko);}
      if (Root != null) File.AppendAllText(LogFile, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + s.Replace("\n", " / ") + "\r\n", Encoding.UTF8);
    } catch {}
  }
  void Tell(string s) {
    Log(s);
    Say(s);
  }
  static byte[] BuiltIn(string n) {
    using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(n + ".gz")) using (var g = new GZipStream(s, CompressionMode.Decompress)) using (
        var m = new MemoryStream()) {
      g.CopyTo(m);
      return m.ToArray();
    }
  }
  string Txt(string n) { return Encoding.UTF8.GetString(Res(n)); }
  static bool Same(byte[] a, byte[] b) {
    if (a.Length != b.Length) return false;
    for (int i = 0; i < a.Length; i++)
      if (a[i] != b[i]) return false;
    return true;
  }

  internal void ReadConf() {
    string t;
    try {
      t = File.ReadAllText(Dir("Repack", "worldserver.conf"), Encoding.UTF8);
    } catch (Exception e) { throw new Exception("worldserver.conf를 읽지 못했습니다.\n" + e.Message); }
    var want = new Dictionary<string, string> { { "LoginDatabaseInfo", "auth" }, { "WorldDatabaseInfo", "world" }, { "CharacterDatabaseInfo", "characters" } };
    string first = null;
    foreach (var k in want) {
      var m = Regex.Match(t, "^" + k.Key + "\\s*=\\s*\"([^\"]*)\"", RegexOptions.Multiline);
      var a = m.Groups[1].Value.Split(';');
      if (!m.Success || a.Length != 5) throw new Exception("worldserver.conf에서 " + k.Key + " 항목을 읽지 못했습니다.");
      if (a[4].Trim() != k.Value) throw new Exception("DB 이름이 기본값(" + k.Value + ")과 다릅니다. 이 패치는 기본 이름의 DB만 지원합니다.");
      var id = string.Join(";", a.Take(4).ToArray());
      if (first == null)
        first = id;
      else if (first != id)
        throw new Exception("DB마다 접속 정보가 다릅니다. 이 패치는 DB 세 개가 같은 서버에 있어야 합니다.");
      if (!ServerRuntime.Local(a[0].Trim()) || !Regex.IsMatch(a[1],@"^[0-9]{1,5}$") || !Regex.IsMatch(a[2], @"^[a-zA-Z0-9_.-]+$"))
        throw new InvalidDataException("기본 로컬 DB 구성을 확인하세요.");
      P = a[1].Trim();
      U = a[2].Trim();
      W = a[3];
    }
  }
  ProcessStartInfo My(string exe, string args) {
    VerifySql();
    var i = new ProcessStartInfo(Unix ? exe : Dir("Database", "_Server", "mysql", "bin", exe + ".exe"),
                                 "--no-defaults --protocol=tcp --connect-timeout=6 -h 127.0.0.1 -P " + P + " -u " + U + " --default-character-set=utf8mb4 " +
                                     args) { UseShellExecute = false,       CreateNoWindow = true,        RedirectStandardInput = true,
                                             RedirectStandardOutput = true, RedirectStandardError = true, StandardErrorEncoding = Encoding.UTF8 };
    i.WorkingDirectory=Dir("Database","_Server");
    i.EnvironmentVariables["MYSQL_PWD"] = W;
    return i;
  }
  internal static int TransferProgress(long done,long len) {
    // The pipe can drain before MySQL has applied the last statements.
    return done>=len?-1:(int)(done*100/Math.Max(1,len));
  }
  string Run(string db, Stream sql) {
    var i = My("mysql", "--binary-mode --local-infile=0 -N " + db);
    i.StandardOutputEncoding = Encoding.UTF8;
    var o = new StringBuilder();
    var e = new StringBuilder();
    bool wrote=true;
    using (var p = new Process { StartInfo = i }) {
      p.OutputDataReceived += (s, a) => {
        if (a.Data != null) lock (o) o.AppendLine(a.Data);
      };
      p.ErrorDataReceived += (s, a) => {
        if (a.Data != null) lock (e) e.AppendLine(a.Data);
      };
      p.Start();
      p.BeginOutputReadLine();
      p.BeginErrorReadLine();
      try {
        var buf = new byte[1 << 16];
        int n;
        long done = 0, len = sql.Length;
        int last = -1;
        while ((n = sql.Read(buf, 0, buf.Length)) > 0) {
          p.StandardInput.BaseStream.Write(buf, 0, n);
          done += n;
          int q = TransferProgress(done,len);
          if (len > 1000000 && q != last) {
            last = q;
            if(q<0)Work.Send("DB에 자료를 보냈습니다. 적용 결과를 확인하고 있습니다.",-1);
            else Pct(q);
          }
        }
        p.StandardInput.BaseStream.Flush();
        p.StandardInput.Close();
      } catch (IOException) { wrote=false; try { p.StandardInput.Close(); } catch (IOException) {} }
      p.WaitForExit();
      Error = e.ToString().Trim();
      if (!string.IsNullOrEmpty(W)) Error = Error.Replace(W,"***");
      if (Error.Length>340) Error=Error.Substring(0,340);
      return p.ExitCode == 0 && wrote ? o.ToString().Trim() : null;
    }
  }
  string Q(string sql, string db = "mysql") { return Run(db, new MemoryStream(new UTF8Encoding(false).GetBytes("SET NAMES utf8mb4;\n" + sql + ";\n"))); }
  void Live() {
    if (!InCommit) Work.Check();
  }
  // 설정 파일: 받는 사람의 값은 그대로 두고 설명만 한글로 바꾼 뒤, 고른 기능에 필요한 항목만 바꾼다.
  static readonly Regex Kv = new Regex("^[ \\t]*([A-Za-z][\\w.]*)[ \\t]*=([^\\r\\n]*)", RegexOptions.Multiline);
  const string Extra = "# 이전 설정 파일에만 있던 항목";
  internal string NewConf(string n, string cur) {
    var have = new Dictionary<string, Queue<string>>();
    foreach (Match m in Kv.Matches(cur)) {
      Queue<string> q;
      if (!have.TryGetValue(m.Groups[1].Value, out q)) have[m.Groups[1].Value] = q = new Queue<string>();
      q.Enqueue(m.Value.TrimEnd());
    }
    var used = new HashSet<string>();
    var last = new Dictionary<string, string>();
    var template = Txt(n);
    var t = Kv.Replace(template, m => {
      var k = m.Groups[1].Value;
      used.Add(k);
      Queue<string> q;
      if (have.TryGetValue(k, out q)) {
        if (q.Count > 0) last[k] = q.Dequeue();
        return last[k];
      }
      return "#" + m.Value;
    });
    var nl = t.Contains("\r\n") ? "\r\n" : "\n";
    var ex = have.Where(x => !used.Contains(x.Key)).ToList();
    if (ex.Count > 0) {
      t = t.TrimEnd() + nl + nl + Extra + nl;
      foreach (var x in ex) t += last.ContainsKey(x.Key) ? last[x.Key] + nl : x.Value.Last() + nl;
    }
    // Keep all values and comments for previously localized or customized files.
    // Rebuild Korean headings only on an exact copy of the matching stock file.
    if (!On.Contains("ko") || !KoreanHeadings || !WorldOptions.IsStock(n, cur)) t = cur;
    Action<string,string> set=(k,v)=> { t=WorldOptions.Put(t,k,v); };
    if (n != "worldserver") return t;
    if (On.Contains("ko")) {
      if(!KeepWorldPreferences)t=WorldOptions.KoreanNames(t);
      set("DBC.Locale", "1");
    }
    if (!KeepWorldPreferences && On.Contains("ah") && !skipped.Contains("ah")) {
      set("AuctionHouseBot.Account", "3");
      set("AuctionHouseBot.GUID", "43566");
      set("AuctionHouseBot.EnableSeller", "1");
      set("AuctionHouseBot.EnableBuyer", "1");
      set("AuctionHouseBot.EnableBuyerNeutral", "1");
      set("AuctionHouseBot.ItemsPerCycle", "2000");
    }
    if (On.Contains("ai") && ModelVerified) {
      set("PlayerBots.AI.Model", "\"" + Model + "\"");
      if(PreserveEnabledAI||KeepWorldPreferences&&Rt!=null&&Rt.Get(Kanana.Flag)=="1")
        return WorldOptions.Change(t,Options);
      set("PlayerBots.AI.Enabled", "1");
      set(AiStartup.PromptKey, "0");
      set("PlayerBots.Chat.Enable", "1");
      set("PlayerBots.Chat.WhisperResponse", "1");
      set("PlayerBots.AI.ContextSize", "1024");
      set("PlayerBots.AI.ConversationHistorySize", "2");
      set("PlayerBots.AI.MaxTokens", "50");
      set("PlayerBots.AI.TimeoutMs", "2000");
    }
    return WorldOptions.Change(t, Options);
  }
  static readonly string[] Confs = { "worldserver", "authserver" };
  static readonly string[][] Dbc = { new[] { "CreatureFamily.dbc", "family" }, new[] { "AreaTable.dbc", "area" } };
  internal readonly HashSet<string> skipped = new HashSet<string>();

  static IEnumerable<string[]> ListOf(string kind) { return Encoding.UTF8.GetString(BuiltIn("list")).Split('\n').Where(l => l.StartsWith(kind)).Select(l => l.Substring(2).Split('|')); }
  internal bool Done(Step s) {
    switch (s.Id) {
    case "conf":
      return Confs.All(n => {
        var c = WorldOptions.Read(Dir("Repack", n + ".conf"));
        return NewConf(n, c) == c;
      });
    case "dbc":
      return Dbc.All(x => ServerDbc.Match(ServerDbc.Target(Root,x[0]),Res(x[1])));
    // 내수정.sql은 내용이 바뀔 때마다 다시 적용한다. 적용한 내용의 해시는 backup\original\my.sha에 둔다.
    case "updates": return MoreKo(false).Count==0;
    case "my":
      return MyEmpty() || (File.Exists(Org("my.sha")) && File.ReadAllText(Org("my.sha")).Trim() == MySha());
    case IslandOn: return IslandDone(true);
    case IslandOff: return IslandDone(false);
    case "gm":
    case "chat":
    case "control":
      if (Client == null) throw new Skip("게임 폴더 없음");
      return Addon(s.Id, false) == 0;
    case "zones":
      // The 8.1 Korean profile normally forces every field. A recognized
      // user-selected alternative must survive an install check or update.
      var forced=Q(s.Check);
      if(forced=="1")return true;
      if(forced!="0")throw new IOException("봇 지역 배치 확인 실패");
      using(var db=new LocalDatabase(Rt,false)){
        db.Exec("START TRANSACTION READ ONLY");
        bool done=BotLayout.AlreadyConfigured(db.Query(BotLayout.Select,100),db.Query(BotLayout.Fields,100),db.Query(BotLayout.Cities,8));
        db.Exec("ROLLBACK");db.Check();
        return done;
      }
    case "guild":
      if (Q(s.Check) == "1") return true;
      if (Q("SELECT COUNT(*) FROM characters.guild WHERE guildid<=28") != "0") throw new Skip("건너뜀: 이미 길드가 있음");
      if (Q("SELECT COUNT(*) FROM characters.characters WHERE (guid=43777 AND account=24) OR (guid=43654 AND account=11)") != "2") throw new Skip("건너뜀: 기본 캐릭터 없음");
      return false;
    case "ah":
      if (Q(s.Check) == "1") return true;
      if (Q("SELECT COUNT(*) FROM characters.characters WHERE guid=43566 AND account=3") != "1") throw new Skip("건너뜀: 기본 캐릭터 없음");
      if (Q("SELECT COUNT(*) FROM world.creature WHERE (guid IN (79707,9857813) AND id=8670) OR (guid IN (4656,10021066) AND id=44866) OR (guid IN (23442,9917934) AND id=8661)") !=
          "3")
        throw new Skip("건너뜀: 경매인 자료가 다름");
      return false;
    default:
      var r = Q(s.Check);
      if (r == null) throw new Exception(s.Name + " 확인 실패\n" + Error);
      return r == "1";
    }
  }
  bool MyEmpty() {
    return Txt("my").Split('\n').All(l => {
      l = l.Trim('\uFEFF', ' ', '\t', '\r');
      return l == "" || l.StartsWith("--");
    });
  }
  string MySha() { using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(Res("my"))).Replace("-", "").ToLower(); }
  internal void Apply(Step s) {
    switch (s.Id) {
    case "updates": WriteMoreKo();return;
    case "conf":
      foreach (var n in Confs) {
        var f = Dir("Repack", n + ".conf");
        var c = WorldOptions.Read(f);
        var t = NewConf(n, c);
        if (t == c) continue;
        Backup.Replace(f, WorldOptions.Bytes(f,t));
        if(WorldOptions.Read(f)!=t.TrimStart('\uFEFF'))throw new IOException(n+".conf 파일을 저장한 뒤 내용이 달라졌습니다.");
      }
      return;
    case "dbc":
      ServerDbc.Install(Root,Backup,Dbc,Res);
      return;
    case "gm":
    case "chat":
    case "control":
      Addon(s.Id, true);
      return;
    }
    if (!HasFullBackup) throw new IOException("DB 백업을 확인하지 못했습니다.");
    foreach (var x in s.Files) {
      Live();
      var a = x.Split(':');
      if (a[1] == "bot_guilds" && Q("SELECT COUNT(*) FROM characters.guild WHERE guildid IN (1,2)") != "0") continue;
      Tell(s.Name + " 적용 중입니다...");
      if (Run(a[0], new MemoryStream(SqlFor(a[1]))) == null) throw new Exception(s.Name + " 적용 실패\n" + Error);
    }
    if (s.Id == "my") Backup.Replace(Org("my.sha"), Encoding.ASCII.GetBytes(MySha()));
  }

}
