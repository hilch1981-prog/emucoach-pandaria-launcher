using System;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

sealed class BotField {
  internal int Zone,Map,Min,Max,Disabled,Lower,Upper,Forced;
  internal string Allowed{get{return Disabled==67?"얼라 전용":Disabled==469?"호드 전용":Disabled==0?"양 진영":"미확인";}}
  internal string Split(int count,int alliance){
    if(count<=0||alliance<0||alliance>100)return "—";
    if(Disabled==67)return count+" / 0";
    if(Disabled==469)return "0 / "+count;
    if(Disabled!=0)return "미확인";
    int a=(count*alliance+50)/100;
    return a+" / "+(count-a);
  }
  internal string Label{get{return Names.Area(Zone)+"   "+Min+(Max==Min?"":"~"+Max);}}
  internal bool AtField(Ent e){
    return e.InWorld&&e.Map==Map&&(e.Zone==Zone||Names.Root(e.Zone)==Zone);
  }
}
sealed class FieldReport {
  internal readonly List<BotField> Fields=new List<BotField>();
  internal BotLayout Profile;
  internal BotPopulation Population;
  internal string PopulationIssue;
  internal bool Standard;
  internal DateTime ReadAt=DateTime.Now;
  internal static FieldReport Read(List<string> meta,List<string> numbers,List<string> cities){
    var f=new FieldReport();
    f.Standard=BotLayout.FieldData(meta,cities);
    try{f.Profile=BotLayout.Identify(numbers);}catch(InvalidDataException){}
    if(meta==null||numbers==null||meta.Count==0||meta.Count!=numbers.Count)throw new IOException("지역별 배치 정보가 불완전합니다.");
    for(int i=0;i<meta.Count;i++){
      var m=meta[i].Split('\t').Select(int.Parse).ToArray();
      var n=numbers[i].Split('\t').Select(int.Parse).ToArray();
      if(m.Length!=6||n.Length!=6||n[0]!=m[0]||n[1]!=1||m[2]<1||m[3]<m[2]||n[2]<0||n[3]<n[2]||f.Fields.Any(z=>z.Zone==m[0]))
        throw new IOException("지역 번호와 레벨을 확인하세요.");
      f.Fields.Add(new BotField{Zone=m[0],Map=m[1],Min=m[2],Max=m[3],Disabled=m[4],Lower=n[2],Upper=n[3],Forced=n[4]});
    }
    return f;
  }
  internal static bool Fresh(Snap s,DateTime now){return s!=null&&s.Ok&&!s.Unverified&&!s.Checking&&!s.Off&&!s.Stale(now);}
  internal static string State(Snap s,DateTime now){
    if(s!=null&&s.Ok&&!s.Off&&!s.Checking&&s.Stale(now))return "조회 실패";
    return Roster.State(s);
  }
  internal static string Factions(Snap s,DateTime now,bool shortForm){
    if(!Fresh(s,now))return State(s,now);
    int a=0,h=0,u=0;
    foreach(var e in s.All)if(e.Bot){if(e.Team==469)a++;else if(e.Team==67)h++;else u++;}
    return (shortForm?"얼라 ":"얼라이언스 ")+a+"   호드 "+h+(u>0?(shortForm?"   ? ":"   미확인 ")+u:"");
  }
  internal static List<string[]> Rows(FieldReport report,Snap s,DateTime now,int map,bool playersOnly,int goal,int alliance){
    var fields=report==null?new List<BotField>():report.Fields;
    bool live=Fresh(s,now);
    var groups=live?s.All.Where(e=>e.InWorld&&e.Zone>0&&e.Map>=0).GroupBy(e=>new {e.Map,Zone=fields.Any(f=>f.Zone==e.Zone&&f.Map==e.Map)?e.Zone:Names.Root(e.Zone)})
      .ToDictionary(g=>g.Key,g=>g.ToArray()):null;
    var ids=fields.Select(f=>new{f.Map,f.Zone}).ToList();
    if(live)ids.AddRange(groups.Keys.Except(ids).ToArray());
    var rows=new List<string[]>();
    foreach(var id in ids.Where(x=>map<0||map==x.Map).OrderBy(x=>x.Map==870?0:1).ThenBy(x=>x.Map).ThenBy(x=>x.Zone)){
      var f=fields.FirstOrDefault(k=>k.Zone==id.Zone&&k.Map==id.Map);
      Ent[] group=null;
      if(live)groups.TryGetValue(id,out group);
      if(group==null)group=new Ent[0];
      var players=group.Where(x=>!x.Bot).ToArray();
      if(playersOnly&&players.Length==0)continue;
      var b=group.Where(x=>x.Bot).ToArray();
      bool fit=f!=null&&players.All(u=>u.Level>=f.Min&&u.Level<=f.Max);
      var levels=players.Select(u=>u.Level>0&&u.Level<=90?u.Level.ToString():"?").Distinct().Take(4).ToArray();
      rows.Add(new[]{Names.MapName(id.Map),f==null?Names.Area(id.Zone):f.Label,
        live?players.Length+(players.Length>0?"명 · Lv "+String.Join(",",levels.Take(3))+(levels.Length>3?"…":""):""):"—",
        live?b.Count(e=>e.Team==469).ToString():"—",live?b.Count(e=>e.Team==67).ToString():"—",
        live?b.Count(e=>e.Team!=469&&e.Team!=67).ToString():"—",
        f==null?"—":f.Allowed,f==null?"—":(f.Forced==1?"상시 ":f.Forced==0?"동적 ":"? ")+f.Lower+"~"+f.Upper,
        f==null||players.Length==0?"—":fit?f.Split(goal,alliance):"레벨 확인",
        !live?"—":b.Any(e=>e.Role==BotRole.Unknown)?"미확인":b.Count(e=>e.Role==BotRole.Field).ToString()});
    }
    return rows;
  }
}

