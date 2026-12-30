using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

// Only the 74 rows managed by the first two UPDATEs of bot_zones.sql.
// Pin their ids, flags, counts and level buckets. Never infer an editable
// 8.1 layout from a total alone. No DB rows are shipped with this feature.
sealed class BotLayout {
  internal readonly string Name,Range;
  internal readonly int Sum;
  readonly string digest,minimum,maximum;
  internal bool Dynamic{get{return follow;}}
  bool follow;
  BotLayout(string name,string range,int sum,string min,string max,string hash){
    Name=name;Range=range;Sum=sum;minimum=min;maximum=max;digest=hash;follow=sum==0;
  }
  const string Starter="max_level<=10 AND min_level>=4";
  const string Table="world.playerbot_zone";
  const string Only=" WHERE zone_type_flags=1";
  internal static readonly BotLayout Low=new BotLayout("지역당 1명","각 지역 1명",74,"1","1",
    "7B62BF32847C32DD4DF9C9354E31A0FB5169D097D077FAB22BF3B05E827E2F72");
  internal static readonly BotLayout Half=new BotLayout("절반 배치","67곳 1~2명, 7곳 2~3명",155,
    "IF("+Starter+",2,1)","IF("+Starter+",3,2)",
    "82635D14C9432C2FD08EED960E9DD7AD529C07A491015841D74E43A65BEE3252");
  internal static readonly BotLayout Default=new BotLayout("패치 기본","67곳 2~4명, 7곳 4~6명",310,
    "IF("+Starter+",4,2)","IF("+Starter+",6,4)",
    "02285B4AEEEBD89D3418839DC2267D321F9796315F25A1732530FCC4035723A5");
  internal static readonly BotLayout[] Choices={Low,Half,Default};
  internal static readonly BotLayout Quiet=new BotLayout("유저 지역 · 소규모","활성 필드당 4~6명",0,"4","6",
    "BEAB89FB47D7BE63B28639FADC02DB9BA354824BB750C2652F064F333C285728");
  internal static readonly BotLayout Near=new BotLayout("유저 지역 · 보통","활성 필드당 8~12명",0,"8","12",
    "C893349996841168341F1956F9EA5B02B0D0926C0CC272FE9D14450BE0CACEB9");
  internal static readonly BotLayout Crowd=new BotLayout("유저 지역 · 혼잡","활성 필드당 12~18명",0,"12","18",
    "F0FC87321140DE8013089B883EF793D3C4255E71D28374CDCBBBCC6C9C37377F");
  internal static readonly BotLayout[] DynamicChoices={Quiet,Near,Crowd};
  internal static readonly BotLayout[] Known=Choices.Concat(DynamicChoices).ToArray();
  internal string Summary{get{return Name+"   ·   "+Range+(Dynamic?"   ·   월드 동적 관리":Known.Contains(this)?"   ·   지역별 최대 인원 합계 "+Sum+"명":"");}}
  internal int Target{get{return Dynamic?int.Parse(maximum):0;}}
  internal const string Fields="SELECT zone_id,map,min_level,max_level,team_disabled,disabled_races FROM "+Table+Only+" ORDER BY zone_id";
  internal const string Cities="SELECT zone_id,zone_type_flags,force_enable FROM "+Table+" WHERE zone_type_flags IN (16,32) ORDER BY zone_id";
  static string Digest(List<string> rows){return ServerFiles.Hash(new MemoryStream(Encoding.UTF8.GetBytes(string.Join("\n",rows)+"\n")));}
  static bool StockFields(List<string> rows){
    return rows!=null&&rows.Count==74&&Digest(rows)=="63800BDF32F8C0E627C02EA475C14C845704718D711C39CAA9F26E6BD2F4A855";
  }
  internal static bool FieldData(List<string> rows,List<string> cities){
    return StockFields(rows)&&cities!=null&&cities.SequenceEqual(new[]{"1519\t32\t1","1637\t16\t1"});
  }
  // Only the exact untouched 8.1 distribution can receive its initial forced
  // layout. Never treat an incomplete user edit as a fresh install.
  internal static bool AlreadyConfigured(List<string> fields,List<string> metadata,List<string> cities){
    if(StockFields(metadata)&&cities!=null&&cities.SequenceEqual(new[]{"1519\t32\t0","1637\t16\t0"})&&
       fields!=null&&fields.Count==74&&Digest(fields)=="9B9668A5DB97D3335AB45F2677397A766B7F13DE5E8E1E18A230767EEE019B44")return false;
    if(FieldData(metadata,cities)&&fields!=null&&fields.Count==74){
      if(Identify(fields)!=null)return true;
    }
    throw new IOException("8.1 원본이나 저장한 봇 배치와 달라 자동 변경을 중단했습니다. 기존 필드·진영·도시 설정을 유지합니다.");
  }
  internal bool Matches(BotLayout other){return other!=null&&other.digest==digest;}
  internal string WriteAfter(BotLayout previous){
    if(previous==null||!Known.Contains(this))throw new IOException("배치 형식을 확인할 수 없습니다.");
    if(!Dynamic&&!previous.Dynamic)return Update;
    return "UPDATE "+Table+" SET force_enable="+(Dynamic?"0":"1")+",min_player_amount="+minimum+",max_player_amount="+maximum+Only;
  }
  internal static bool ReadyForDynamic(WorldDocument doc){
    if(doc==null)return false;
    foreach(var key in new[]{"PlayerBots.DynamicManagement","PlayerBots.PlayerbotEnableWorld","PlayerBots.ForceActive"}){
      WorldRow r;
      if(!doc.Single.TryGetValue(key,out r)||r.Hidden||r.Value!=(key=="PlayerBots.ForceActive"?"0":"1"))return false;
    }
    return true;
  }
  internal const string Select="SELECT zone_id,zone_type_flags,min_player_amount,max_player_amount,force_enable,IF("+Starter+",1,0) FROM "+Table+Only+" ORDER BY zone_id";
  internal string Update{get{return "UPDATE "+Table+" SET min_player_amount="+minimum+",max_player_amount="+maximum+Only;}}
  internal static BotLayout Identify(List<string> rows){
    if(rows!=null&&rows.Count==74){
      string hash=Digest(rows);
      var known=Known.FirstOrDefault(p=>p.digest==hash);
      if(known!=null)return known;
      bool near;int goal;
      if(BotBudget.TryFields(rows,out near,out goal))
        return new BotLayout(near?"유저 위치 우선":"직접 분산",near?"활성 필드당 "+goal+"명":"필드 총 "+goal+"명",
          near?0:goal,"0",goal.ToString(System.Globalization.CultureInfo.InvariantCulture),hash){follow=near};
    }
    throw new InvalidDataException("이 서버의 지역 배치가 지원하는 8.1 한글 패치와 다릅니다. 기존 배치를 그대로 두었습니다.\n한글 패치 적용 여부와 직접 수정한 지역이 있는지 확인하세요.");
  }
  internal static string Explain(BotLayout from,BotLayout to,string configured){
    return "현재    "+from.Summary+"\r\n변경    "+to.Summary+
      "\r\n\r\n"+(to.Dynamic?"필드 74곳의 상시 강제 배치를 풀고, 해당 필드의 최소·최대 인원을 바꿉니다. 유저나 대기열에 따른 생성·회수 시점은 월드가 결정합니다.":from.Dynamic?"필드 74곳의 상시 강제 배치를 복구하고 최소·최대 인원을 바꿉니다.":"74개 지역의 최소·최대 인원만 변경합니다.")+
      "\r\n레벨·진영·종족 제한, 도시, 봇 구동값("+configured+"), AI 대화는 그대로 둡니다."+
      (to.Dynamic?"\r\n유저 추적이나 1대1 진영 비율을 강제하지 않으며, 여러 지역이 동시에 활성화되면 부하가 커질 수 있습니다.":"")+
      "\r\n도시 등 다른 곳의 봇도 있어 실제 접속 수는 합계와 다를 수 있습니다."+
      (configured=="0"?"\r\n현재 봇 설정이 0이므로 봇을 켜지 않습니다.":"")+
      "\r\n\r\n저장할 때 이 서버의 DB만 잠시 켜서 원래 값을 백업하고 결과를 확인합니다.\r\n서버는 자동으로 켜지지 않습니다. 메인에서 ‘서버 켜기’를 눌러 주세요."+
      "\r\n원복하려면 ‘봇 설정 → 인원 설정’에서 변경 전 방식과 필드 인원을 입력하세요.";
  }
}

