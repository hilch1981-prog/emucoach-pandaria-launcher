using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

enum Level { Checking, Unknown, Idle, Good, Medium, High }

sealed class Health {
  internal readonly LoadSample Data;
  internal Level Pc,Server,Memory;
  internal string Reason="",ServerReason="";
  internal Health(LoadSample data){Data=data;}
  internal static string Percent(double? v,bool pending=false){
    if(!v.HasValue)return pending?"확인 중":"확인 불가";
    if(v>0&&v<1)return "<1%";
    return v.Value.ToString("0.#")+"%";
  }
  internal static string Bytes(double? v){
    if(!v.HasValue||v<0)return "확인 불가";
    if(v==0)return "0 MiB";
    if(v<1048576)return "<1 MiB";
    return v>=1073741824?(v.Value/1073741824).ToString("0.##")+" GiB":(v.Value/1048576).ToString("0")+" MiB";
  }
  internal static Color Ink(Level level){
    return level==Level.High?Color.FromArgb(255,119,107):level==Level.Medium?Color.FromArgb(255,211,87):
      level==Level.Good?Ui.Teal:Ui.Quiet;
  }
  internal static string Label(Level level){
    return level==Level.Good?"양호":level==Level.Medium?"보통":level==Level.High?"과부하":
      level==Level.Idle?"대기":level==Level.Unknown?"확인 불가":"확인 중";
  }
  internal Level Overall {
    get{
      if(Server==Level.High||Pc==Level.High)return Level.High;
      if(Server==Level.Medium||Pc==Level.Medium)return Level.Medium;
      if(Pc==Level.Unknown||Server==Level.Unknown)return Level.Unknown;
      if(Pc==Level.Checking||Server==Level.Checking)return Level.Checking;
      return Pc;
    }
  }
  internal Level Bot {get{return Server==Level.Idle?Level.Idle:Overall;}}
  internal string Headline {
    get{
      if(Server==Level.High)return "서버 과부하";
      if(Pc==Level.High)return "PC 과부하";
      if(Overall==Level.Medium)return Server==Level.Medium?"서버 부하 보통":"PC 부하 보통";
      if(Overall==Level.Unknown)return "일부 부하 측정 불가";
      if(Overall==Level.Checking)return "현재 부하 확인 중";
      if(Server==Level.Idle)return "PC 상태 양호";
      if(Data.Model==ModelState.MemoryError||Data.Model==ModelState.VideoMemoryError||Data.Model==ModelState.Error)return "현재 부하 양호 · AI 확인 필요";
      return "현재 구동이 원활합니다";
    }
  }
  internal string Evidence {
    get{
      if(Server==Level.High||Server==Level.Medium&&Pc!=Level.High)return ServerReason;
      if(Reason.Length>0)return Reason;
      if(Server==Level.Idle)return "월드 서버 꺼짐  ·  PC 사용률만 측정";
      if(Server==Level.Unknown)return "월드 서버 사용률 확인 불가";
      return "월드 CPU "+Percent(Data.WorldCpu,Data.WorldPending)+"   ·   월드 RAM "+Percent(Data.WorldRam,Data.WorldPending);
    }
  }
  internal Level AI {
    get {
      switch(Data.Model){
        case ModelState.Off:case ModelState.Stopped:return Level.Idle;
        case ModelState.VideoMemoryError:case ModelState.MemoryError:case ModelState.Error:return Level.High;
        case ModelState.Changed:return Level.Medium;
        case ModelState.Checking:return Level.Checking;
        default:
          if(Memory==Level.High||Memory==Level.Medium)return Memory;
          if(Data.Model!=ModelState.Loaded)return Level.Unknown;
          return Memory;
      }
    }
  }
  internal string ModelLine {
    get{
      switch(Data.Model){
        case ModelState.Off:return "로컬 AI 꺼짐";
        case ModelState.Stopped:return "로컬 AI 대기  ·  서버 꺼짐";
        case ModelState.VideoMemoryError:return "로컬 AI 로드 실패 · VRAM 부족";
        case ModelState.MemoryError:return "로컬 AI 로드 실패 · 메모리 부족";
        case ModelState.Error:return "로컬 AI 로드 실패 · 로그 확인";
        case ModelState.Changed:return "로컬 AI 변경 · 재시작 후 확인";
        case ModelState.Checking:return "로컬 AI 확인 중";
        default:
          string status=Data.Model==ModelState.Loaded?"로컬 AI 로드 완료":"로컬 AI 확인 불가";
          if(Memory==Level.High)return status+" · VRAM 여유 부족";
          if(Memory==Level.Medium)return status+" · VRAM 주의";
          return status;
      }
    }
  }
}

