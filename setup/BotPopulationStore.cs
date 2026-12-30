using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Globalization;

// A confirmation applies to one observed DB snapshot. No SQL, executable
// content, character identifiers, paths or credentials in the request file.
sealed class PendingBots {
  readonly string before,after;
  internal readonly BotBudget Goal;
  const string Format="E81-bots-v1";
  internal PendingBots(BotPopulation from,BotPopulation to){
    before=from.Fingerprint;after=to.Fingerprint;Goal=to.Current;
  }
  PendingBots(string a,string b,BotBudget goal){before=a;after=b;Goal=goal;}
  internal string Encode(){
    string text=string.Join(" ",Format,before,after,Goal.Follow?"1":"0",
      Goal.Field.ToString(CultureInfo.InvariantCulture),Goal.Duel.ToString(CultureInfo.InvariantCulture),Goal.City.ToString(CultureInfo.InvariantCulture));
    return text+" "+WorldDocument.Hash(Encoding.ASCII.GetBytes(text));
  }
  internal static PendingBots Parse(string text){
    string[] a=(text??"").Split(' ');
    if(a.Length==8&&a[0]==Format&&a[1].Length==64&&a[2].Length==64&&
       (a[1]+a[2]).All(c=>"0123456789ABCDEF".Contains(c))){
      var request=new PendingBots(a[1],a[2],new BotBudget(a[3]=="1",BotBudget.Number(a[4]),BotBudget.Number(a[5]),BotBudget.Number(a[6])));
      if(request.Encode()==text)return request;
    }
    throw new InvalidDataException("예약한 봇 배치 파일을 확인하지 못했습니다. 봇 설정에서 예약을 취소하고 다시 저장하세요.");
  }
  internal BotPopulation Match(BotPopulation current){
    if(current.Fingerprint==after)return current;
    if(current.Fingerprint==before){
      var next=current.Build(Goal);
      if(next.Fingerprint==after)return next;
    }
    throw new IOException("미리보기 이후 배치가 달라져 덮어쓰지 않았습니다. 봇 설정에서 예약을 확인하고 다시 조회하세요.");
  }
  static string PathFor(string root){
    string path=SafeFiles.Under(root,@"KO_Patch\bot-counts.pending");
    SafeFiles.NoLinks(root,path);
    return path;
  }
  internal static string Stamp(string root){
    string path=PathFor(root);
    if(Directory.Exists(path))throw new IOException("봇 배치 예약 경로에 폴더가 있습니다.");
    if(!File.Exists(path))return null;
    var info=new FileInfo(path);
    if(info.Length>4096)return "oversize-"+info.Length+"-"+info.LastWriteTimeUtc.Ticks;
    return ServerFiles.Hash(path);
  }
  internal static PendingBots Read(string root){
    string stamp=Stamp(root);
    if(stamp==null)return null;
    using(var input=new FileStream(PathFor(root),FileMode.Open,FileAccess.Read,FileShare.Read)){
      if(input.Length>4096)throw new InvalidDataException("예약 파일 크기가 올바르지 않습니다. 봇 설정에서 예약을 취소하고 다시 저장하세요.");
      using(var reader=new StreamReader(input,Encoding.ASCII,false))return Parse(reader.ReadToEnd());
    }
  }
  internal static void Store(string root,PendingBots request){
    string path=PathFor(root);
    if(Stamp(root)!=null)throw new IOException("이미 예약된 봇 배치가 있습니다. 먼저 봇 설정에서 예약을 확인하세요.");
    SafeFiles.Space(root,4096);
    Directory.CreateDirectory(Path.GetDirectoryName(path));SafeFiles.NoLinks(root,path);
    // A second launcher cannot replace a reservation between preview and save.
    string temp=path+"."+Guid.NewGuid().ToString("N").Substring(0,10)+".tmp";
    try{
      SafeFiles.Atomic(temp,Encoding.ASCII.GetBytes(request.Encode()));
      File.Move(temp,path);
    }finally{if(File.Exists(temp))File.Delete(temp);}
    var saved=Read(root);
    if(saved==null||saved.Encode()!=request.Encode())throw new IOException("봇 배치 예약을 다시 확인하세요.");
  }
  internal static void Cancel(string root,string expected){
    if(expected==null||Stamp(root)!=expected)throw new IOException("예약이 변경되었습니다. 다시 확인하세요.");
    var snapshot=new Snapshot(root,null);
    snapshot.Note("봇 배치 예약 취소 전 파일을 보관합니다. 적용된 DB는 바뀌지 않습니다.");
    Retire(root,expected,snapshot.Where);
  }
  static void Retire(string root,string expected,string destination){
    if(expected==null||Stamp(root)!=expected)throw new IOException("예약 파일이 바뀌었습니다. 봇 설정에서 확인하세요.");
    var archive=SafeFiles.Under(destination,"bot-counts.request");
    SafeFiles.NoLinks(root,archive);
    File.Move(PathFor(root),archive);
  }
  internal static void BeforeWorld(ServerRuntime rt){
    string stamp=Stamp(rt.Root);
    if(stamp==null)return;
    var request=Read(rt.Root);
    if(request==null||Stamp(rt.Root)!=stamp)throw new IOException("시작 전 봇 배치 예약이 바뀌었습니다.");
    var doc=WorldDocument.Open(rt.WorldConf);
    BotStore.CheckConfig(rt,doc,request.Goal);
    var backup=new Snapshot(rt.Root,null);
    var verify=BotStore.Apply(rt,doc,request,backup,new WorkReport(),stamp);
    if(verify.Population==null||verify.Population.Fingerprint!=request.after)throw new IOException("봇 배치 적용 확인 실패");
    if(!backup.Used)backup.Note("이미 저장된 봇 배치를 시작 전에 다시 확인했습니다.");
    Retire(rt.Root,stamp,backup.Where);
    rt.Log("시작 전 봇 배치 확인   "+request.Goal.Summary+" · "+request.Goal.TotalLabel);
  }
}

