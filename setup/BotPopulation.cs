using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Globalization;

// World 8.1 fills field maxima and the city / duel points separately.
// PlayerbotAmount enables this loop; it is not the combined player limit.
sealed class BotBudget {
  internal readonly bool Follow;
  internal readonly int Field,Duel,City;
  internal int Total{get{return Field+Duel+City;}}
  internal BotBudget(bool follow,int field,int duel,int city){
    if(field<0||duel<0||city<0||field>1000||duel>1000||city>1000||field+duel+city>1000)
      throw new InvalidDataException("세 항목의 합계는 0~1,000명으로 입력하세요. 유저 위치 우선은 한 필드와 모든 결투 지점 기준입니다.");
    Follow=follow;Field=field;Duel=duel;City=city;
  }
  internal bool Same(BotBudget b){return b!=null&&Field==b.Field&&Duel==b.Duel&&City==b.City&&Follow==b.Follow;}
  internal string Summary{get{return (Follow?"유저 위치 우선  ·  필드당 ":"전체 분산  ·  필드 ")+Field+"명   결투 "+Duel+"명   대도시 "+City+"명";}}
  internal string TotalLabel{get{return Follow?"입력 합계  "+Total+"명  ·  필드는 지역당, 결투는 모든 지점 기준":"배치 합계  "+Total+"명";}}
  internal static int Number(string s){
    int n;
    if(s==null||s.Length>6||!int.TryParse(s,NumberStyles.None,CultureInfo.InvariantCulture,out n)||n>1000)
      throw new InvalidDataException("인원은 0~1,000 사이의 정수로 입력하세요.");
    return n;
  }
  static string Digest(IEnumerable<string> rows){return WorldDocument.Hash(Encoding.UTF8.GetBytes(string.Join("\n",rows)+"\n"));}
  // Each prefix gets its rounded share. Telescoping differences conserve
  // the exact total even for odd numbers, sparse fields and zero.
  internal static int[] Shares(int total,int[] weights){
    if(total<0||total>1000||weights==null||weights.Length==0||weights.Any(x=>x<0||x>1000))
      throw new InvalidDataException("인원 배분 기준을 확인하세요.");
    long sum=weights.Sum(v=>(long)v);
    if(sum==0&&total>0)throw new InvalidDataException("배치할 지점이 없습니다.");
    long part=0;int last=0;
    var values=new int[weights.Length];
    for(int i=0;i<values.Length&&sum!=0;i++){
      part+=weights[i]*(long)total;
      int next=(int)((part+sum/2)/sum);
      values[i]=next-last;last=next;
    }
    return values;
  }
  static string[][] FieldKeys(List<string> rows){
    if(rows==null||rows.Count!=74)return null;
    var data=rows.Select(s=>s.Split('\t')).ToArray();
    if(data.Any(a=>a.Length!=6)||Digest(data.Select(a=>a[0]+"\t"+a[1]+"\t"+a[5]))!=
        "87BC2C010C5ADAA14ADEC132FD82FBC653AB36807088DC5A6A4B74F2CEF673A1")return null;
    return data;
  }
  internal List<string> FieldRows(List<string> previous){
    var keys=FieldKeys(previous);
    if(keys==null)throw new InvalidDataException("8.1 필드 74곳의 번호와 시작 지역을 확인하세요.");
    var weights=keys.Select(a=>a[5]=="1"?6:4).ToArray();
    // Preserve one slot per field when the budget permits it.
    var split=Follow?Enumerable.Repeat(Field,74).ToArray():
      Field<74?Shares(Field,Enumerable.Repeat(1,74).ToArray()):
      Field>=155?Shares(Field,weights):
      Shares(Field-74,weights).Select(x=>x+1).ToArray();
    var rows=new List<string>();
    for(int i=0;i<74;i++){
      int n=split[i];
      int lower=Follow&&(n==6||n==12||n==18)?n*2/3:!Follow&&n==6?4:(n+1)/2;
      rows.Add(string.Join("\t",keys[i][0],"1",lower.ToString(CultureInfo.InvariantCulture),
        n.ToString(CultureInfo.InvariantCulture),Follow?"0":"1",keys[i][5]));
    }
    return rows;
  }
  internal static bool TryFields(List<string> rows,out bool follow,out int goal){
    follow=false;goal=0;
    var data=FieldKeys(rows);
    if(data==null)return false;
    try{
      follow=data[0][4]=="0";
      goal=follow?Number(data[0][3]):data.Sum(a=>Number(a[3]));
      return new BotBudget(follow,goal,0,0).FieldRows(rows).SequenceEqual(rows);
    }catch(InvalidDataException){return false;}
  }
}

