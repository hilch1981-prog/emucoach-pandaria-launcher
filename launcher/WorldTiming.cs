using System;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

// The 8.1 ONLINE line can precede the first world update by over a minute.
// Until that update answers, wait on one correlated command, not repeated
// writes. Retry only after completed, late or unmeasurable responses.
sealed class WorldWarmup {
  internal delegate string Probe(ServerRuntime rt,ref ConsoleMark row,out string[] rows);
  internal const int Limit=300000;
  readonly Probe read;
  internal WorldWarmup(Probe probe){read=probe;}
  ConsoleMark row;
  int attempts,waitLimit;
  long began=-1,requested,next;
  internal bool Waiting {get;private set;}
  internal bool TimedOut {get;private set;}
  internal bool Unverified {get;private set;}
  internal string Hint {get;private set;}
  bool complete;
  internal void Reset(){
    began=-1;next=requested=0;row=null;attempts=0;
    Waiting=TimedOut=Unverified=complete=false;Hint=null;
  }
  internal void Answered(){Reset();complete=true;}
  internal static string Read(ServerRuntime rt,ref ConsoleMark row,out string[] rows){
    rows=null;
    if(rt.Get("Console.Enable")!="1")return "월드 콘솔이 꺼져 있습니다.";
    using(var p=rt.World.WatchExit()){
      if(p==null||!rt.Ready||p.Id!=rt.World.Pid||rt.Issue!=null)return "월드 실행 상태 확인 불가";
      return Native.WorldReport(p.Id,ref row,out rows);
    }
  }
  internal bool Check(ServerRuntime rt,long now,bool established){
    if(complete)return true;
    if(began<0){began=now;waitLimit=established?10000:Limit;}
    long elapsed=Math.Max(0,now-began);
    if(elapsed>=waitLimit){
      Waiting=false;TimedOut=true;
      Hint=(waitLimit==Limit?"월드 첫 응답 확인 지연":"월드 응답 대기 10초 초과")+"\nF5 → 월드 지연 조회로 다시 확인하세요.";
      return false;
    }
    Waiting=true;
    Hint=waitLimit!=Limit?"실행 중인 월드의 응답을 확인합니다.":
      elapsed<10000?"월드의 첫 갱신을 확인하고 있습니다.":"월드 첫 응답 대기 중 · "+(elapsed/1000)+"초";
    if(now<next)return false;
    if(row==null){requested=now;attempts++;}
    string[] rows;
    var error=read(rt,ref row,out rows);
    if(error!=null){
      // Do not try to write around another operator's input or selection.
      // Preserve the explicit confirmation path for an inaccessible console.
      if(row!=null||attempts>1){
        Waiting=false;TimedOut=true;Hint=error+" F5에서 다시 확인하세요.";return false;
      }
      Hint=error;Unverified=complete=true;Waiting=false;return true;
    }
    if(rows==null)return false;
    int ticks;
    var text=WorldTiming.Parse(rows,out ticks);
    if(text!=null&&now-requested<10000){Answered();return true;}
    if(ticks<0){
      Waiting=false;TimedOut=true;
      Hint="월드 응답 형식 미확인 · F5 → 월드 지연 조회로 다시 확인하세요.";
      return false;
    }
    // No completed ticks yet, or this reply itself took 10 seconds or more.
    if(attempts>=3){
      Waiting=false;TimedOut=true;
      Hint="월드 갱신을 세 번 확인하지 못했습니다. F5 → 월드 지연 조회로 다시 확인하세요.";
      return false;
    }
    row=null;next=now+2000;
    Hint="월드 초기 처리 중 · 새 응답을 한 번 더 확인합니다.";
    return false;
  }
}