partial class Core {
  internal bool ZoneCommitRequested,ZoneVerified;
  internal FieldReport VerifiedFields;

  void SaveBotRows(List<string> rows,BotLayout previous,BotLayout next){
    Backup=new Snapshot(Root,null);
    var path=SafeFiles.Under(Backup.Where,"playerbot_zone.tsv");
    SafeFiles.NoLinks(Root,path);
    SafeFiles.Space(Root,8192);
    if(Backup.Used)throw new IOException("백업 폴더가 이미 있습니다. 다시 시도하세요.");
    var bytes=Encoding.UTF8.GetBytes("zone_id\tzone_type_flags\tmin_player_amount\tmax_player_amount\tforce_enable\tstarter_rule\n"+string.Join("\n",rows)+"\n");
    SafeFiles.Atomic(path,bytes);
    if(!File.ReadAllBytes(path).SequenceEqual(bytes))throw new IOException("기존 지역 배치 백업을 확인할 수 없습니다.");
    Backup.Note("지역 배치 저장 전 원본   "+previous.Summary+"\r\n요청 배치   "+next.Summary+
      "\r\nworld.playerbot_zone   지역 유형 1의 인원 설정 74개 행   playerbot_zone.tsv"+
      "\r\n복구하려면 봇 설정 → 인원 설정에서 변경 전 방식과 필드 인원을 입력하세요.");
  }