// The server also has supply, travel and combat POIs. Only the 13 verified
// city and dueling points have this one-faction count interpretation.
sealed class BotPopulation {
  internal const string SelectPoints="SELECT zone_id,id,type,param_1,param_2,param_4,team_disabled,param_3 FROM world.playerbot_zone_poi WHERE type IN (1,2) ORDER BY zone_id,id";
  internal readonly List<string> Fields,Points;
  internal readonly string Fingerprint;
  internal readonly BotBudget Current;
  static readonly int[] weights={25,25,10,5,15,5,5,5,5,5,5,10,10};
  BotPopulation(List<string> fields,List<string> points,BotBudget current){
    Fields=fields.ToList();Points=points.ToList();Current=current;
    Fingerprint=Hash(Fields.Concat(Points));
  }
  static string Hash(IEnumerable<string> lines){return WorldDocument.Hash(Encoding.UTF8.GetBytes(string.Join("\n",lines)+"\n"));}
  static List<string> Allocate(List<string> original,BotBudget target){
    var next=original.ToList();
    foreach(int type in new[]{1,2}){
      int[] group=Enumerable.Range(0,original.Count).Where(i=>original[i].Split('\t')[2]==type.ToString()).ToArray();
      int[] seats=BotBudget.Shares(type==1?target.City:target.Duel,group.Select(i=>weights[i]).ToArray());
      for(int i=0;i<group.Length;i++){
        var line=original[group[i]];
        next[group[i]]=line.Substring(0,line.LastIndexOf('\t')+1)+seats[i].ToString(CultureInfo.InvariantCulture);
      }
    }
    return next;
  }
  internal static BotPopulation Read(List<string> fields,List<string> points){
    bool near;int goal;
    if(!BotBudget.TryFields(fields,out near,out goal))
      throw new InvalidDataException("필드 74곳이 알려진 배치와 다릅니다. 직접 수정한 행은 그대로 둡니다.");
    if(points==null||points.Count!=13||points.Any(l=>l.Split('\t').Length!=8)||
       Hash(points.Select(l=>l.Substring(0,l.LastIndexOf('\t'))))!="56E2C308EBE98C59D91ED16D2636BFE36E0BF91D47F5E55F3A562ADC352459A6")
      throw new InvalidDataException("8.1 결투·도시 지점과 진영 제한을 확인할 수 없습니다. 원본을 유지합니다.");
    var data=points.Select(l=>l.Split('\t')).ToArray();
    var budget=new BotBudget(near,goal,data.Where(a=>a[2]=="2").Sum(a=>BotBudget.Number(a[7])),data.Where(a=>a[2]=="1").Sum(a=>BotBudget.Number(a[7])));
    if(!Allocate(points,budget).SequenceEqual(points))throw new InvalidDataException("결투·도시 지점별 인원을 직접 수정한 기록이 있어 자동 변경을 보류합니다.");
    return new BotPopulation(fields,points,budget);
  }
  internal BotPopulation Build(BotBudget goal){
    if(goal==null)throw new InvalidDataException("배치 인원을 입력하세요.");
    var result=Read(goal.FieldRows(Fields),Allocate(Points,goal));
    if(!result.Current.Same(goal))throw new InvalidDataException("인원 합계를 확인할 수 없습니다.");
    return result;
  }
  internal sealed class Location {
    internal readonly int[] Ids;
    internal readonly int Field,Duel,City;
    internal int Zones{get{return Ids.Length;}}
    internal int Expected{get{return Field+Duel+City;}}
    internal string Areas{get{return string.Join(", ",Ids.Take(3).Select(Names.Area))+(Zones>3?" 외":"");}}
    internal string Summary{get{return "필드 "+Field+" + 결투 "+Duel+" + 대도시 "+City;}}
    internal bool SameAreas(Location b){return b!=null&&Ids.SequenceEqual(b.Ids);}
    internal Location(IEnumerable<int> fields,BotBudget current,List<string> points){
      Ids=fields.OrderBy(x=>x).ToArray();
      Field=current.Field*(current.Follow?Zones:1);City=current.City;
      Duel=current.Follow?points.Select(l=>l.Split('\t')).Where(a=>a[2]=="2"&&Ids.Contains(int.Parse(a[0],CultureInfo.InvariantCulture))).Sum(a=>BotBudget.Number(a[7])):current.Duel;
    }
  }
  internal Location Active(FieldReport db,Snap s,DateTime now){
    if(!FieldReport.Fresh(s,now)||db==null||!db.Standard)return null;
    var actual=new HashSet<int>();
    foreach(var player in s.All.Where(e=>!e.Bot)){
      if(!player.InWorld||player.Zone<=0||player.Map<0)return null;
      int parent=Names.Root(player.Zone);
      var field=db.Fields.FirstOrDefault(f=>f.Map==player.Map&&f.Zone==player.Zone)
        ??db.Fields.FirstOrDefault(f=>f.Map==player.Map&&f.Zone==parent);
      if(field!=null){actual.Add(field.Zone);continue;}
      // A transition may expose a new map with an old zone. Hold the
      // projection until both agree. Known cities and instances add no field.
      if(!Names.Map.ContainsKey(player.Map)||!Names.HasArea(player.Zone)||
         Roster.Continents.Contains(player.Map)&&db.Fields.Any(f=>f.Zone==player.Zone||f.Zone==parent))
        return null;
    }
    return new Location(actual,Current,Points);
  }
  internal Location Recount(Location observed){
    return observed==null?null:new Location(observed.Ids,Current,Points);
  }
}

