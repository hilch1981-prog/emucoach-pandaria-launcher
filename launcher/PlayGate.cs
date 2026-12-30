using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;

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
    // 8.1 prints the destination supplied to the client in Auth.log. Compare
    // the matching realm, never the first address from another realm.
    static readonly Regex route=new Regex(
      @"(?:^|[ \t])(?<action>Added|Updated) realm ""(?<name>[^""\r\n]{1,128})"" at (?<host>[^ \t\r\n]{1,255}):(?<port>[0-9]{1,5})\.?[ \t]*\r?$",
      RegexOptions.Multiline|RegexOptions.CultureInvariant);
    static readonly Regex identity=new Regex(
      @"(?:^|[ \t])Realm:[ \t]*(?<name>[^\r\n]{1,128}?)[ \t]+World port:[ \t]*(?<port>[0-9]{1,5})[ \t]*\r?$",
      RegexOptions.Multiline|RegexOptions.CultureInvariant);
    readonly Dictionary<string,int> realms=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
    internal string Realm;
    // A recent write is ambiguous. Only shorten reconnect checks when the
    // verified ONLINE marker was already in this run's log five minutes ago.
    internal bool Established {get{return verified&&written!=default(DateTime)&&
      DateTime.UtcNow-written>=TimeSpan.FromMilliseconds(WorldWarmup.Limit);}}
    internal int ListedPort(string name){
      int p;
      return !string.IsNullOrEmpty(name)&&realms.TryGetValue(name,out p)?p:0;
    }
    internal void Clear(){path=null;verified=false;length=0;Realm=null;realms.Clear();}
    void ReadRoutes(string text,int offset){
      for(var m=route.Match(text,offset);m.Success;m=m.NextMatch()){
        string name=m.Groups["name"].Value.Trim(),host=m.Groups["host"].Value;
        int port=int.Parse(m.Groups["port"].Value,CultureInfo.InvariantCulture);
        // A custom external gateway may forward a different port. The
        // local launcher cannot infer its mapping or edit that address.
        if(port<1||port>65535)port=0;
        else if(!ServerRuntime.Local(host)&&host!="[::1]"&&host!="::1")port=-1;
        int previous;
        if(m.Groups["action"].Value=="Added"&&realms.TryGetValue(name,out previous)&&previous!=port)port=0;
        if(realms.Count<256||realms.ContainsKey(name))realms[name]=port;
      }
    }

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
        realms.Clear();
        if(opened<0||text.IndexOf("Added realm \"",opened,StringComparison.Ordinal)<=opened)return false;
        ReadRoutes(text,opened);
        return realms.Count>0;
      }
      int init=text.LastIndexOf("World initialized in ",StringComparison.Ordinal);
      if(init<0)return false;
      int ready=text.IndexOf("(worldserver-daemon) ready...",init,StringComparison.Ordinal);
      if(ready<0)return false;
      int login=text.IndexOf("is ONLINE - players can log in now.",ready,StringComparison.Ordinal);
      if(login<0)return false;
      var match=identity.Match(text,login);
      if(!match.Success||match.Groups["port"].Value!=port.ToString(CultureInfo.InvariantCulture))return false;
      Realm=match.Groups["name"].Value.Trim();
      return Realm.Length>0;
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
          // Re-evaluate changed login destinations even if the process and
          // its socket are unchanged. Ordinary 8.1 auth logs are a few KB.
          bool extended=world&&verified&&next==path&&size>length&&at>=written;
          bool ok=extended;
          if(!extended){
            string header=Read(fs,0,(int)Math.Min(size,4L*1024*1024));
            ok=Evidence(header,port)&&!Closing(header);
          }
          if(ok&&(extended||size>4L*1024*1024)){
            var tail=Read(fs,last,(int)(size-last));
            if(!world)ReadRoutes(tail,0);
            ok=!Closing(tail);
          }
          path=next;written=at;length=size;verified=ok;
          return ok;
        }
      }catch(IOException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
      missing=true;Clear();return false;
    }
  }

  readonly WorldWarmup startup;
  bool measuring;
  internal PlayGate():this(WorldWarmup.Read){}
  internal PlayGate(WorldWarmup.Probe read){startup=new WorldWarmup(read);}
  internal bool Warming {get{return startup.Waiting;}}
  internal bool NeedsConsent {get{return startup.Unverified;}}
  internal bool BeginMeasurement(){
    if(measuring||Warming)return false;
    measuring=true;return true;
  }
  internal void EndMeasurement(){measuring=false;}

  readonly StartupLog auth=new StartupLog(false),world=new StartupLog(true);
  readonly int[] ids=new int[3],ports=new int[3];
  readonly DateTime[] starts=new DateTime[3];
  long first=-1,waitingSince=-1;
  bool confirmed;
  // A start marker remains in the log after a blocked update loop. Keep
  // unanswered requests tied to the particular world, even across a UI reset.
  int silentPid;
  DateTime silentSince;
  internal bool Silent(ServerRuntime rt){
    return silentPid>0&&rt.World.Pid==silentPid&&rt.World.Since==silentSince;
  }
  internal void WorldAnswer(ServerRuntime rt,int pid,DateTime since,bool replied){
    if(pid<=0||since==DateTime.MinValue||!rt.World.Ready||pid!=rt.World.Pid||since!=rt.World.Since)return;
    if(replied){
      if(Silent(rt)){silentPid=0;silentSince=DateTime.MinValue;}
      if(Same(rt))startup.Answered();
      return;
    }
    silentPid=pid;silentSince=since;
    startup.Reset();
    Wait(NoAnswer,true);
  }
  const string NoAnswer="월드 응답 대기 10초 초과\nF5 → 월드 지연 조회로 다시 확인하세요.";
  // A memory read started before the first verified update can still be
  // returned by the reader after recovery. Compare on the monotonic clock.
  internal long ReadyTick {get;private set;}
  internal long Session {get;private set;}
  internal string Hint {get;private set;}
  internal bool Unavailable {get;private set;}
  internal int AdvertisedPort {get;private set;}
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
    ReadyTick=0;first=waitingSince=-1;confirmed=false;Unavailable=false;Hint=null;
    AdvertisedPort=0;auth.Clear();world.Clear();startup.Reset();
  }
  void Wait(string reason,bool missing){
    if(first>=0||confirmed)Session++;
    // Route/log evidence is no longer valid. Do not keep a stale console
    // request or let the previous response unlock a corrected route.
    if(!startup.TimedOut)startup.Reset();
    ReadyTick=0;confirmed=false;first=-1;Unavailable=missing;Hint=reason;
  }
  internal void Refresh(ServerRuntime rt,long now){
    AdvertisedPort=0;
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
      AdvertisedPort=auth.ListedPort(world.Realm);
      if(AdvertisedPort==0){
        Wait("서버 목록에서 이 월드를 확인할 수 없습니다. F5로 점검하세요.",true);return;
      }
      if(AdvertisedPort>0&&AdvertisedPort!=rt.World.Port){
        Wait("서버 목록 "+AdvertisedPort+"번 · 월드 "+rt.World.Port+"번\n포트가 다릅니다. F5로 점검하세요.",true);return;
      }
    }catch(Exception ex){
      if(!(ex is ArgumentException||ex is IOException||ex is NotSupportedException||ex is System.Security.SecurityException))throw;
      Wait("서버 로그 경로를 확인할 수 없습니다. 설정 및 관리에서 확인하세요.",true);return;
    }
    if(Silent(rt)){Wait(startup.TimedOut?startup.Hint:NoAnswer,true);return;}
    if(silentPid>0){silentPid=0;silentSince=DateTime.MinValue;}
    Unavailable=false;waitingSince=-1;
    if(first<0||now<first)first=now;
    // Two observations of the same processes are required. Repainting the
    // window or clicking twice in the same tick is not another observation.
    if(now-first<750){confirmed=false;Hint="세 서버의 연결 상태를 한 번 더 확인하고 있습니다.";return;}
    if(measuring&&!confirmed){Hint="월드 응답 확인 중입니다.";return;}
    confirmed=startup.Check(rt,now,world.Established);Hint=startup.Hint;
    if(confirmed&&!NeedsConsent&&ReadyTick==0)ReadyTick=Stopwatch.GetTimestamp();
    if(startup.TimedOut){
      silentPid=rt.World.Pid;silentSince=rt.World.Since;
      Wait(Hint,true);
    }
  }
}