// Refresh the anonymous comparison only. The launcher never teleports a
// player, modifies a live DB or schedules a restart to simulate a move.
sealed class FieldWatch {
  internal int Minutes=20;
  internal DateTime At;
  internal string Summary="유저 지역 비교 대기";
  string last;
  internal void Observe(Snap s,DateTime now,bool force){
    if(!FieldReport.Fresh(s,now)||!force&&At!=default(DateTime)&&now>=At&&(now-At).TotalMinutes<Minutes)return;
    var users=s.All.Where(e=>!e.Bot&&e.InWorld&&e.Zone>0&&e.Map>=0&&Roster.Continents.Contains(e.Map)).ToArray();
    var groups=users.GroupBy(e=>new{e.Map,Zone=Names.Root(e.Zone)}).OrderBy(g=>g.Key.Map).ThenBy(g=>g.Key.Zone).ToArray();
    string next=String.Join(",",groups.Select(g=>g.Key.Map+"/"+g.Key.Zone+"="+g.Count()));
    Summary=groups.Length==0?(s.Players==0?"접속 유저 없음":"필드 위치 미확인"):groups.Length+"개 유저 지역"+(last==null?"":last==next?" · 동일":" · 분포 변경");
    last=next;At=now;
  }
  internal void Clear(){At=default(DateTime);last=null;Summary="유저 지역 비교 대기";}
}
partial class Core {
  internal FieldReport QueryFields(bool maintenance){
    Work.Check();Snapshot.CheckInterrupted(Root);
    SafeFiles.NoLinks(Root,Path.Combine(Root,@"Database\_Server\mysql\data"));
    Rt=new ServerRuntime(Root);Rt.Poll();
    if(Rt.Issue!=null||maintenance&&Rt.Busy||!maintenance&&!Rt.Sql.Ready)throw new IOException("서버 상태가 바뀌었습니다. 배치를 다시 확인하세요.");
    try{
      ReadSelectedDatabase();
      if(maintenance)StartDb();else UseDb();
      Work.Check();VerifySql();
      using(var db=new LocalDatabase(Rt,maintenance)){
        db.Exec("START TRANSACTION READ ONLY");
        var result=BotStore.Read(db,false);
        db.Exec("ROLLBACK");db.Check();Work.Check();
        return result;
      }
    }finally{if(maintenance)EndDb();}
  }
}
partial class Main {
  internal readonly FieldWatch FieldMonitor=new FieldWatch();
  // Read a verified running DB only. Share one result between the log and
  // the page. Losing either process invalidates the session and its last read.
  Task<FieldReport> fieldRead;
  BotBudget sessionBudget;
  BotBudget OnlineBudget{get{return SameFieldSession()?sessionBudget:null;}}
  string BudgetMetric{
    get{
      var b=OnlineBudget;
      if(runtime.Problem!=null||runtime.Issue!=null)return "확인 불가";
      if(runtime.Info[3]=="꺼짐")return "꺼짐";
      if(b==null)return runtime.World.Off?"인원 조정":fieldRead!=null&&fieldRead.IsCompleted?"배치 미확인":"확인 중";
      return b.Follow?"지역당 "+b.Field:"배치 "+b.Total;
    }
  }
  int fieldPid,fieldDb;
  DateTime fieldSince,dbSince,nextFields;
  bool SameFieldSession(){
    return runtime.Issue==null&&runtime.Sql.Ready&&runtime.World.Ready&&fieldPid==runtime.World.Pid&&fieldSince==runtime.World.Since&&
      fieldDb==runtime.Sql.Pid&&dbSince==runtime.Sql.Since;
  }
  internal async Task<FieldReport> OnlineZones(bool refresh){
    if(!SameFieldSession()){
      fieldRead=null;ActiveLayout=null;sessionBudget=null;
      if(runtime.Issue!=null||!runtime.Sql.Ready||!runtime.World.Ready)throw new IOException("월드 서버의 실행 상태를 다시 확인하세요.");
      fieldPid=runtime.World.Pid;fieldSince=runtime.World.Since;fieldDb=runtime.Sql.Pid;dbSince=runtime.Sql.Since;
    }
    if(fieldRead==null||fieldRead.IsCompleted&&(refresh||DateTime.UtcNow>=nextFields)){
      nextFields=DateTime.UtcNow.AddMinutes(2);
      fieldRead=Task.Run(()=>new Core(new WorkReport()){Root=root}.QueryFields(false));
    }
    var reading=fieldRead;
    try{
      var report=await reading;
      if(IsDisposed||Disposing||fieldRead!=reading||!SameFieldSession())throw new IOException("조회 중 월드 또는 DB가 변경되었습니다.");
      ActiveLayout=report.Standard&&report.Profile!=null?report.Profile.Name:null;
      sessionBudget=report.Population==null?null:report.Population.Current;
      return report;
    }catch{
      if(fieldRead==reading){ActiveLayout=null;sessionBudget=null;nextFields=DateTime.UtcNow.AddMinutes(1);}
      throw;
    }
  }
  async void TrackFieldLayout(){
    if(!SameFieldSession()){
      if(fieldRead!=null||fieldPid!=0){fieldRead=null;fieldPid=0;ActiveLayout=null;sessionBudget=null;FieldMonitor.Clear();}
    }else if(fieldRead!=null&&(!fieldRead.IsCompleted||DateTime.UtcNow<nextFields))return;
    if(phase!=0||releaseWriting||runtime.Issue!=null||!runtime.Sql.Ready||!runtime.World.Ready)return;
    try{await OnlineZones(false);}catch{/* keep unknown, never block startup */}
  }
  internal Snap FieldSample{
    get{
      if(runtime.Issue!=null)return new Snap();
      if(runtime.World.Off)return new Snap{Off=true};
      return OnlineSample;
    }
  }
  string FactionText(bool compact){return FieldReport.Factions(FieldSample,DateTime.UtcNow,compact);}
  void DrawRegions(Graphics g,bool hot){
    const int y=667;
    PanelAt(g,1026,y,256,35,hot?Color.FromArgb(45,Sand):Color.FromArgb(20,201,207,206),hot?Sand:Color.FromArgb(41,201,207,206),12);
    Ui.Glyph(g,"map",X(1036),Y(y+9),S(17),hot?Ivory:Sand);
    LabelAt(g,"지역 배치",1061,y,77,35,14,Ivory,true);
    var text=FactionText(true);
    LabelAt(g,text,1131,y,132,35,text.Length>15?11.5f:13f,hot?Ui.Gold:Dim,true,End);
    LabelAt(g,"›",1266,y-1,14,35,15,hot?Ui.Gold:Dim,false,Center);
  }
}