sealed class BotLive {
  internal int Field,Duel,City,Other,Unknown;
  internal int Total{get{return Field+Duel+City+Other+Unknown;}}
  internal static BotLive From(Snap snapshot,DateTime now){
    if(!FieldReport.Fresh(snapshot,now))return null;
    var live=new BotLive();
    foreach(var e in snapshot.All.Where(x=>x.Bot)){
      switch(e.Role){
        case BotRole.Field:live.Field++;break;
        case BotRole.Duel:live.Duel++;break;
        case BotRole.City:live.City++;break;
        case BotRole.Other:live.Other++;break;
        default:live.Unknown++;break;
      }
    }
    return live;
  }
  internal string Text{
    get{
      string details=Unknown==Total&&Total!=0?"역할 확인 불가":
        "필드 "+Field+"   결투 "+Duel+"   대도시 "+City+"   기타 "+Other+(Unknown!=0?"   미확인 "+Unknown:"");
      return "실제 접속 "+Total+"명   ·   "+details;
    }
  }
}

// Explicit policy, not a server cap. Reserve the observed transient roles
// (e.g. dungeon group) before distributing a PC tier's combined budget.
static class BotAdvisor {
  internal static BotBudget Pick(BotBudget current,int goal,BotLive measured,int fields){
    if(current==null||current.Total==0||goal<=0||goal>1000||fields<0||fields>74||measured!=null&&measured.Unknown!=0)return null;
    int remaining=goal-(measured==null?0:measured.Other);
    if(remaining<=0)return null;
    int[] group=BotBudget.Shares(remaining,new[]{current.Field==0?0:7,current.Duel==0?0:2,current.City==0?0:1});
    if(current.Follow&&current.Field!=0){
      group[0]/=Math.Max(1,fields);
      if(group[0]==0)return null;
    }
    if((current.City>0&&group[2]==0)||(current.Duel>0&&group[1]==0)||(current.Field>0&&group[0]==0))return null;
    return new BotBudget(current.Follow,group[0],group[1],group[2]);
  }
  internal static string Explain(BotPopulation current,BotBudget goal,BotLive measured,bool active,bool on){
    var text=new StringBuilder();
    text.AppendLine("현재   "+current.Current.Summary).AppendLine("변경   "+goal.Summary);
    text.AppendLine(goal.TotalLabel);
    text.AppendLine(measured==null?"실제 접속 수는 확인 후 표시합니다.":measured.Text);
    if(goal.Follow){
      text.AppendLine("필드 74곳의 상시 배치를 풀고 유저가 있는 각 필드에 최대 "+goal.Field+"명씩 배치합니다. 같은 필드의 유저는 한 번만 셉니다.");
      text.AppendLine("여러 필드가 활성화되면 그만큼 늘어납니다. 결투 봇은 해당 결투 지역이 활성화될 때만 배치됩니다.");
    }else text.AppendLine("필드 "+goal.Field+"명을 74곳에 나눕니다. 결투 7개 지점과 대도시 6개 지점은 별도 배치합니다.");
    text.AppendLine("레벨·진영 조건은 유지합니다. 대기열, 이동, 필드 활성화에 따라 실제 총원은 달라집니다.");
    if(!on)text.AppendLine("월드의 봇 기능은 꺼져 있습니다. 배치를 저장해도 봇을 켜지 않습니다.");
    text.AppendLine(active?"서버를 끄지 않습니다. 다음에 런처로 월드를 켜기 직전에 원본 백업, 저장, 재검증을 진행합니다.":
      "이 서버의 DB만 잠시 켜고 두 표를 백업한 뒤 변경 결과를 확인합니다. 다음 월드 시작 시 적용됩니다.");
    return text.ToString();
  }
}