static class BotStore {
  internal static void CheckConfig(ServerRuntime rt,WorldDocument doc,BotBudget goal){
    if(doc==null||rt.Issue!=null||!string.Equals(rt.Get("WorldDatabaseInfo").Split(';').Last(),"world",StringComparison.OrdinalIgnoreCase))
      throw new IOException("현재 8.1 월드 설정 및 DB 폴더를 확인하세요.");
    SafeFiles.NoLinks(rt.Root,rt.WorldConf);
    doc.EnsureSame(rt.WorldConf);
    ServerFiles.RequireBase(rt.Root,false);
    if(ServerFiles.CheckWorld(rt.Repack)!=null)throw new IOException("8.1 월드 실행 파일을 확인하세요.");
    if(goal.Follow&&!BotLayout.ReadyForDynamic(doc))throw new IOException("유저 위치 우선은 세부 설정에서 필드 봇과 동적 관리를 켜고 강제 활성화를 꺼야 합니다. 먼저 저장해 주세요.");
  }
  internal static FieldReport Read(LocalDatabase db,bool locked){
    string suffix=locked?" FOR UPDATE":"";
    var meta=db.Query(BotLayout.Fields+suffix,512);
    var fields=db.Query(BotLayout.Select+suffix,512);
    var cities=db.Query(BotLayout.Cities+suffix,32);
    var report=FieldReport.Read(meta,fields,cities);
    try{
      if(report.Standard){
        var points=db.Query(BotPopulation.SelectPoints+suffix,100);
        report.Population=BotPopulation.Read(fields,points);
      }else report.PopulationIssue="필드 또는 도시 자료가 8.1 기본 구조와 달라 저장을 제한합니다.";
    }catch(InvalidDataException x){report.PopulationIssue=x.Message;}
    if(locked&&report.Population==null)throw new InvalidDataException(report.PopulationIssue??"배치 검증 실패");
    return report;
  }
  static void BackupFile(Snapshot backup,string name,string header,List<string> data){
    var path=SafeFiles.Under(backup.Where,name);
    SafeFiles.NoLinks(backup.Root,path);
    byte[] bytes=Encoding.UTF8.GetBytes(header+"\n"+string.Join("\n",data)+"\n");
    SafeFiles.Atomic(path,bytes);
    if(!File.ReadAllBytes(path).SequenceEqual(bytes))throw new IOException("봇 인원 백업 검증 실패");
  }
  static void Archive(Snapshot backup,BotPopulation old,BotPopulation next){
    if(backup.Used)throw new IOException("봇 배치 백업 폴더가 이미 있습니다.");
    SafeFiles.Space(backup.Root,16384);
    BackupFile(backup,"playerbot_zone.tsv","zone_id\tzone_type_flags\tmin_player_amount\tmax_player_amount\tforce_enable\tstarter_rule",old.Fields);
    BackupFile(backup,"playerbot_zone_poi.tsv","zone_id\tid\ttype\tparam_1\tparam_2\tparam_4\tteam_disabled\tparam_3",old.Points);
    backup.Note("변경 전   "+old.Current.Summary+"\r\n변경 요청   "+next.Current.Summary+
      "\r\n원복은 봇 설정에서 변경 전 배치 방식과 세 인원을 입력한 뒤 저장하세요.\r\n필드 74곳과 도시·결투 지점 13개의 원본을 보관했습니다.");
  }
  static string Cases(string key,string column,string[][] rows,int id,int value){
    return column+"=CASE "+key+" "+string.Join(" ",rows.Select(a=>"WHEN "+a[id]+" THEN "+a[value]))+" ELSE "+column+" END";
  }
  static void Update(LocalDatabase db,BotPopulation from,BotPopulation to){
    // IDs are pinned in the metadata digest. Values are canonical unsigned
    // decimal strings rebuilt locally, never text received from the UI.
    var zones=to.Fields.Where((s,i)=>s!=from.Fields[i]).Select(s=>s.Split('\t')).ToArray();
    var points=to.Points.Where((s,i)=>s!=from.Points[i]).Select(s=>s.Split('\t')).ToArray();
    if(zones.Length!=0)db.Exec("UPDATE world.playerbot_zone SET "+Cases("zone_id","min_player_amount",zones,0,2)+","+
      Cases("zone_id","max_player_amount",zones,0,3)+","+Cases("zone_id","force_enable",zones,0,4)+
      " WHERE zone_type_flags=1 AND zone_id IN ("+string.Join(",",zones.Select(a=>a[0]))+")");
    if(points.Length!=0)db.Exec("UPDATE world.playerbot_zone_poi SET "+Cases("id","param_3",points,1,7)+
      " WHERE type IN (1,2) AND id IN ("+string.Join(",",points.Select(a=>a[1]))+")");
  }
  internal static FieldReport Apply(ServerRuntime rt,WorldDocument doc,PendingBots request,Snapshot archive,WorkReport work,string stamp){
    work.Check();Snapshot.CheckInterrupted(rt.Root);CheckConfig(rt,doc,request.Goal);
    SafeFiles.NoLinks(rt.Root,Path.Combine(rt.Db,@"mysql\data"));
    using(var db=new LocalDatabase(rt,true)){
      db.Exec("SET TRANSACTION ISOLATION LEVEL SERIALIZABLE; START TRANSACTION");
      var before=Read(db,true);var previous=before.Population;
      db.RequireTables("world","playerbot_zone","playerbot_zone_poi");
      var target=request.Match(previous);
      if(previous.Fingerprint==target.Fingerprint){db.Exec("ROLLBACK");return before;}
      work.Check();db.Check();doc.EnsureSame(rt.WorldConf);
      Archive(archive,previous,target);
      work.Send("필드·결투·대도시 인원을 함께 저장합니다.",-1);
      work.Check();db.Check();Update(db,previous,target);
      work.Send("저장 확정 전 두 표의 인원을 재검증합니다.",-1);
      work.Check();
      var after=Read(db,true);
      if(after.Population.Fingerprint!=target.Fingerprint)throw new IOException("요청한 봇 배치와 달라 저장을 취소했습니다.");
      doc.EnsureSame(rt.WorldConf);work.Check();
      if(PendingBots.Stamp(rt.Root)!=stamp)throw new IOException("확인 중 예약이 바뀌어 저장을 취소했습니다.");
      db.Commit();
      var persisted=Read(db,false);db.Check();
      if(persisted.Population==null||persisted.Population.Fingerprint!=target.Fingerprint)throw new IOException("DB 저장 후 봇 인원 확인이 필요합니다.");
      archive.Note("DB 저장 및 재조회 일치   "+target.Current.TotalLabel);
      return persisted;
    }
  }
}

