using System;
using System.Diagnostics;

// A successful WriteConsoleInput only queues keystrokes. On this 8.1 world the
// console command is saveall (save is a player command). Require its own echo
// and the exact localised response for string 15, in this process and buffer.
// Never log any console text, which may contain player or account information.
sealed class SaveReceipt {
  internal const int Timeout=30;
  internal readonly ConsoleMark Mark;
  readonly int pid;
  readonly DateTime born;
  internal bool Confirmed{get;private set;}
  internal SaveReceipt(int process,DateTime started,ConsoleMark mark){
    pid=process;born=started;Mark=mark;
  }
  internal bool Matches(int process,DateTime started){return process==pid&&started==born;}
  internal bool Ready(int seconds){return Confirmed&&seconds>=5;}
  internal bool Observe(int first,string[] rows){
    if(Confirmed)return true;
    int index=Mark.Find(first,rows);
    if(index<0||index+2>=rows.Length)return false;
    if(rows[index]!="saveall"&&rows[index]!="EC> saveall")return false;
    string reply=rows[index+1];
    return Confirmed=(reply=="모든 캐릭터를 저장했습니다."||reply=="All players saved.");
  }
}

static partial class Native {
  enum SaveAction { Begin, Collect, Shutdown }
  internal static string BeginSave(Process world,out SaveReceipt ticket){
    ticket=null;
    return SaveConsole(world,ref ticket,SaveAction.Begin);
  }
  internal static string CollectSave(Process world,SaveReceipt ticket){
    return SaveConsole(world,ref ticket,SaveAction.Collect);
  }
  internal static string ShutdownSaved(Process world,SaveReceipt ticket,int elapsed){
    if(ticket==null||!ticket.Ready(elapsed))return "저장 확인과 취소 대기가 끝나지 않았습니다.";
    return SaveConsole(world,ref ticket,SaveAction.Shutdown);
  }
  static string SaveConsole(Process world,ref SaveReceipt ticket,SaveAction action){
    const string unavailable="월드 콘솔을 확인할 수 없어 종료를 중단했습니다.";
    const string busy="월드 콘솔의 입력을 마치고 다시 종료해 주세요.";
    const string selected="월드 콘솔에서 선택 중입니다. Esc로 해제한 뒤 ‘서버 끄기’를 다시 누르세요.";
    lock(ConsoleLock){
      if(world==null||world.HasExited||action!=SaveAction.Begin&&(ticket==null||!ticket.Matches(world.Id,world.StartTime)))
        return "월드 프로세스가 바뀌어 종료를 중단했습니다.";
      FreeConsole();
      if(!AttachConsole((uint)world.Id))return unavailable;
      try{
        ConsoleSelection info;
        if(!Dedicated(world.Id)||world.HasExited||!GetConsoleSelectionInfo(out info))return unavailable;
        if(SelectionActive(info.Flags))return selected;
        var output=CreateFile("CONOUT$",0x80000000,3,IntPtr.Zero,3,0,IntPtr.Zero);
        if(output==new IntPtr(-1))return unavailable;
        try{
          ScreenInfo s;
          if(!GetConsoleScreenBufferInfo(output,out s)||s.Size.X<40||s.Size.X>1024||
             s.Cursor.Y<0||s.Cursor.Y>=s.Size.Y)return unavailable;
          int y=s.Cursor.Y;
          if(action==SaveAction.Collect){
            int first;string[] lines;
            if(!TryReadConsole(output,s,ticket.Mark,out first,out lines))return unavailable;
            if(lines!=null)ticket.Observe(first,lines);
            return null;
          }
          var current=OutputRow(output,s.Size.X,y);
          if(!ConsoleMark.Idle(s.Cursor.X,current))return busy;
          if(action==SaveAction.Begin){
            var here=MarkConsole(output,s);
            if(here==null)return unavailable;
            ticket=new SaveReceipt(world.Id,world.StartTime,here);
          }
          bool active;
          ScreenInfo now;
          if(!GetConsoleScreenBufferInfo(output,out now)||now.Cursor.Y!=y||now.Cursor.X!=s.Cursor.X||
             now.Size.X!=s.Size.X||now.Size.Y!=s.Size.Y||world.HasExited)return busy;
          if(!WriteAttached(action==SaveAction.Begin?"saveall":"server shutdown 5",true,out active))
            return active?selected:busy;
          return null;
        }finally{CloseHandle(output);}
      }finally{FreeConsole();}
    }
  }
}