sealed class LoadHistory {
  // Per-resource intervals. A CPU spike cannot continue a later GPU spike.
  sealed class Window {
    double? start,warn,hot;
    internal Level Read(double now,double? value,int middle,int high,bool reset,bool pending){
      if(reset||!value.HasValue)start=warn=hot=null;
      if(!value.HasValue)return pending?Level.Checking:Level.Unknown;
      if(!start.HasValue)start=now;
      if(value>=middle)warn=warn??now;else warn=null;
      if(value>=high)hot=hot??now;else hot=null;
      if(hot.HasValue&&now-hot.Value>=30)return Level.High;
      if(warn.HasValue&&now-warn.Value>=15)return Level.Medium;
      return warn.HasValue||now-start.Value<10?Level.Checking:Level.Good;
    }
  }
  readonly Window[] windows=Enumerable.Range(0,6).Select(i=>new Window()).ToArray();
  static readonly int[] middle={70,75,75,75,45,35},high={90,90,95,90,70,50};
  static readonly string[] labels={"CPU","시스템 RAM","GPU","VRAM","월드 CPU","월드 RAM"};
  LiveWorld world;
  string adapter;
  double? last;
  static Level Combine(Level[] levels,int offset,int n,out int key){
    foreach(Level rank in new[]{Level.High,Level.Medium,Level.Unknown,Level.Checking})
      for(int i=offset;i<offset+n;i++)if(levels[i]==rank){key=i;return rank;}
    key=-1;return Level.Good;
  }
  internal Health Add(LoadSample s){
    var h=new Health(s);
    bool reset=!last.HasValue||s.At<=last.Value||s.At-last.Value>7;
    bool switched=s.World==null||!s.World.Same(world);
    var measures=new[]{s.Cpu,s.Ram,s.Gpu,s.Vram,s.WorldCpu,s.WorldRam};
    var levels=new Level[6];
    for(int i=0;i<6;i++){
      double? value=measures[i];
      if(value<0||value>100||value.HasValue&&double.IsNaN(value.Value))value=null;
      // A large working set alone is not evidence of pressure. It must
      // coincide with sustained physical RAM use at the same alert tier.
      if(i==5&&value.HasValue){
        if(!s.Ram.HasValue)value=null;
        else if(s.Ram<middle[1])value=0;
        else if(s.Ram<high[1])value=Math.Min(value.Value,high[5]-1);
      }
      levels[i]=windows[i].Read(s.At,value,middle[i],high[i],
        reset||i>=4&&switched||(i==2||i==3)&&adapter!=s.Luid,
        i==0?s.CpuPending:i==2?s.GpuPending:i>=4&&s.WorldPending);
    }
    int pc,server;
    h.Pc=Combine(levels,0,4,out pc);
    h.Server=Combine(levels,4,2,out server);
    h.Memory=levels[3];
    if(s.World!=null&&s.World.Stopped)h.Server=Level.Idle;
    else if(s.World!=null&&s.World.Starting)h.Server=Level.Checking;
    else if(s.World==null||s.World.Pid<=0)h.Server=Level.Unknown;
    if(pc>=0)h.Reason=Reason(levels[pc],pc,measures[pc]);
    if(server>=0)h.ServerReason=Reason(levels[server],server,measures[server]);
    last=s.At;adapter=s.Luid;world=s.World;
    return h;
  }
  static string Reason(Level rank,int i,double? value){
    if(rank==Level.Unknown)return labels[i]+" 사용률 확인 불가";
    if(rank==Level.Checking)return value.HasValue&&value>=middle[i]?labels[i]+" 상승  ·  지속 시간 확인 중":"사용률을 측정하고 있습니다.";
    string tier=rank==Level.High?"30초 이상":"15초 이상";
    return labels[i]+" "+Health.Percent(value)+(i==5?" · 시스템 RAM도 높음":"")+"   ·   "+tier+" 지속";
  }
}
