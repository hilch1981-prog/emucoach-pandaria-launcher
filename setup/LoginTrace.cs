using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

// 18414 writes Logs\connection.log in the game folder. This is a local,
// on-demand observation, never an authorization decision or a network probe.
// Only fixed vocabulary and a parsed local timestamp may reach the clipboard.
sealed class LoginTrace {
  enum Stage { Missing, Unavailable, Unrecognized, Old, Begin, Socket, Authenticating, Failed,
    Authenticated, Realms, Connecting, World, WorldAuth, Characters, Cancelled, Expired }
  enum Destination { Unknown, Match, Different, External, Loopback }
  Stage stage=Stage.Missing;
  Destination where;
  DateTime attempt,latest;
  bool closed,badOrder,loginPassed,worldFailed,earlyError;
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
    if(stage==Stage.WorldAuth||stage==Stage.Characters)list.Add("world_ok");
    if(stage==Stage.Characters)list.Add("characters");
    if(stage==Stage.Expired)list.Add("expired");
    if(stage==Stage.Failed)list.Add(worldFailed?"world_failed":earlyError?"before_auth":"login_failed");
    if(closed&&list.Count==0)list.Add("unclear");
    return list.ToArray();
  }
  const int MaxBytes=65536;
  static readonly Regex State=new Regex(
    @"\A(?<at>\d{1,2}/\d{1,2} \d{1,2}:\d{2}:\d{2}(?:\.\d{1,3})?)\s+(?:"+
    @"LOGIN: state: (?<login>[A-Z_0-9]+) result: (?<result>[A-Z_0-9]+)(?:\s+(?<endpoint>\S+))?|"+
    @"ClientConnection (?<action>Initiating|Completed): (?<op>COP_[A-Z_]+) code=(?<code>[A-Z0-9_]+)(?: result=(?<success>TRUE|FALSE))?)\s*\z",
    RegexOptions.CultureInvariant);
  static readonly string[] Formats={"yyyy M/d H:mm:ss.FFF","yyyy M/d H:mm:ss"};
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
    var r=new LoginTrace{stage=Stage.Unrecognized};
    foreach(string row in text.Split('\n')){
      if(row.Length>1024)continue;
      var m=State.Match(row.TrimEnd('\r'));
      if(!m.Success)continue;
      var at=Stamp(m.Groups["at"].Value,now);
      if(at==DateTime.MinValue)continue;
      var key=m.Groups["login"].Value;
      bool begin=key=="LOGIN_STATE_CONNECTING";
      // A new attempt cannot borrow a successful destination or state from
      // an earlier attempt, even if both were made during the same second.
      if(begin||key=="RESPONSE_CONNECTED"&&(r.closed||r.stage!=Stage.Begin)){
        r=new LoginTrace{attempt=at,latest=at,stage=Stage.Begin};
      }
      if(r.attempt==DateTime.MinValue)continue;
      if(at<r.latest){r.badOrder=true;continue;}
      r.latest=at;
      if(key=="LOGIN_STATE_DISCONNECTED"){
        if(m.Groups["result"].Value!="LOGIN_OK"&&!r.closed&&r.stage!=Stage.Cancelled&&r.stage!=Stage.Expired&&r.stage!=Stage.Failed){
          r.earlyError=!r.loginPassed&&(r.stage==Stage.Socket||r.stage==Stage.Authenticating);
          r.worldFailed=r.loginPassed;
          r.stage=Stage.Failed;
        }
        r.closed=true;continue;
      }
      // If the start of a later login was lost, don't attach its events to
      // an earlier, completed session. A fresh CONNECTING clears this state.
      if(r.closed){
        if(key.Length!=0)r.badOrder=true;
        continue;
      }
      bool progress=key=="LOGIN_STATE_AUTHENTICATING"||key=="LOGIN_STATE_HANDSHAKING"||key=="LOGIN_STATE_CHECKINGVERSIONS";
      if(progress&&r.stage!=Stage.Begin&&r.stage!=Stage.Socket&&r.stage!=Stage.Authenticating)r.badOrder=true;
      if(key.Length!=0){
        if(m.Groups["result"].Value!="LOGIN_OK"){r.worldFailed=r.loginPassed;r.stage=Stage.Failed;continue;}
        if(begin)continue;
        if(key=="RESPONSE_CONNECTED"){
          r.where=Target(m.Groups["endpoint"].Value,port);
          r.stage=Stage.Socket;
        }else if(key=="LOGIN_STATE_AUTHENTICATED"){r.loginPassed=true;r.stage=Stage.Authenticated;}
        else if(progress)r.stage=Stage.Authenticating;
        continue;
      }
      string op=m.Groups["op"].Value,code=m.Groups["code"].Value;
      if(m.Groups["action"].Value=="Initiating"){
        if(op=="COP_CONNECT")r.stage=Stage.Connecting;
        continue;
      }
      bool ok=m.Groups["success"].Value=="TRUE";
      if(m.Groups["success"].Value=="FALSE"){
        r.worldFailed=op=="COP_CONNECT"||op=="COP_AUTHENTICATE"||op=="COP_GET_CHARACTERS";
        r.stage=code=="RESPONSE_CANCELLED"?Stage.Cancelled:code=="AUTH_SESSION_EXPIRED"?Stage.Expired:Stage.Failed;
      }else if(ok){
        if(op=="COP_GET_REALMS"&&code=="REALM_LIST_SUCCESS")r.stage=Stage.Realms;
        else if(op=="COP_CONNECT"&&code=="RESPONSE_CONNECTED")r.stage=Stage.World;
        else if(op=="COP_AUTHENTICATE"&&code=="AUTH_OK")r.stage=Stage.WorldAuth;
        else if(op=="COP_GET_CHARACTERS"&&code=="44")r.stage=Stage.Characters;
      }
    }
    if(r.attempt!=DateTime.MinValue&&(r.attempt<now.AddMinutes(-15)||r.attempt<since))
      return new LoginTrace{stage=Stage.Old};
    return r.badOrder?new LoginTrace{stage=Stage.Unrecognized}:r;
  }
  internal static LoginTrace Read(string file,DateTime now,DateTime since,int port){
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
        return Parse(text.TrimStart('\uFEFF'),now,since,port);
      }
    }catch(FileNotFoundException){return new LoginTrace();}
    catch(DirectoryNotFoundException){return new LoginTrace();}
    catch(Exception){return new LoginTrace{stage=Stage.Unavailable};}
  }
  internal string Report(){
    const string head="게임 접속 기록  ·  ";
    switch(stage){
      case Stage.Missing:return head+"기록 없음";
      case Stage.Unavailable:return head+"읽기 불가";
      case Stage.Unrecognized:return head+"최근 시도 미확인";
      case Stage.Old:return head+"이전 기록 제외";
    }
    string route=where==Destination.Match?"이 PC 로그인 포트 일치":
      where==Destination.Different?"이 PC의 다른 포트":where==Destination.External?"로컬 설정과 다른 주소":
      where==Destination.Loopback?"이 PC · 포트 미확인":"대상 미확인";
    string step;
    switch(stage){
      case Stage.Begin:step="연결 시도 · 응답 미확인";break;
      case Stage.Socket:case Stage.Authenticating:step=closed?"로그인 인증 완료 전":"로그인 인증 완료 미확인";break;
      case Stage.Authenticated:step="로그인 인증 완료 · 월드 연결 미확인";break;
      case Stage.Realms:step="서버 목록 수신";break;
      case Stage.Connecting:step="월드 연결 시도";break;
      case Stage.World:step="월드 연결 · 월드 인증 미확인";break;
      case Stage.WorldAuth:step="월드 인증 완료";break;
      case Stage.Characters:step="캐릭터 목록 수신";break;
      case Stage.Cancelled:step="연결 취소 기록";break;
      case Stage.Expired:step="세션 만료 기록";break;
      default:step="실패 응답 기록";break;
    }
    return "게임 응답  ·  "+route+Environment.NewLine+head+attempt.ToString("HH:mm:ss",CultureInfo.InvariantCulture)+"  ·  "+step+(closed?" · 연결 종료 기록":"");
  }
  internal string Advice(bool bundled){
    if(stage==Stage.Old||stage==Stage.Unrecognized||stage==Stage.Missing||stage==Stage.Unavailable)
      return "게임에서 로그인한 직후 F5를 누르세요. 기록이 없으면 실제 접속 단계를 알 수 없습니다.";
    if(where==Destination.External||where==Destination.Different)
      return "접속 기록이 로컬 서버와 다릅니다. 게임을 닫고 ‘게임 설정’에서 실행 파일과 ‘내 서버로 연결’을 확인하세요.";
    if(stage==Stage.Expired)return "세션 만료 기록이 있습니다. 게임을 닫고 런처에서 다시 시작하세요.";
    if(stage==Stage.Cancelled)return "취소된 요청입니다. 다시 로그인한 직후 F5로 확인하세요.";
    if(stage==Stage.Begin)return "게임의 연결 응답 기록이 없습니다. 로그인 서버와 실행한 게임 폴더를 확인하세요.";
    if(stage==Stage.Authenticating||stage==Stage.Socket||stage==Stage.Failed)
      return (bundled?"게임 설정 → 일반판 찾기로 보유한 다른 18414 게임을 비교할 수 있습니다.":"실행한 게임 폴더와 런처에서 만든 아이디를 확인하세요.");
    if(stage==Stage.Authenticated||stage==Stage.Realms||stage==Stage.Connecting||stage==Stage.World)
      return "로그인 이후 단계입니다. 서버 목록과 월드가 같은 포트를 쓰는지 확인하세요.";
    return "최근 시도의 기록입니다. 현재 접속 여부는 실시간 지도에서 확인하세요.";
  }
}

