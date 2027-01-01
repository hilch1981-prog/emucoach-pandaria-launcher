using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

// 18414 writes Logs\connection.log in the game folder. This is a local,
// on-demand observation, never an authorization decision or a network probe.
// Only fixed wording and a parsed local timestamp may reach the clipboard.
sealed class LoginTrace {
  enum Stage { Missing, Unavailable, Unrecognized, Old, Begin, Socket, Authenticating, Failed,
    Authenticated, Realms, Connecting, World, WorldAuth, Characters, Entering, Entered, Cancelled, Expired }
  enum Destination { Unknown, Match, Different, External, Loopback }
  Stage stage=Stage.Missing;
  Destination where,attempted;
  DateTime attempt,latest;
  bool awaitingWorld,characterRoute;
  bool closed,badOrder,loginPassed,worldFailed,earlyError;
  string errorStep,errorGroup,priorStep,failureCode;
  bool unknownName,conversionRequired,selectRealm;
  bool reachedWorldAuth,reachedList;
  // These are names of client-side states, not conclusions about the server.
  // Keep every free-form value out of support text and the usage feed.
  void Failure(string key,string code) {
    switch(key){
      case "LOGIN_STATE_CONNECTING":errorStep="연결 시도 단계";break;
      case "RESPONSE_CONNECTED":errorStep="연결 응답 단계";break;
      case "LOGIN_STATE_AUTHENTICATING":errorStep="로그인 인증 단계";break;
      case "LOGIN_STATE_CHECKINGVERSIONS":errorStep="버전 확인 단계";break;
      case "LOGIN_STATE_HANDSHAKING":errorStep="로그인 연결 협상 단계";break;
      case "COP_GET_REALMS":failureCode="realm_list_failed";errorStep="서버 목록 단계";break;
      case "COP_CONNECT":failureCode="world_link_failed";errorStep="월드 연결 단계";break;
      case "COP_AUTHENTICATE":failureCode="world_auth_failed";errorStep="월드 인증 단계";break;
      case "COP_GET_CHARACTERS":failureCode="character_list_failed";errorStep="캐릭터 목록 단계";break;
      case "COP_LOGIN_CHARACTER":failureCode="character_entry_failed";errorStep="캐릭터 로그인 단계";break;
      default:errorStep=loginPassed?"로그인 인증 후":priorStep!=null?priorStep:
        where==Destination.Unknown?"응답 주소 확인 전":"인증 완료 전";break;
    }
    switch(code){
      case "REALM_LIST_REALM_NOT_FOUND":
        selectRealm=key=="COP_CONNECT"&&stage==Stage.Connecting&&loginPassed&&!reachedWorldAuth&&where==Destination.Match;
        errorGroup="서버 목록에서 월드 선택 필요";break;
      case "LOGIN_BADVERSION":case "LOGIN_VERSION_MISMATCH":case "AUTH_VERSION_MISMATCH":errorGroup="버전 오류";break;
      case "LOGIN_SERVER_DOWN":case "LOGIN_UNABLETOCONNECT":errorGroup="서버 연결 불가 표시";break;
      // 18414 can display this before it records a login socket. It
      // doesn't establish that the local server rejected the credentials.
      case "LOGIN_CONVERSION_REQUIRED":conversionRequired=true;errorGroup="Battle.net 계정 요구";break;
      case "LOGIN_UNKNOWN_ACCOUNT":case "LOGIN_BADUSERNAME":unknownName=true;errorGroup="계정 입력 확인 · 계정 이름 미인식";break;
      case "LOGIN_INCORRECT_PASSWORD":case "LOGIN_BADPASSWORD":errorGroup="계정 입력 확인";break;
      case "LOGIN_ALREADYONLINE":case "AUTH_ALREADY_ONLINE":errorGroup="이미 접속 중 표시";break;
      default:errorGroup=null;break;
    }
    stage=Stage.Failed;
  }
  // A masked report and an optional stage event share the same evidence.
  // In particular a normal disconnect, a missing file or elapsed time is
  // not an error. Never forward remote endpoint strings or response codes.
  internal long AttemptTicks {get{return attempt.Ticks;}}
  internal string[] Events(){
    if(attempt==DateTime.MinValue||stage==Stage.Cancelled)return new string[0];
    if(where==Destination.Different||where==Destination.External)return new[]{"wrong_dest"};
    if(where!=Destination.Match)return new string[0];
    var list=new System.Collections.Generic.List<string>();
    if(loginPassed)list.Add("login_ok");
    // Only expose the existing opt-in milestones. Character login remains
    // local evidence in F5 and does not stand in for a manual play report.
    if(reachedWorldAuth||reachedList)list.Add("world_ok");
    if(reachedList)list.Add("characters");
    if(WaitingForWorld)list.Add("auth_wait");
    if(stage==Stage.Expired)list.Add("expired");
    if(stage==Stage.Failed&&!selectRealm)list.Add(failureCode??(worldFailed?"world_failed":earlyError?"before_auth":"login_failed"));
    if(closed&&list.Count==0)list.Add("unclear");
    return list.ToArray();
  }
  const int MaxBytes=65536;
  static readonly Regex State=new Regex(
    @"\A(?<at>\d{1,2}[/-]\d{1,2} \d{1,2}:\d{2}:\d{2}(?:\.\d{1,3})?)\s+(?:"+
    @"LOGIN: state: (?<login>[A-Z_0-9]+) result: (?<result>[A-Z_0-9]+)(?:\s+(?<endpoint>\S+)(?:[ \t]+[^\r\n]*)?)?|"+
    @"ClientConnection (?<action>Initiating|Completed): (?<op>COP_[A-Z_]+) code=(?<code>[A-Z0-9_]+)(?: result=(?<success>TRUE|FALSE))?)\s*\z",
    RegexOptions.CultureInvariant);
  static readonly string[] Formats={"yyyy M/d H:mm:ss.FFF","yyyy M/d H:mm:ss","yyyy M-d H:mm:ss.FFF","yyyy M-d H:mm:ss"};
  static DateTime Stamp(string s,DateTime now){
    // The log omits the year. Compare full dates across New Year's Eve.
    DateTime at;
    for(int year=now.Year;year>=now.Year-1;year--){
      if(DateTime.TryParseExact(year+" "+s,Formats,CultureInfo.InvariantCulture,DateTimeStyles.None,out at)&&at<=now.AddSeconds(2))return at;
    }
    return DateTime.MinValue;
  }
  static Destination Target(string endpoint,int port){
    int colon=endpoint.LastIndexOf(':'),number;
    if(colon<=0||!int.TryParse(endpoint.Substring(colon+1),NumberStyles.None,CultureInfo.InvariantCulture,out number)||number<1||number>65535)return Destination.Unknown;
    string host=endpoint.Substring(0,colon);
    IPAddress parsed;
    if(!ServerRuntime.Local(host)){
      if(!IPAddress.TryParse(host.Trim('[',']'),out parsed)||parsed.Equals(IPAddress.Any)||parsed.Equals(IPAddress.IPv6Any))return Destination.Unknown;
      if(parsed.IsIPv4MappedToIPv6)parsed=parsed.MapToIPv4();
      if(!IPAddress.IsLoopback(parsed))return Destination.External;
      if(!parsed.Equals(IPAddress.Loopback)&&!parsed.Equals(IPAddress.IPv6Loopback))return Destination.Unknown;
    }
    if(port<1||port>65535)return Destination.Loopback;
    return number==port?Destination.Match:Destination.Different;
  }
  internal static LoginTrace Parse(string text,DateTime now,DateTime since,int port){
    return ParseCore(text,now,since,port,false);
  }
  static LoginTrace ParseCore(string text,DateTime now,DateTime since,int port,bool history){
    var r=new LoginTrace{stage=Stage.Unrecognized};
    foreach(string row in text.Split('\n')){
      if(row.Length>1024)continue;
      var m=State.Match(row.TrimEnd('\r'));
      if(!m.Success)continue;
      var at=Stamp(m.Groups["at"].Value,now);
      if(at==DateTime.MinValue)continue;
      var key=m.Groups["login"].Value;
      bool begin=key=="LOGIN_STATE_CONNECTING";
      // A clipped log can contain only the prompt. Do not attach it to a
      // previous session. Duplicate prompts belonging to the current failed
      // attempt keep its own confirmed or mismatched port.
      bool prompt=key=="LOGIN_STATE_FAILED"&&m.Groups["result"].Value=="LOGIN_CONVERSION_REQUIRED";
      bool detachedPrompt=prompt&&!r.conversionRequired&&at>=r.latest&&
        (r.attempt==DateTime.MinValue||r.closed||r.loginPassed||r.stage==Stage.Failed||r.stage==Stage.Cancelled||r.stage==Stage.Expired);
      // A new attempt cannot borrow a successful destination or state from
      // an earlier attempt, even if both were made during the same second.
      if(begin||detachedPrompt||key=="RESPONSE_CONNECTED"&&(r.closed||r.stage!=Stage.Begin)){
        r=new LoginTrace{attempt=at,latest=at,stage=Stage.Begin};
      }
      if(r.attempt==DateTime.MinValue)continue;
      // A first login can report no preferred realm, cancel that selection,
      // then explicitly connect to a chosen realm on the same login socket.
      // A late response by itself must never turn an error into success.
      if(r.selectRealm&&r.stage==Stage.Failed&&!r.closed&&at>=r.latest){
        bool connect=m.Groups["op"].Value=="COP_CONNECT";
        if(connect&&m.Groups["action"].Value=="Initiating"&&m.Groups["code"].Value=="CSTATUS_CONNECTING"&&
           m.Groups["success"].Value==""){
          r.selectRealm=false;r.stage=Stage.Connecting;r.worldFailed=false;r.awaitingWorld=false;
          r.failureCode=r.errorStep=r.errorGroup=null;r.latest=at;
          continue;
        }
        if(connect&&m.Groups["action"].Value=="Completed"&&m.Groups["code"].Value=="RESPONSE_CANCELLED"&&
           m.Groups["success"].Value=="FALSE"){r.latest=at;continue;}
        r.selectRealm=false;
      }
      if(r.stage==Stage.Failed||r.stage==Stage.Cancelled||r.stage==Stage.Expired){
        if(key=="LOGIN_STATE_DISCONNECTED")r.closed=true;
        continue;
      }
      if(at<r.latest){r.badOrder=true;continue;}
      r.latest=at;
      if(key=="LOGIN_STATE_DISCONNECTED"){
        if(m.Groups["result"].Value!="LOGIN_OK"&&!r.closed&&r.stage!=Stage.Cancelled&&r.stage!=Stage.Expired&&r.stage!=Stage.Failed){
          r.earlyError=!r.loginPassed&&(r.stage==Stage.Socket||r.stage==Stage.Authenticating);
          r.worldFailed=r.loginPassed;
          r.Failure(key,m.Groups["result"].Value);
        }
        r.closed=true;continue;
      }
      // 18414 may close the login socket with LOGIN_OK between receiving
      // the character list and entering the world. Follow only a matching
      // character request/response on a fully verified local world route.
      if(r.characterRoute&&m.Groups["op"].Value=="COP_LOGIN_CHARACTER"){
        string c=m.Groups["code"].Value;
        if(m.Groups["action"].Value=="Initiating"){
          if((r.stage==Stage.Characters||r.stage==Stage.Entered)&&c=="78"&&m.Groups["success"].Value=="")
            r.stage=Stage.Entering;
          else r.characterRoute=false;
        }else if(r.stage==Stage.Entering){
          string result=m.Groups["success"].Value;
          if(result=="TRUE"&&c=="79")r.stage=Stage.Entered;
          else if(result=="FALSE"){
            r.characterRoute=false;r.worldFailed=true;
            if(c=="RESPONSE_CANCELLED")r.stage=Stage.Cancelled;
            else if(c=="AUTH_SESSION_EXPIRED")r.stage=Stage.Expired;
            else r.Failure("COP_LOGIN_CHARACTER",c);
          }else r.characterRoute=false;
        }else r.characterRoute=false;
        continue;
      }
      if(m.Groups["op"].Value!="COP_GET_CHARACTERS"||r.stage!=Stage.WorldAuth)
        r.characterRoute=false;
      // If the start of a later login was lost, don't attach its events to
      // an earlier, completed session. A fresh CONNECTING clears this state.
      if(r.closed){
        if(key.Length!=0)r.badOrder=true;
        continue;
      }
      bool progress=key=="LOGIN_STATE_AUTHENTICATING"||key=="LOGIN_STATE_HANDSHAKING"||key=="LOGIN_STATE_CHECKINGVERSIONS";
      if(progress&&r.stage!=Stage.Begin&&r.stage!=Stage.Socket&&r.stage!=Stage.Authenticating)r.badOrder=true;
      if(key.Length!=0){
        if(m.Groups["result"].Value!="LOGIN_OK"){
          // A failed response may name the intended server. It is not a
          // confirmed socket and must not become an opt-in success event.
          if(key=="RESPONSE_CONNECTED"||begin)r.attempted=Target(m.Groups["endpoint"].Value,port);
          r.worldFailed=r.loginPassed;r.Failure(key,m.Groups["result"].Value);continue;
        }
        if(begin)continue;
        if(key=="RESPONSE_CONNECTED"){
          r.where=Target(m.Groups["endpoint"].Value,port);
          r.stage=Stage.Socket;
        }else if(key=="LOGIN_STATE_AUTHENTICATED"){r.loginPassed=true;r.stage=Stage.Authenticated;}
        else if(progress){
          r.stage=Stage.Authenticating;
          r.priorStep=key=="LOGIN_STATE_CHECKINGVERSIONS"?"버전 확인 뒤":
            key=="LOGIN_STATE_HANDSHAKING"?"연결 협상 뒤":"인증 시도 뒤";
        }
        continue;
      }
      string op=m.Groups["op"].Value,code=m.Groups["code"].Value;
      if(m.Groups["action"].Value=="Initiating"){
        if(op=="COP_CONNECT"){r.stage=Stage.Connecting;r.awaitingWorld=false;}
        if(op=="COP_AUTHENTICATE"&&code=="CSTATUS_AUTHENTICATING"&&r.stage==Stage.World&&r.loginPassed&&r.where==Destination.Match)
          r.awaitingWorld=(now-at).TotalSeconds>=15;
        continue;
      }
      bool ok=m.Groups["success"].Value=="TRUE";
      if(m.Groups["success"].Value=="FALSE"){
        r.worldFailed=op=="COP_CONNECT"||op=="COP_AUTHENTICATE"||op=="COP_GET_CHARACTERS";
        if(code=="RESPONSE_CANCELLED")r.stage=Stage.Cancelled;
        else if(code=="AUTH_SESSION_EXPIRED")r.stage=Stage.Expired;
        else r.Failure(op,code);
      }else if(ok){
        if(op=="COP_GET_REALMS"&&code=="REALM_LIST_SUCCESS")r.stage=Stage.Realms;
        else if(op=="COP_CONNECT"&&code=="RESPONSE_CONNECTED")r.stage=Stage.World;
        else if(op=="COP_AUTHENTICATE"&&code=="AUTH_OK"){
          r.characterRoute=r.stage==Stage.World&&r.loginPassed&&r.where==Destination.Match;
          r.reachedWorldAuth=true;r.stage=Stage.WorldAuth;
        }
        else if(op=="COP_GET_CHARACTERS"&&code=="44"){r.reachedList=true;r.stage=Stage.Characters;}
      }
    }
    if(r.attempt!=DateTime.MinValue&&((!history&&r.attempt<now.AddMinutes(-15))||r.attempt<since))
      return new LoginTrace{stage=Stage.Old};
    return r.badOrder?new LoginTrace{stage=Stage.Unrecognized}:r;
  }
  internal static LoginTrace Read(string file,DateTime now,DateTime since,int port){
    return ReadCore(file,now,since,port,false);
  }
  // A folder can contain several executables sharing the same connection.log.
  // Keep historical evidence private to the explicit picker. Never reuse it
  // as a live connection result or as an event in opt-in diagnostics.
  internal enum Record { None, Characters, Entered }
  internal static Record FolderRecord(string file,DateTime now,int port){
    if(port<1||port>65535)return Record.None;
    var r=ReadCore(file,now,DateTime.MinValue,port,true);
    if(r.where!=Destination.Match||!r.loginPassed||!r.reachedWorldAuth||!r.reachedList)return Record.None;
    // characterRoute tracks a pending request. Further notifications can
    // close it after the original request and successful reply were paired.
    if(r.stage==Stage.Entered)return Record.Entered;
    if(r.characterRoute&&(r.stage==Stage.Characters||r.stage==Stage.Entering))return Record.Characters;
    return Record.None;
  }
  static LoginTrace ReadCore(string file,DateTime now,DateTime since,int port,bool history){
    try{
      string dir=Path.GetDirectoryName(file);
      string path=SafeFiles.Under(dir,@"Logs\connection.log");
      SafeFiles.NoLinks(dir,path);
      using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
        long length=f.Length;
        if(length==0)return new LoginTrace();
        int n=(int)Math.Min(length,MaxBytes);
        f.Position=length-n;
        var buf=new byte[n];
        for(int off=0;off<n;){
          int count=f.Read(buf,off,n-off);
          if(count<=0)return new LoginTrace{stage=Stage.Unavailable};
          off+=count;
        }
        string text=Encoding.UTF8.GetString(buf);
        if(length>n){
          int first=text.IndexOf('\n');
          if(first<0)return new LoginTrace{stage=Stage.Unrecognized};
          text=text.Substring(first+1);
        }
        return ParseCore(text.TrimStart('\uFEFF'),now,since,port,history);
      }
    }catch(FileNotFoundException){return new LoginTrace();}
    catch(DirectoryNotFoundException){return new LoginTrace();}
    catch(Exception){return new LoginTrace{stage=Stage.Unavailable};}
  }
  bool WaitingForWorld {get{return awaitingWorld&&!closed&&stage==Stage.World;}}
  internal string Report(){
    const string head="게임 접속 기록  ·  ";
    switch(stage){
      case Stage.Missing:return head+"기록 없음";
      case Stage.Unavailable:return head+"읽기 불가";
      case Stage.Unrecognized:return head+"최근 시도 미확인";
      case Stage.Old:return head+"이전 기록 제외";
    }
    var address=where==Destination.Unknown?attempted:where;
    string route=address==Destination.Match?"이 PC 로그인 포트 일치":
      address==Destination.Different?"이 PC의 다른 포트":address==Destination.External?"로컬 설정과 다른 주소":
      address==Destination.Loopback?"이 PC · 포트 미확인":"대상 미확인";
    if(where==Destination.Unknown&&attempted!=Destination.Unknown)route="시도 주소 · "+route+" · 연결 미확인";
    string step;
    switch(stage){
      case Stage.Begin:step="연결 시도 · 응답 미확인";break;
      case Stage.Socket:case Stage.Authenticating:step=closed?"로그인 인증 완료 전":"로그인 인증 완료 미확인";break;
      case Stage.Authenticated:step="로그인 인증 완료 · 월드 연결 미확인";break;
      case Stage.Realms:step="서버 목록 수신";break;
      case Stage.Connecting:step="월드 연결 시도";break;
      case Stage.World:step=WaitingForWorld?"로그인 성공 · 월드 인증 응답 대기 15초 이상":"월드 연결 · 월드 인증 미확인";break;
      case Stage.WorldAuth:step="월드 인증 완료";break;
      case Stage.Characters:step="캐릭터 목록 수신";break;
      case Stage.Entering:step=characterRoute?"캐릭터 로그인 응답 대기":"캐릭터 로그인 결과 미확인";break;
      case Stage.Entered:step="캐릭터 로그인 완료";break;
      case Stage.Cancelled:step="연결 취소 기록";break;
      case Stage.Expired:step="세션 만료 기록";break;
      case Stage.Failed:step=selectRealm?"로그인 인증 완료 · 월드 선택 대기":
        errorStep+(conversionRequired?" · 게임 표시":" · 실패 응답 기록")+(errorGroup==null?"":" · "+errorGroup);break;
      default:step="결과 미확인";break;
    }
    return "게임 응답  ·  "+route+Environment.NewLine+head+attempt.ToString("HH:mm:ss",CultureInfo.InvariantCulture)+"  ·  "+step+(closed&&stage!=Stage.Entering&&stage!=Stage.Entered&&stage!=Stage.Characters?" · 연결 종료 기록":"");
  }
  internal string Advice(bool bundled){
    if(stage==Stage.Missing)
      return "게임에서 로그인한 직후 F5로 다시 확인하세요. 그래도 기록이 없으면 ‘일반판 찾기’에서 전에 접속한 폴더를 확인하세요.";
    if(stage==Stage.Old||stage==Stage.Unrecognized||stage==Stage.Unavailable)
      return "게임에서 로그인한 직후 F5를 누르세요. 오류가 떴다면 게임 창을 그대로 둔 채 점검하세요.";
    if(where==Destination.External||where==Destination.Different||attempted==Destination.External||attempted==Destination.Different)
      return "접속 기록이 로컬 서버와 다릅니다. 게임을 닫고 ‘게임 설정’에서 실행 파일과 ‘내 서버로 연결’을 확인하세요.";
    if(WaitingForWorld)return "로그인 인증은 끝났습니다. F5 → 월드 지연 조회로 서버가 응답하는지 확인하세요. 기다리는 동안 접속을 반복하지 마세요.";
    if(stage==Stage.Expired)return "세션 만료 기록이 있습니다. 게임을 닫고 런처에서 다시 시작하세요.";
    if(stage==Stage.Cancelled)return "취소된 요청입니다. 다시 로그인한 직후 F5로 확인하세요.";
    if(stage==Stage.Begin)return "게임의 연결 응답 기록이 없습니다. 로그인 서버와 실행한 게임 폴더를 확인하세요.";
    if(stage==Stage.Failed){
      if(selectRealm)return "로그인 인증은 완료됐습니다. 게임에서 서버 목록을 열어 사용할 월드를 선택하세요.";
      if(conversionRequired)return (where==Destination.Match?"이 PC 로그인 포트에 연결한 뒤 Battle.net 계정 요구가 기록됐습니다.":
        "로컬 로그인 서버 연결 미확인 · 게임에서 Battle.net 계정을 요구했습니다.")+
        " 실제 Battle.net 정보는 입력하지 마세요. 게임을 닫고 홈 F5 → 일반판 찾기에서 이 서버에 접속했던 18414 실행 파일을 선택한 뒤 ‘연결 저장’을 누르세요.";
      if(unknownName)return (where==Destination.Match?"이 PC의 로그인 포트에 연결했습니다.":"실제 연결 대상은 확인되지 않았습니다.")+
        " 게임에 저장된 이메일 대신 계정 이름을 입력하고 ‘계정 생성 → 로그인 점검’에서 확인하세요.";
      if(errorGroup=="계정 입력 확인")return "런처에서 만든 계정 이름과 비밀번호를 다시 확인하세요. 계정 정보는 문의에 적지 마세요.";
      if(errorGroup=="이미 접속 중 표시")return "다른 게임 창이나 이전 접속이 남아 있는지 확인한 뒤 다시 시도하세요.";
      if(failureCode=="realm_list_failed")return "로그인 서버에서 서버 목록을 받지 못했습니다. F5에서 서버 목록의 주소와 포트를 확인하세요.";
      if(failureCode=="world_link_failed")return "월드에 연결하지 못했습니다. 서버 목록의 포트와 실제 월드 수신 포트를 확인하세요.";
      if(failureCode=="world_auth_failed")return "월드 인증에 실패했습니다. 월드 지연 조회로 응답을 확인하고, 게임을 닫은 후 다시 로그인하세요.";
      if(failureCode=="character_list_failed")return "캐릭터 목록을 받지 못했습니다. 서버 로그에서 같은 시각의 월드와 캐릭터 DB 오류를 확인하세요.";
      if(failureCode=="character_entry_failed")return "캐릭터 입장에 실패했습니다. 월드 지연 조회와 같은 시각의 월드 로딩 기록을 확인하세요.";
      if(worldFailed||loginPassed)return "로그인 이후의 실패 기록입니다. 월드 포트와 월드 서버 기록을 확인하세요.";
      if(where==Destination.Unknown)return (attempted==Destination.Unknown?"실제 로그인 대상은 확인되지 않았습니다. ":"게임에서 서버에 연결했는지 확인되지 않았습니다. ")+(bundled?"위 ‘일반판 찾기’로 다른 18414 게임을 선택해 보세요.":"실행한 게임 폴더와 화면의 오류 번호를 확인하세요.");
    }
    if(stage==Stage.Authenticating||stage==Stage.Socket||stage==Stage.Failed)
      return (bundled?"위 ‘일반판 찾기’로 보유한 다른 18414 게임을 비교할 수 있습니다.":"실행한 게임 폴더와 런처에서 만든 아이디를 확인하세요.");
    if(stage==Stage.Authenticated||stage==Stage.Realms||stage==Stage.Connecting||stage==Stage.World)
      return "로그인 이후 단계입니다. 서버 목록과 월드가 같은 포트를 쓰는지 확인하세요.";
    return "최근 시도의 기록입니다. 현재 접속 여부는 실시간 지도에서 확인하세요.";
  }
}