// F5 and explicit game starts request one fresh answer. Keep numeric
// data only, with an exact command echo and terminating prompt.
static class WorldTiming {
  const string Unsupported="응답 형식을 확인할 수 없습니다. 잠시 뒤 다시 조회하세요.";
  static readonly Regex Result=new Regex(
    @"^Diff:\s*(\d{1,8}) ms \(loop period\) \| World::Update cost:\s*(\d{1,8}(?:\.\d{1,4})?) ms last,\s*(\d{1,8}(?:\.\d{1,4})?) ms avg over (\d{1,8}) ticks$",
    RegexOptions.CultureInvariant);
  internal static string Parse(string[] lines){int ticks;return Parse(lines,out ticks);}
  internal static string Parse(string[] lines,out int ticks){
    ticks=-1;
    if(lines==null||lines.Length<3||lines.Length>35||
       (lines[0]!="EC> server info"&&lines[0]!="server info")||lines.Last()!="EC>")return null;
    Match one=null;
    for(int i=1;i<lines.Length-1;i++){
      if(lines[i].StartsWith("EC>",StringComparison.Ordinal)||lines[i]=="server info")return null;
      var m=Result.Match(lines[i]);
      // Narrow console windows wrap long high-latency measurements.
      if(!m.Success&&lines[i].Length>=63&&lines[i].StartsWith("Diff:",StringComparison.Ordinal)&&i+1<lines.Length-1){
        m=Result.Match(lines[i]+lines[i+1]);
        if(!m.Success)m=Result.Match(lines[i]+" "+lines[i+1]);
      }
      if(m.Success){if(one!=null)return null;one=m;}
    }
    if(one==null)return null;
    ticks=int.Parse(one.Groups[4].Value,CultureInfo.InvariantCulture);
    if(ticks==0)return null;
    return "월드 갱신 간격 "+one.Groups[1].Value+" ms    ·    최근 "+one.Groups[4].Value+
      "회 평균 처리 "+one.Groups[3].Value+" ms";
  }
  internal static Task<string> Query(ServerRuntime rt,Func<bool> allowed){
    return Query(rt,allowed,null,null);
  }
  internal static async Task<string> Query(ServerRuntime rt,Func<bool> allowed,PlayGate gate,Action answered){
    if(gate!=null&&!gate.BeginMeasurement())return gate.Hint??"월드 응답을 확인하고 있습니다.";
    try{return await QueryOne(rt,allowed,gate,answered);}
    finally{if(gate!=null)gate.EndMeasurement();}
  }
  static async Task<string> QueryOne(ServerRuntime rt,Func<bool> allowed,PlayGate gate,Action answered){
    // No status change for cancelled checks, unavailable consoles, foreign
    // input, or output that cannot be correlated to this exact command.
    if(!allowed())return "서버 작업이 끝난 후 조회하세요.";
    rt.Reload(true);rt.Poll();
    if(rt.ScanProblem!=null||rt.Conflict)return "서버 상태 확인 불가";
    if(rt.World.Off)return "월드 서버 꺼짐";
    if(!rt.World.Ready)return "월드 서버 준비 중";
    if(rt.Issue!=null||rt.WorldProblem!=null||rt.Get("Console.Enable")!="1")
      return "월드 실행 파일과 콘솔 설정을 확인하세요.";
    using(var p=rt.World.WatchExit()){
      if(p==null)return "실행 중인 월드를 확인할 수 없습니다.";
      int pid=p.Id;
      DateTime since=p.StartTime;
      if(!allowed()||rt.World.Pid!=pid||rt.World.Since!=since)return "월드 실행 상태가 변경되었습니다.";
      ConsoleMark line=null;
      string[] rows;
      string err=Native.WorldReport(p.Id,ref line,out rows);
      if(err!=null)return err;
      var elapsed=Stopwatch.StartNew();
      while(elapsed.Elapsed.TotalSeconds<10){
        await Task.Delay(250);
        if(!allowed()||p.HasExited||!rt.World.Ready||rt.World.Pid!=p.Id||rt.World.Since!=p.StartTime)
          return "서버 상태가 바뀌어 조회를 중단했습니다.";
        err=Native.WorldReport(p.Id,ref line,out rows);
        if(err!=null)return err;
        if(rows==null)continue;
        var text=Parse(rows);
        if(text==null)return Unsupported;
        if(gate!=null)gate.WorldAnswer(rt,pid,since,true);
        if(answered!=null)answered();
        return DateTime.Now.ToString("HH:mm:ss")+"    "+text;
      }
      if(allowed()&&!p.HasExited&&rt.World.Ready&&rt.World.Pid==pid&&rt.World.Since==since){
        if(gate!=null)gate.WorldAnswer(rt,pid,since,false);
        rt.Log("월드 응답 10초 초과  ·  PID "+pid+"  ·  월드 지연 재조회 필요");
      }
      return "10초 동안 월드 응답이 없습니다. 잠시 뒤 ‘월드 지연 조회’를 다시 누르세요.";
    }
  }
}

// Echoes on the last console row move upward when the scroll buffer is full.
// Correlate only to the command sent after this exact boundary. A repeated,
// missing or resized boundary cannot establish a current response.
sealed class ConsoleMark {
  internal const int Window=96;
  internal readonly int Width,Height,Row;
  readonly string[] prior;
  internal ConsoleMark(int width,int height,int row,string[] history){
    Width=width;Height=height;Row=row;prior=history;
  }
  internal static bool Idle(int x,string text){return (x==0&&text=="")||(x==4&&text=="EC>");}
  internal int Find(int first,string[] rows){
    int last=first+rows.Length-1;
    if(first<0||last<Row||last>=Height||first>Row-prior.Length)return -1;
    bool scroll=last==Height-1;
    if(scroll&&prior.Length<3)return -1;
    int index=-1;
    for(int i=Row-first;i>=(scroll?prior.Length:Row-first);i--){
      int j=0;
      while(j<prior.Length&&rows[i-prior.Length+j]==prior[j])j++;
      if(j<prior.Length)continue;
      if(index!=-1)return -1;
      index=i;
    }
    return index;
  }
}