partial class Core {
  internal bool BotReserved;
  internal FieldReport SaveBotBudget(WorldDocument doc,BotPopulation expected,BotBudget next,bool running){
    if(expected==null||next==null)throw new IOException("현재 배치를 먼저 확인하세요.");
    var target=expected.Build(next);
    if(target.Fingerprint==expected.Fingerprint)throw new IOException("현재 배치와 같습니다.");
    var request=new PendingBots(expected,target);
    Work.Check();Snapshot.CheckInterrupted(Root);
    Rt=new ServerRuntime(Root);Rt.Poll();
    BotStore.CheckConfig(Rt,doc,next);
    if(PendingBots.Stamp(Root)!=null)throw new IOException("예약이 있습니다. 인원 설정에서 취소하거나 적용 후 다시 시도하세요.");
    if(running){
      if(!Rt.World.Ready||!Rt.Sql.Ready)throw new IOException("월드 상태가 바뀌었습니다. 배치를 다시 확인하세요.");
      var current=QueryFields(false);
      if(current.Population==null||current.Population.Fingerprint!=expected.Fingerprint)throw new IOException("변경된 봇 인원을 다시 확인하세요.");
      Work.Check();Rt.Poll();doc.EnsureSame(Rt.WorldConf);
      if(!Rt.World.Ready||!Rt.Sql.Ready||Rt.Issue!=null)throw new IOException("월드 또는 DB 상태를 다시 확인하세요.");
      PendingBots.Store(Root,request);BotReserved=true;return current;
    }
    if(Rt.Busy)throw new IOException("서버 종료를 확인한 다음 배치를 다시 조회하세요.");
    SafeFiles.NoLinks(Root,Path.Combine(Rt.Db,@"mysql\data"));ReadSelectedDatabase();
    try{
      StartDb();Work.Check();VerifySql();
      Backup=new Snapshot(Root,null);
      VerifiedFields=BotStore.Apply(Rt,doc,request,Backup,Work,null);
      ZoneVerified=true;return VerifiedFields;
    }finally{EndDb();}
  }
}