// Identify the two original programs and four verified v4 programs. An
// identical filename, build number or file size alone does not prove identity.
static class GameBinary {
  internal enum Kind { Unknown, Other, Bundle32, Bundle64, Original32, Original64 }
  internal static bool Bundled(Kind kind){return kind==Kind.Bundle32||kind==Kind.Bundle64;}
  internal static bool Alternative(Kind kind){return kind!=Kind.Unknown&&!Bundled(kind);}
  // The stock x86 launcher delegates to a sibling Wow-64.exe by default.
  // Do not send its switch to a different executable or a custom client.
  internal static string LaunchArguments(string file,Kind kind){
    return kind==Kind.Original32&&String.Equals(Path.GetFileName(file),"Wow.exe",StringComparison.OrdinalIgnoreCase)
      ?"-noautolaunch64bit":"";
  }
  internal static System.Diagnostics.ProcessStartInfo LaunchInfo(string file){
    string path=Path.GetFullPath(file);
    var kind=String.Equals(Path.GetFileName(path),"Wow.exe",StringComparison.OrdinalIgnoreCase)?Inspect(path):Kind.Unknown;
    return new System.Diagnostics.ProcessStartInfo(path,LaunchArguments(path,kind)){
      WorkingDirectory=Path.GetDirectoryName(path),UseShellExecute=true
    };
  }
  internal static Kind Inspect(string file){
    string ignored;
    return Identify(file,false,out ignored);
  }
  // Only fingerprint other builds on an explicit search for alternatives.
  // The normal F5 check retains its length filter.
  internal static Kind Identify(string file,bool compare,out string fingerprint){
    fingerprint=null;
    try{
      var info=new FileInfo(file);
      SafeFiles.NoLinks(info.DirectoryName,info.FullName);
      bool knownLength=info.Length==20915760||info.Length==13154864;
      if(!knownLength&&(!compare||info.Length==0||info.Length>32*1024*1024))return Kind.Other;
      fingerprint=ServerFiles.Hash(file);
      if(!knownLength)return Kind.Other;
      switch(fingerprint){
        case "2767411F0EF18BEDDD104AFF73323029714463DFA0F8BA07E09DA27248C96246":return Kind.Original64;
        case "16FED3C2E5FF7DD260B213251C393DFF8635D8AB43D9558871B8B2D1D715C45D":return Kind.Original32;
        case "2BD6074BA70FA59703F358B75D08D8554A9E7DD9B3AFEBE1EA480DB988F37256":
        case "D103CBBDBA990174ACECBADB29B4D68C1E27B5E395B902EE3737C907E2912C15":return Kind.Bundle64;
        case "A750BE1F3ED673D0DB54695676948186F50EB34830DD080E7AE302F2D3E90C32":
        case "12E14EE5F5FAC2E9FF7374C4C34F7F43988D30E0AC9ACBD2DB8AACECA69A1AF6":return Kind.Bundle32;
        default:return Kind.Other;
      }
    }catch(Exception){return Kind.Unknown;}
  }
  internal static string Comparison(string selected,string candidate){
    if(String.IsNullOrEmpty(selected)||String.IsNullOrEmpty(candidate))return "파일 비교 불가";
    return selected==candidate?"현재와 같은 파일":"현재와 다른 파일";
  }
  internal static string Summary(Kind kind){
    if(kind==Kind.Original64||kind==Kind.Original32)return "18414 원본과 동일 · "+(kind==Kind.Original64?"64":"32")+"비트";
    return kind==Kind.Bundle64?"설치 ZIP과 동일 · 64비트":kind==Kind.Bundle32?"설치 ZIP과 동일 · 32비트":
      kind==Kind.Other?"다른 실행 파일 · 호환 여부 미확인":"확인 불가";
  }
}