static partial class Native {
  const string NoReading="월드 콘솔을 확인할 수 없습니다.";
  [StructLayout(LayoutKind.Sequential)]struct Cell { public short X,Y; }
  [StructLayout(LayoutKind.Sequential)]struct ScreenInfo {
    public Cell Size,Cursor;public ushort Attr;public short Left,Top,Right,Bottom;public Cell Max;
  }
  [DllImport("kernel32.dll")]static extern bool GetNumberOfConsoleInputEvents(IntPtr h,out uint count);
  [DllImport("kernel32.dll")]static extern bool GetConsoleScreenBufferInfo(IntPtr h,out ScreenInfo s);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool ReadConsoleOutputCharacterW(IntPtr h,[Out] char[] text,uint length,Cell first,out uint read);
  static string OutputRow(IntPtr handle,int width,int row){
    var data=new char[width];uint read;
    // Double-width Korean cells can return fewer UTF-16 characters than columns.
    return ReadConsoleOutputCharacterW(handle,data,(uint)width,new Cell{Y=(short)row},out read)&&read>0&&read<=width?
      new string(data,0,(int)read).TrimEnd(' ','\0'):null;
  }
  static ConsoleMark MarkConsole(IntPtr output,ScreenInfo s){
    int y=s.Cursor.Y;
    var prior=new string[Math.Min(y,4)];
    for(int i=0;i<prior.Length;i++){
      prior[i]=OutputRow(output,s.Size.X,y-prior.Length+i);
      if(prior[i]==null)return null;
    }
    return new ConsoleMark(s.Size.X,s.Size.Y,y,prior);
  }
  static bool TryReadConsole(IntPtr output,ScreenInfo s,ConsoleMark mark,out int first,out string[] lines){
    first=0;lines=null;
    int y=s.Cursor.Y;
    if(mark.Width!=s.Size.X||mark.Height!=s.Size.Y||y<mark.Row||y-mark.Row>ConsoleMark.Window)return false;
    first=Math.Max(0,mark.Row-(y==s.Size.Y-1?ConsoleMark.Window:4));
    var next=new string[y-first+1];
    for(int i=0;i<next.Length;i++){
      next[i]=OutputRow(output,s.Size.X,first+i);
      if(next[i]==null)return false;
    }
    ScreenInfo after;
    if(!GetConsoleScreenBufferInfo(output,out after)||after.Size.X!=s.Size.X||after.Size.Y!=s.Size.Y)return false;
    if(after.Cursor.Y==y&&after.Cursor.X==s.Cursor.X)lines=next;
    return true;
  }
  internal static string WorldReport(int pid,ref ConsoleMark row,out string[] lines){
    lines=null;
    lock(ConsoleLock){
      FreeConsole();
      if(!AttachConsole((uint)pid))return NoReading;
      try{
        if(!Dedicated(pid))return NoReading;
        ConsoleSelection selection;
        if(!GetConsoleSelectionInfo(out selection))return NoReading;
        if(SelectionActive(selection.Flags))return "월드 콘솔에서 Esc로 선택을 해제하세요.";
        var output=CreateFile("CONOUT$",0x80000000,3,IntPtr.Zero,3,0,IntPtr.Zero);
        if(output==new IntPtr(-1))return NoReading;
        try{
          ScreenInfo s;
          if(!GetConsoleScreenBufferInfo(output,out s)||s.Size.X<64||s.Size.X>1024||s.Cursor.Y<0||s.Cursor.Y>=s.Size.Y)return NoReading;
          int y=s.Cursor.Y;
          string last=OutputRow(output,s.Size.X,y);
          if(last==null)return NoReading;
          if(row==null){
            if(!ConsoleMark.Idle(s.Cursor.X,last))return "월드 콘솔의 입력을 마친 후 조회하세요.";
            var here=MarkConsole(output,s);
            ScreenInfo current;
            if(here==null||!GetConsoleScreenBufferInfo(output,out current)||current.Cursor.Y!=y||current.Cursor.X!=s.Cursor.X||
               current.Size.X!=s.Size.X||current.Size.Y!=s.Size.Y)return NoReading;
            bool selected;
            if(!WriteAttached("server info",true,out selected))return "콘솔이 사용 중입니다. 입력 또는 선택을 마친 뒤 다시 조회하세요.";
            row=here;return null;
          }
          if(last!="EC>")return null;
          int first;string[] next;
          if(!TryReadConsole(output,s,row,out first,out next))return NoReading;
          if(next==null||next.Last()!="EC>")return null;
          int index=row.Find(first,next);
          if(index<0||next.Length-index<3)return null;
          if(next.Length-index>35)return NoReading;
          lines=next.Skip(index).ToArray();return null;
        }finally{CloseHandle(output);}
      }finally{FreeConsole();}
    }
  }
}
