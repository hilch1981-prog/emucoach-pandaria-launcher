using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;

// A listening socket is enough for service management, not for launching WoW.
// In 8.1 the world explicitly reports login availability AFTER initialization.
// Only treat fresh, per-run (write mode) logs as evidence for the current PIDs.
sealed class PlayGate {
  sealed class StartupLog {
    readonly bool world;
    string path;
    DateTime written;
    long length;
    bool verified;
    internal StartupLog(bool isWorld){world=isWorld;}
    internal void Clear(){path=null;verified=false;length=0;}

    internal static string Resolve(ServerRuntime rt,bool world){
      var options=world?rt.Config:rt.Login;
      string directory=ServerFiles.Value(options,"LogsDir","");
      string appender=ServerFiles.Value(options,world?"Appender.Server":"Appender.Auth","");
      var args=appender.Split(',');
      if(args.Length<5||args[0].Trim()!="2"||!string.Equals(args[4].Trim(),"w",StringComparison.OrdinalIgnoreCase))return null;
      string file=args[3].Trim();
      if(file.Length==0||file.Contains("%")||file.Contains(":")||Path.IsPathRooted(file))return null;
      string full=Path.GetFullPath(Path.Combine(rt.Repack,directory,file));
      return Path.GetPathRoot(full).Length==3?full:null;
    }
    static string Read(FileStream stream,long offset,int count){
      stream.Position=offset;
      var buffer=new byte[count];
      int used=0;
      while(used<count){
        int n=stream.Read(buffer,used,count-used);
        if(n<=0)throw new EndOfStreamException();
        used+=n;
      }
      return Encoding.UTF8.GetString(buffer);
    }
    static bool Closing(string text){
      return text.Contains("Halting process...")||text.Contains("Closing down DatabasePool 'auth'.");
    }
    bool Evidence(string text,int port){
      if(!world){
        int opened=text.LastIndexOf("Started auth database connection pool.",StringComparison.Ordinal);
        return opened>=0&&text.IndexOf("Added realm \"",opened,StringComparison.Ordinal)>opened;
      }
      int init=text.LastIndexOf("World initialized in ",StringComparison.Ordinal);
      if(init<0)return false;
      int ready=text.IndexOf("(worldserver-daemon) ready...",init,StringComparison.Ordinal);
      if(ready<0)return false;
      int login=text.IndexOf("is ONLINE - players can log in now.",ready,StringComparison.Ordinal);
      if(login<0)return false;
      string expected="World port: "+port.ToString(CultureInfo.InvariantCulture);
      int at=text.IndexOf(expected,login,StringComparison.Ordinal);
      if(at<0)return false;
      int end=at+expected.Length;
      return end<text.Length&&(text[end]=='\r'||text[end]=='\n'||text[end]==' ');
    }
    internal bool Check(string next,DateTime born,int port,out bool missing){
      missing=false;
      try{
        if(next==null||!File.Exists(next)){missing=true;Clear();return false;}
        var info=new FileInfo(next);
        long size=info.Length;
        var at=info.LastWriteTimeUtc;
        if(at<born.ToUniversalTime()){missing=true;Clear();return false;}
        if(next==path&&size==length&&at==written)return verified;
        using(var fs=new FileStream(next,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
          // A long-lived world can write a large log. Look for startup at the
          // beginning and termination at the end, not just in the last 8 KB.
          long last=Math.Max(0,size-32768);
          bool extended=verified&&next==path&&size>length&&at>=written;
          bool ok=extended;
          if(!extended){
            string header=Read(fs,0,(int)Math.Min(size,4L*1024*1024));
            ok=Evidence(header,port)&&!Closing(header);
          }
          if(ok&&(extended||size>4L*1024*1024))ok=!Closing(Read(fs,last,(int)(size-last)));
          path=next;written=at;length=size;verified=ok;
          return ok;
        }
      }catch(IOException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
      missing=true;Clear();return false;
    }
  }

  readonly StartupLog auth=new StartupLog(false),world=new StartupLog(true);
  readonly int[] ids=new int[3],ports=new int[3];
  readonly DateTime[] starts=new DateTime[3];
  long first=-1,waitingSince=-1;
  bool confirmed;
  internal long Session {get;private set;}
  internal string Hint {get;private set;}
  internal bool Unavailable {get;private set;}
  internal static long Clock {get{return (long)(Stopwatch.GetTimestamp()*(1000d/Stopwatch.Frequency));}}
  bool Same(ServerRuntime rt){
    if(!rt.Ready||rt.Issue!=null)return false;
    for(int i=0;i<3;i++){
      var s=rt.All[i];
      if(s.Pid<=0||s.Since==DateTime.MinValue||s.Pid!=ids[i]||s.Since!=starts[i]||s.Port!=ports[i])return false;
    }
    return true;
  }
  internal bool Allows(ServerRuntime rt){return confirmed&&Same(rt);}
  internal void Reset(){
    if(first>=0||confirmed)Session++;
    first=waitingSince=-1;confirmed=false;Unavailable=false;Hint=null;
    auth.Clear();world.Clear();
  }
  void Wait(string reason,bool missing){
    if(first>=0||confirmed)Session++;
    confirmed=false;first=-1;Unavailable=missing;Hint=reason;
  }
  internal void Refresh(ServerRuntime rt,long now){
    if(!rt.Ready||rt.Issue!=null){Reset();return;}
    if(!Same(rt)){
      Reset();
      for(int i=0;i<3;i++){
        var s=rt.All[i];ids[i]=s.Pid;ports[i]=s.Port;starts[i]=s.Since;
      }
    }
    if(!Same(rt))return;
    if(waitingSince<0||now<waitingSince)waitingSince=now;
    bool overdue=now-waitingSince>=15000;
    if(rt.Sql.Since>rt.World.Since||rt.Sql.Since>rt.Auth.Since){
      Wait("DB가 다시 시작됐습니다. 서버를 정상 종료한 뒤 다시 켜세요.",true);return;
    }
    try{
      bool missing;
      if(!auth.Check(StartupLog.Resolve(rt,false),rt.Auth.Since,rt.Auth.Port,out missing)){
        Wait(missing||overdue?"로그인 완료를 확인할 수 없습니다. Auth.log와 서버 목록을 확인하세요.":"로그인 서버의 DB 연결과 서버 목록을 확인하고 있습니다.",missing||overdue);return;
      }
      if(!world.Check(StartupLog.Resolve(rt,true),rt.World.Since,rt.World.Port,out missing)){
        Wait(missing||overdue?"월드 접속 준비를 확인할 수 없습니다. Server.log와 월드 포트를 확인하세요.":"월드 서버의 접속 준비 완료 기록을 기다리고 있습니다.",missing||overdue);return;
      }
    }catch(Exception ex){
      if(!(ex is ArgumentException||ex is IOException||ex is NotSupportedException||ex is System.Security.SecurityException))throw;
      Wait("서버 로그 경로를 확인할 수 없습니다. 설정 및 관리에서 확인하세요.",true);return;
    }
    Unavailable=false;waitingSince=-1;
    if(first<0||now<first)first=now;
    // Two observations of the same processes are required. Repainting the
    // window or clicking twice in the same tick is not another observation.
    confirmed=now-first>=750;
    Hint=confirmed?null:"세 서버의 연결 상태를 한 번 더 확인하고 있습니다.";
  }
}