// Match only the four executables present in the verified v4 archive. An
// identical filename, build number or file size alone does not prove identity.
static class GameBinary {
  internal enum Kind { Unknown, Other, Bundle32, Bundle64 }
  internal static Kind Inspect(string file){
    try{
      var info=new FileInfo(file);
      SafeFiles.NoLinks(info.DirectoryName,info.FullName);
      if(info.Length!=20915760&&info.Length!=13154864)return Kind.Other;
      switch(ServerFiles.Hash(file)){
        case "2BD6074BA70FA59703F358B75D08D8554A9E7DD9B3AFEBE1EA480DB988F37256":
        case "D103CBBDBA990174ACECBADB29B4D68C1E27B5E395B902EE3737C907E2912C15":return Kind.Bundle64;
        case "A750BE1F3ED673D0DB54695676948186F50EB34830DD080E7AE302F2D3E90C32":
        case "12E14EE5F5FAC2E9FF7374C4C34F7F43988D30E0AC9ACBD2DB8AACECA69A1AF6":return Kind.Bundle32;
        default:return Kind.Other;
      }
    }catch(Exception){return Kind.Unknown;}
  }
  internal static string Summary(Kind kind){
    return kind==Kind.Bundle64?"설치 ZIP과 동일 · 64비트":kind==Kind.Bundle32?"설치 ZIP과 동일 · 32비트":
      kind==Kind.Other?"다른 실행 파일 · 호환 여부 미확인":"확인 불가";
  }
}
