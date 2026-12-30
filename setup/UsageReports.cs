using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

// OFF is represented by absence. Nothing is created on disk before an
// explicit choice. No events are read from a saved queue, log archive,
// clipboard or user text. One sender serializes opt-out behind any in-flight
// request and is never waited on by server startup or shutdown.
sealed class UsageReports : IDisposable {
  internal const string Notice="https://pandaria-launcher-status.workspace-730581.chatgpt.site/";
  internal enum Choice { Off, Launch, Diagnosis, Erase, Unreadable }
  static readonly HashSet<string> Known=new HashSet<string>(StringComparer.Ordinal){
    "active","server_start","server_ready","game_start","login_ok","world_ok","characters","entered",
    "game_zip","game_other","unclear","world_exit","server_failed","realm_mismatch","game_failed",
    "realm_wrong","portal_left","wrong_dest","before_auth","login_failed","world_failed","expired","cannot_enter",
    "world_unverified","auth_wait","world_link_failed","world_auth_failed","realm_list_failed","character_list_failed",
    "character_entry_failed","blocked_server","blocked_game","blocked_login","blocked_realm","blocked_character"
  };
  internal static bool ValidEvent(string s){return s!=null&&Known.Contains(s);}
  internal delegate bool Transport(string key,string kind);
  readonly object sync=new object();
  readonly Queue<string> queue=new Queue<string>();
  readonly Transport send;
  readonly string file,home;
  readonly byte[] binding;
  string token;
  Choice mode;
  bool disposed,sending,started,forgetting;
  DateTime day,allowedFrom;
  string state="선택은 이 PC에 저장됩니다. 언제든 공유를 중지하고 이전 자료 삭제를 요청할 수 있습니다.";
  int epoch;
  internal Choice Mode {get{lock(sync)return mode;}}
  internal bool Detailed {get{lock(sync)return DetailedUnsafe;}}
  bool DetailedUnsafe {get{return !disposed&&started&&mode==Choice.Diagnosis;}}
  internal bool Removing {get{lock(sync)return forgetting;}}
  internal bool Working {get{lock(sync)return sending||checking;}}
  internal string Status {get{lock(sync)return state;}}
  static string Hex(byte[] data){return BitConverter.ToString(data).Replace("-","").ToLowerInvariant();}
  static DateTime KoreaDay {get{return DateTime.UtcNow.AddHours(9).Date;}}
  internal UsageReports(string app):this(app,Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),Post){}
  internal UsageReports(string app,string storage,Transport upload){
    send=upload;
    try{
      if(string.IsNullOrWhiteSpace(storage)||!Path.IsPathRooted(storage))throw new IOException();
      home=Path.GetFullPath(storage);
      // Per-user, per-launcher-directory local lookup only. Neither the
      // directory nor the binding digest is ever included in an HTTP request.
      using(var sha=SHA256.Create())binding=sha.ComputeHash(Encoding.UTF8.GetBytes("P81/choice/1/"+SafeFiles.Full(app).TrimEnd('\\').ToUpperInvariant()));
      file=SafeFiles.Under(home,@"PandariaLauncher\diagnostics\"+Hex(binding)+".bin");
      SafeFiles.NoLinks(home,file);
      if(!File.Exists(file))return;
      if(new FileInfo(file).Length>4096)throw new InvalidDataException();
      byte[] data=ProtectedData.Unprotect(File.ReadAllBytes(file),binding,DataProtectionScope.CurrentUser);
      if(data.Length!=33||data[0]<1||data[0]>3)throw new InvalidDataException();
      token=Hex(data).Substring(2);mode=(Choice)data[0];
      state=mode==Choice.Erase?"이전 자료 삭제를 확인하지 못했습니다. 다시 요청할 수 있습니다.":"공유 설정을 불러왔습니다.";
    }catch{mode=Choice.Unreadable;state="참여 설정을 읽지 못해 공유를 중지했습니다.";}
  }
  void Save(Choice next,byte[] key){
    byte[] data=new byte[33];data[0]=(byte)next;Array.Copy(key,0,data,1,32);
    SafeFiles.NoLinks(home,file);
    var sealedChoice=ProtectedData.Protect(data,binding,DataProtectionScope.CurrentUser);
    SafeFiles.Atomic(file,sealedChoice);
  }
  internal void Start(){
    lock(sync){
      if(disposed||started)return;
      started=true;allowedFrom=DateTime.Now;
      if(mode==Choice.Launch||mode==Choice.Diagnosis)ActiveLocked();
    }
  }
  internal bool Enable(Choice next){
    lock(sync){
      if(!started||disposed||mode!=Choice.Off||(next!=Choice.Launch&&next!=Choice.Diagnosis))return false;
      try{
        var key=new byte[32];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(key);
        if(File.Exists(file))throw new IOException();
        Save(next,key);
        token=Hex(key);mode=next;allowedFrom=DateTime.Now;epoch++;ActiveLocked();
        return true;
      }catch{state="선택을 저장하지 못했습니다. 공유를 시작하지 않았습니다.";return false;}
    }
  }
  void ActiveLocked(){day=KoreaDay;EnqueueLocked("active");}
  internal bool Offer(string kind){
    lock(sync){
      if(!DetailedUnsafe||kind=="active"||!ValidEvent(kind))return false;
      return EnqueueLocked(kind);
    }
  }
  static bool Direct(string kind){return kind=="entered"||kind=="cannot_enter"||kind.StartsWith("blocked_",StringComparison.Ordinal);}
  string replyState="";
  bool replyPending;
  internal string ReplyState {get{lock(sync)return replyState;}}
  internal bool ReplyPending {get{lock(sync)return replyPending;}}
  bool EnqueueLocked(string kind){
    if(Direct(kind)){
      if(replyPending)return false;
      if(queue.Count>=40){replyState="전송 대기 중인 기록이 많습니다. 잠시 후 다시 보내세요.";return false;}
      replyState="입장 결과 전달 확인 중…";replyPending=true;
    }
    if(queue.Count>=40){state="전송 대기가 많아 일부 기록을 생략했습니다.";return false;}
    queue.Enqueue(kind);
    state="전송 확인 중…";ScheduleLocked();return true;
  }
  void ScheduleLocked(){
    if(sending)return;
    sending=true;
    ThreadPool.QueueUserWorkItem(delegate{Pump();});
  }
  internal void StopAndErase(){
    lock(sync){
      if(disposed||!started||mode==Choice.Off||mode==Choice.Unreadable||forgetting)return;
      if(mode!=Choice.Erase){
        queue.Clear();epoch++;ResetGameLocked();replyState="";replyPending=false;mode=Choice.Erase;
        try{
          var id=new byte[32];
          for(int i=0;i<id.Length;i++)id[i]=byte.Parse(token.Substring(i*2,2),NumberStyles.HexNumber,CultureInfo.InvariantCulture);
          Save(Choice.Erase,id);
        }catch{
          // Never fall back to opt-in after a failed opt-out write.
          try{SafeFiles.NoLinks(home,file);File.Delete(file);}
          catch{mode=Choice.Unreadable;state="이번 실행은 공유 중지 · 저장 실패. 다시 실행하기 전에 폴더 쓰기 권한을 확인하세요.";return;}
        }
      }
      forgetting=true;state="공유 중지 · 이전 자료 삭제 요청 중…";ScheduleLocked();
    }
  }
  void Pump(){
    for(;;){
      string item,key;int generation;
      lock(sync){
        if((disposed||queue.Count==0)&&!forgetting){sending=false;return;}
        item=forgetting?null:queue.Dequeue();key=token;generation=epoch;
      }
      bool ok=false;
      for(int n=0;n<2&&!ok;n++){
        if(n!=0)Thread.Sleep(650);
        lock(sync)if(generation!=epoch||(disposed&&item!=null))break;
        try{ok=send(key,item);}catch{ok=false;}
      }
      lock(sync){
        if(generation!=epoch)continue;
        if(item!=null&&Direct(item)){
          replyPending=false;
          replyState=(item=="entered"?"입장 성공":"입장 실패")+(ok?" 응답 전달 확인  ·  "+DateTime.Now.ToString("HH:mm"):" 응답 전송 미확인 · 잠시 뒤 다시 보내세요.");
        }
        if(item==null){
          forgetting=false;
          if(ok){
            try{
              SafeFiles.NoLinks(home,file);File.Delete(file);
              mode=Choice.Off;token=null;state="공유를 중지하고 이전 자료를 삭제했습니다.";
            }catch{state="서버 자료 삭제 완료 · PC의 중지 기록 정리를 다시 시도하세요.";}
          }else state="공유 중지 · 이전 자료 삭제 미확인. 다시 요청하세요.";
        }else if(queue.Count==0)state=ok?"최근 정보 전달 확인  ·  "+DateTime.Now.ToString("HH:mm"):"전송을 확인하지 못했습니다. 게임 이용에는 영향이 없습니다.";
      }
    }
  }
  // HTTP contains exactly a random, revocable identifier, the launcher
  // version and a fixed code. There is no configurable destination.
  internal static bool Post(string key,string kind){
    if(key==null||key.Length!=64||kind!=null&&!ValidEvent(kind))return false;
    foreach(char c in key)if(!((c>='a'&&c<='f')||(c>='0'&&c<='9')))return false;
    string version=LauncherUpdate.Current.ToString(3);
    string body="{\"id\":\""+key+"\""+(kind==null?"":",\"v\":\""+version+"\",\"e\":\""+kind+"\"")+"}";
    byte[] data=Encoding.UTF8.GetBytes(body);
    ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
    var req=(HttpWebRequest)WebRequest.Create(Notice+(kind==null?"v1/forget":"v1/result"));
    req.Method="POST";req.AllowAutoRedirect=false;req.UseDefaultCredentials=false;
    req.ContentType="application/json";req.ContentLength=data.Length;
    req.Timeout=req.ReadWriteTimeout=5500;
    try{
      using(var stream=req.GetRequestStream())stream.Write(data,0,data.Length);
      using(var resp=(HttpWebResponse)req.GetResponse()){
        if(resp.StatusCode!=HttpStatusCode.OK||resp.ContentLength>64||!resp.ContentType.StartsWith("application/json",StringComparison.OrdinalIgnoreCase))return false;
        using(var stream=resp.GetResponseStream()){
          var buf=new byte[65];int count=0,read;
          while(count<buf.Length&&(read=stream.Read(buf,count,buf.Length-count))>0)count+=read;
          return count<=64&&Encoding.ASCII.GetString(buf,0,count).Trim()=="{\"ok\":true}";
        }
      }
    }catch(WebException x){if(x.Response!=null)x.Response.Close();return false;}
    catch{return false;}
  }

  string launched,prior;
  long playSession,observedSession;
  int authPort;
  bool checking,knownGame,mismatch,ready,unverified;
  DateTime requested,next;
  int attemptId;
  void ResetGameLocked(){
    launched=null;prior=null;knownGame=false;attemptId++;next=DateTime.MinValue;
  }
  internal void Game(string executable,DateTime time,int port,long session){
    lock(sync){
      if(!DetailedUnsafe||time<allowedFrom)return;
      ResetGameLocked();launched=executable;requested=time;authPort=port;playSession=session;
      EnqueueLocked("game_start");
    }
  }
  internal void Poll(bool online,bool portMismatch,long session,bool noReply=false){
    lock(sync){
      if(disposed||!started||(mode!=Choice.Diagnosis&&mode!=Choice.Launch))return;
      bool changed=day!=KoreaDay;
      if(changed)ActiveLocked();
      if(mode!=Choice.Diagnosis)return;
      if(online&&(changed||!ready||observedSession!=session))EnqueueLocked("server_ready");
      if(portMismatch&&!mismatch)EnqueueLocked("realm_mismatch");
      if(noReply&&(!unverified||changed||observedSession!=session))EnqueueLocked("world_unverified");
      unverified=noReply;
      observedSession=session;mismatch=portMismatch;ready=online;
      if(launched==null)return;
      if(!online||session!=playSession){ResetGameLocked();return;}
      DateTime now=DateTime.Now;
      if(now<requested||now>requested.AddMinutes(15)){ResetGameLocked();return;}
      if(checking||now<next)return;
      checking=true;next=now.AddSeconds(3);
      int pass=attemptId,port=authPort;
      string file=launched;
      DateTime since=requested;
      bool inspect=!knownGame;
      ThreadPool.QueueUserWorkItem(delegate{
        try{
          var type=inspect?GameBinary.Inspect(file):GameBinary.Kind.Unknown;
          var trace=LoginTrace.Read(file,DateTime.Now,since,port);
          var events=trace.Events();
          string key=trace.AttemptTicks.ToString(CultureInfo.InvariantCulture)+"/"+string.Join(",",events);
          lock(sync){
            if(pass!=attemptId||!DetailedUnsafe)return;
            if(inspect&&type!=GameBinary.Kind.Unknown){
              knownGame=true;
              EnqueueLocked(GameBinary.Bundled(type)?"game_zip":"game_other");
            }
            if(events.Length>0&&key!=prior){
              prior=key;
              foreach(var e in events)EnqueueLocked(e);
            }
          }
        }catch{/* No diagnostic failure can affect startup. */}
        finally{lock(sync)checking=false;}
      });
    }
  }
  public void Dispose(){
    lock(sync){disposed=true;queue.Clear();replyState="";replyPending=false;ResetGameLocked();}
  }
}
