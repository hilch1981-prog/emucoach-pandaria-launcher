using System;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

// Only the operator's "월드 지연 조회" requests a read-only server info.
// No polling command is sent in the background. Only numeric fields from
// a newly echoed command and a completed answer are retained.
static class WorldTiming {
  const string Unsupported="응답 형식을 확인할 수 없습니다. 잠시 뒤 다시 조회하세요.";
  static readonly Regex Result=new Regex(
    @"^Diff:\s*(\d{1,8}) ms \(loop period\) \| World::Update cost:\s*(\d{1,8}(?:\.\d{1,4})?) ms last,\s*(\d{1,8}(?:\.\d{1,4})?) ms avg over (\d{1,8}) ticks$",
    RegexOptions.CultureInvariant);
  internal static string Parse(string[] lines){
    if(lines==null||lines.Length<3||lines.Length>35||
       (lines[0]!="EC> server info"&&lines[0]!="server info")||lines.Last()!="EC>")return null;
    Match one=null;
    for(int i=1;i<lines.Length-1;i++){
      if(lines[i].StartsWith("EC>",StringComparison.Ordinal)||lines[i]=="server info")return null;
      var m=Result.Match(lines[i]);
      if(m.Success){if(one!=null)return null;one=m;}
    }
    if(one==null||int.Parse(one.Groups[4].Value,CultureInfo.InvariantCulture)==0)return null;
    return "월드 갱신 간격 "+one.Groups[1].Value+" ms    ·    최근 "+one.Groups[4].Value+
      "회 평균 처리 "+one.Groups[3].Value+" ms";
  }
  internal static async Task<string> Query(ServerRuntime rt,Func<bool> allowed){
    if(!allowed())return "서버 작업이 끝난 후 조회하세요.";
    rt.Reload(true);rt.Poll();
    if(rt.ScanProblem!=null||rt.Conflict)return "서버 상태 확인 불가";
    if(rt.World.Off)return "월드 서버 꺼짐";
    if(!rt.World.Ready)return "월드 서버 준비 중";
    if(rt.Issue!=null||rt.WorldProblem!=null||rt.Get("Console.Enable")!="1")
      return "월드 실행 파일과 콘솔 설정을 확인하세요.";
    using(var p=rt.World.WatchExit()){
      if(p==null)return "실행 중인 월드를 확인할 수 없습니다.";
      int line=-1;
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
        return text==null?Unsupported:DateTime.Now.ToString("HH:mm:ss")+"    "+text;
      }
      return "월드 응답을 10초 안에 확인하지 못했습니다. 서버 로그를 확인하세요.";
    }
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
  internal static string WorldReport(int pid,ref int row,out string[] lines){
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
          if(!GetConsoleScreenBufferInfo(output,out s)||s.Size.X<96||s.Size.X>1024||s.Cursor.Y<0)return NoReading;
          int y=s.Cursor.Y;
          string last=OutputRow(output,s.Size.X,y);
          if(last==null)return NoReading;
          if(row<0){
            if(!(s.Cursor.X==0&&last==""||s.Cursor.X==4&&last=="EC>"))
              return "월드 콘솔의 입력을 마친 후 조회하세요.";
            row=y;
            bool selected;
            return WriteAttached("server info",true,out selected)?null:"콘솔이 사용 중입니다. 입력 또는 선택을 마친 뒤 다시 조회하세요.";
          }
          if(y<row||y-row>=35)return NoReading;
          if(y-row<2||last!="EC>")return null;
          var next=new string[y-row+1];
          for(int j=row;j<y;j++){
            next[j-row]=OutputRow(output,s.Size.X,j);
            if(next[j-row]==null)return NoReading;
          }
          next[next.Length-1]=last;lines=next;return null;
        }finally{CloseHandle(output);}
      }finally{FreeConsole();}
    }
  }
}
