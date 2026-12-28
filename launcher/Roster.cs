using System;
using System.Collections.Generic;
using System.Linq;

// A world snapshot contains map IDs, not instance IDs. Totals never infer
// a running dungeon from a saved instance, a map tile or an offline character.
static class Roster {
  internal static readonly int[] Continents={870,0,1,530,571};
  internal static string Faction(Ent e){
    return e.Team==469?"얼라이언스":e.Team==67?"호드":"진영 확인 불가";
  }
  internal static string Place(Ent e){
    if(!e.InWorld)return "위치 확인 중";
    string map=e.Map<0?"지도 확인 불가":Names.MapName(e.Map);
    int zone=Names.Root(e.Zone);
    string name=zone>0?Names.Area(zone):"지역 확인 불가";
    return map==name?map:map+"  ·  "+name;
  }
  internal static bool Matches(Ent e,string q){
    return q==""||(!string.IsNullOrEmpty(e.Name)&&e.Name.IndexOf(q,StringComparison.CurrentCultureIgnoreCase)>=0)||
      Place(e).IndexOf(q,StringComparison.CurrentCultureIgnoreCase)>=0||Faction(e).Contains(q)||(e.Bot?"봇":"유저").Contains(q);
  }
  internal static string State(Snap s){
    if(s==null||s.Checking)return "접속 확인 중";
    if(s.Off)return "서버 꺼짐";
    return s.Ok?"":"조회 실패";
  }
  internal static string Total(IEnumerable<Ent> people){
    int users=0,bots=0;
    foreach(var p in people)if(p.Bot)bots++;else users++;
    return "유저 "+users+"명   ·   봇 "+bots+"명";
  }
  internal static string Heading(Snap s){
    return s!=null&&s.Ok?Total(s.All):State(s);
  }
  internal static List<Row> Groups(Snap s,bool others){
    var rows=new List<Row>();
    if(s==null||!s.Ok){
      rows.Add(new Row{Head=true,A=State(s),B="실시간 집계 대기"});
      return rows;
    }
    var placed=s.All.Where(e=>e.InWorld&&e.Map>=0);
    if(!others){
      foreach(int id in Continents){
        var group=placed.Where(e=>e.Map==id);
        rows.Add(new Row{A=Names.MapName(id),B=Total(group),Tag=id,Dot=group.Any(x=>!x.Bot)?Pal.Gold:Pal.Jade});
      }
      rows.Add(new Row{Head=true,A="다른 지도",B="던전 · 전장 · 기타"});
    }
    var extra=placed.Where(e=>!Continents.Contains(e.Map)).GroupBy(e=>e.Map)
      .OrderByDescending(g=>g.Count(e=>!e.Bot)).ThenByDescending(g=>g.Count()).ThenBy(g=>g.Key);
    foreach(var group in extra)
      rows.Add(new Row{A=Names.MapName(group.Key)+"  ·  #"+group.Key,B=Total(group),Tag=group.Key,Dot=group.Any(x=>!x.Bot)?Pal.Gold:Pal.Jade});
    int unknown=s.All.Count(e=>!e.InWorld||e.Map<0);
    if(!extra.Any())rows.Add(new Row{Head=true,A="다른 지도에서 확인된 인원",B="유저 0명   ·   봇 0명"});
    if(unknown!=0)rows.Add(new Row{Head=true,A="위치 확인 중  ·  맵 합계 제외",B=Total(s.All.Where(e=>!e.InWorld||e.Map<0))});
    return rows;
  }
}