  // An explicit, offline-only operation. Preview returns with the maintenance
  // process already closed. Saving starts a new, identity-checked session.
  internal BotLayout BotZones(WorldDocument config,BotLayout expected,BotLayout desired){
    bool save=desired!=null;
    if(config==null||save!=(expected!=null))throw new InvalidOperationException("현재 배치를 먼저 확인하세요.");
    Work.Check();Snapshot.CheckInterrupted(Root);
    if(save&&PendingBots.Stamp(Root)!=null)throw new IOException("예약된 배치를 먼저 확인하세요.");
    SafeFiles.NoLinks(Root,Path.Combine(Root,@"Database\_Server\mysql\data"));
    Rt=new ServerRuntime(Root);Rt.Poll();
    if(Rt.Issue!=null)throw new IOException("서버 확인이 필요합니다. "+Rt.Issue);
    if(Rt.Busy)throw new IOException("메인에서 ‘서버 끄기’를 누르고 완전히 종료된 뒤 다시 시도하세요.");
    config.EnsureSame(Rt.WorldConf);
    ServerFiles.RequireBase(Root,false);
    ReadSelectedDatabase();
    try{
      StartDb();Work.Check();VerifySql();
      StageName("74개 지역의 봇 배치를 확인하고 있습니다.");
      using(var db=new LocalDatabase(Rt,true)){
        if(save)db.Exec("SET TRANSACTION ISOLATION LEVEL SERIALIZABLE; START TRANSACTION");
        var rows=db.Query(BotLayout.Select+(save?" FOR UPDATE":""),100);
        db.RequireTables("world","playerbot_zone");
        BotLayout before=BotLayout.Identify(rows);
        Work.Check();config.EnsureSame(Rt.WorldConf);VerifySql();
        if(!save)return before;
        if(!BotLayout.FieldData(db.Query(BotLayout.Fields+" FOR UPDATE",100),db.Query(BotLayout.Cities+" FOR UPDATE",8)))
          throw new IOException("8.1 지역, 진영 또는 도시 자료가 달라 기존 설정을 유지합니다.");
        if(desired.Dynamic&&!BotLayout.ReadyForDynamic(config))throw new IOException("봇 설정에서 필드 봇·필드 봇 동적 관리를 켜고 봇 강제 활성화를 꺼야 합니다. 저장 후 다시 확인하세요.");
        if(before==null||!before.Matches(expected))throw new IOException("확인한 뒤 배치가 바뀌었습니다. 현재 배치부터 다시 확인하세요.");
        if(before==desired)return before;
        var plan=BotPopulation.Read(rows,db.Query(BotPopulation.SelectPoints+" FOR UPDATE",100));
        var next=plan.Build(new BotBudget(desired.Dynamic,desired.Dynamic?desired.Target:desired.Sum,plan.Current.Duel,plan.Current.City));
        if(PendingBots.Stamp(Root)!=null)throw new IOException("예약된 배치가 있습니다.");
        InCommit=true;
        VerifySql();StageName("저장 전 지역별 원본을 백업합니다.");
        SaveBotRows(rows,before,desired);
        Work.Check();VerifySql();config.EnsureSame(Rt.WorldConf);
        StageName("지역 배치를 저장하고 실제 값을 대조합니다.");
        db.Exec(desired.WriteAfter(before));
        var written=db.Query(BotLayout.Select,100);
        if(BotLayout.Identify(written)!=desired)throw new IOException("요청한 지역 배치와 달라 변경을 취소했습니다.");
        Work.Check();config.EnsureSame(Rt.WorldConf);VerifySql();
        if(!next.Fields.SequenceEqual(written)||PendingBots.Stamp(Root)!=null)throw new IOException("저장 전에 배치 또는 예약이 바뀌었습니다.");
        ZoneCommitRequested=true;
        db.Commit();
        if(!db.Query(BotLayout.Select,100).SequenceEqual(written))throw new IOException("저장 후 지역 배치가 다릅니다.");
        var report=BotStore.Read(db,false);
        if(!report.Standard||report.Profile!=desired||report.Population==null||report.Population.Fingerprint!=next.Fingerprint)throw new IOException("저장 후 지역·진영 및 도시 설정을 다시 확인하세요.");
        VerifiedFields=report;ZoneVerified=true;
        return desired;
      }
    }finally{InCommit=false;EndDb();}
  }
}
