using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

// The supplied 18414 ZIP contains two independent connection settings.
// Inspect both without logging the contents of the user's Config.wtf.
sealed class GameConnection {
  static readonly Regex Lines=new Regex(
    @"^[ \t]*SET[ \t]+(?<name>realmlist|portal)(?:[ \t]+|(?=""))(?:""(?<v>[^""\r\n]*)""|(?<v>[^""\s]+))(?<rest>[^\r\n]*)(?<end>\r?\n|$)",
    RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.Multiline);
  static readonly Regex Endpoint=new Regex(@"^[ \t]*SET[ \t]+(?:realmlist|portal)(?=[ \t""\r\n]|$)",
    RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.Multiline);
  internal string Address;
  string localPortal;
  internal bool VendorPortal,VendorRealm,OtherPortal,EmptyPortal,Conflicting;
  internal bool HasPortal {get{return EmptyPortal||ExternalPortal||localPortal!=null;}}
  // Explicit server changes only. Preserve inline user comments.
  internal static string ClearPortals(string text){
    return Lines.Replace(text,m=>{
      if(!m.Groups["name"].Value.Equals("portal",SafeFiles.Ci))return m.Value;
      string note=m.Groups["rest"].Value;
      return note.Trim().Length==0?"":note+m.Groups["end"].Value;
    });
  }
  internal bool ExternalPortal {get{return VendorPortal||OtherPortal;}}
  internal static bool IsSF(string file){
    return !string.IsNullOrEmpty(file)&&Path.GetFileName(file).StartsWith("Wow-SF",SafeFiles.Ci);
  }
  static bool Vendor(string value) {
    return value.Equals("logon.stormforge.gg:1118",SafeFiles.Ci)||value.Equals("logon.stormforge.gg",SafeFiles.Ci);
  }
  static bool Loopback(string value) {
    if(string.IsNullOrEmpty(value))return false;
    var parts=value.Split(':');
    if(!ServerRuntime.Local(parts[0]))return false;
    if(parts.Length==1)return true;
    int p;
    return parts.Length==2&&int.TryParse(parts[1],out p)&&p>=1&&p<=65535&&parts[1]==p.ToString();
  }
  static bool Plain(Match m){
    string tail=m.Groups["rest"].Value.TrimStart();
    return tail.Length==0||tail.StartsWith("#")||tail.StartsWith(";")||tail.StartsWith("//");
  }
  internal static string CleanLocalPortal(string text) {
    return Lines.Replace(text,m=>{
      string value=m.Groups["v"].Value.Trim();
      if(!m.Groups["name"].Value.Equals("portal",SafeFiles.Ci)||!Plain(m)||(value.Length!=0&&!Vendor(value)))return m.Value;
      string rest=m.Groups["rest"].Value;
      return rest.Trim().Length==0?"":rest+m.Groups["end"].Value;
    });
  }
  internal static GameConnection Parse(string text){
    var info=new GameConnection();
    var matches=Lines.Matches(text);
    // Never offer a silent interpretation of a malformed second SET line.
    if(matches.Count!=Endpoint.Matches(text).Count)info.Conflicting=true;
    foreach(Match m in matches){
      string value=m.Groups["v"].Value.Trim();
      if(!Plain(m))info.Conflicting=true;
      if(m.Groups["name"].Value.Equals("portal",SafeFiles.Ci)){
        if(Vendor(value))info.VendorPortal=true;
        else if(value.Length==0)info.EmptyPortal=true;
        else{
          if(!Loopback(value))info.OtherPortal=true;
          else {
            if(info.localPortal!=null&&!info.localPortal.Equals(value,SafeFiles.Ci))info.Conflicting=true;
            info.localPortal=value;
          }
        }
      }else{
        if(info.Address!=null&&!info.Address.Equals(value,SafeFiles.Ci))info.Conflicting=true;
        info.Address=value;
        if(Vendor(value))info.VendorRealm=true;
      }
    }
    return info;
  }
  internal static GameConnection Read(string file){
    return Parse(TuningKeys.ClientText(file));
  }
  static bool Matches(string address,int port){
    if(string.IsNullOrEmpty(address)||port<1||port>65535)return false;
    return (ServerRuntime.Local(address)&&port==3724)||
      address.Equals("127.0.0.1:"+port,SafeFiles.Ci)||address.Equals("localhost:"+port,SafeFiles.Ci);
  }
  internal bool Local(int port){
    return !EmptyPortal&&!ExternalPortal&&!Conflicting&&Matches(Address,port)&&(localPortal==null||Matches(localPortal,port));
  }
  internal bool CanFix(int port){
    return port>=1&&port<=65535&&(CanRepair||
      (!Conflicting&&!ExternalPortal&&localPortal==null&&Loopback(Address)&&!Local(port)));
  }
  internal bool SameTarget(GameConnection other){
    return string.Equals(Address,other.Address,SafeFiles.Ci)&&VendorPortal==other.VendorPortal&&EmptyPortal==other.EmptyPortal&&
      VendorRealm==other.VendorRealm&&OtherPortal==other.OtherPortal&&Conflicting==other.Conflicting&&
      string.Equals(localPortal,other.localPortal,SafeFiles.Ci);
  }
  internal bool CanRepair {
    get {return !Conflicting&&!OtherPortal&&localPortal==null&&(VendorPortal||VendorRealm||EmptyPortal)&&
      (string.IsNullOrEmpty(Address)||VendorRealm||Loopback(Address));}
  }
  static string Describe(string value,int port){
    if(value==null)return "없음";
    if(value.Length==0)return "빈 값";
    if(Vendor(value))return "설치본 주소 남음";
    if(!Loopback(value))return "다른 주소";
    return port<1||port>65535?"이 PC · 포트 미확인":
      Matches(value,port)?"이 PC · "+port+"번 일치":"이 PC · 포트 다름";
  }
  // Diagnostics only. Do not copy real hostnames or arbitrary configuration.
  // Only used when automatic local setup actually failed. An intentionally
  // selected external server or a cancelled prompt is not a routing error.
  internal T MarkRouteFault<T>(T error,int port) where T:Exception{
    string problem=Fault(port);
    if(problem!=null)error.Data[typeof(GameConnection)]=problem;
    return error;
  }
  internal string Fault(int port){
    if(Conflicting||port<1||port>65535)return null;
    if(EmptyPortal||ExternalPortal||(localPortal!=null&&!Matches(localPortal,port)))return "portal_left";
    return !string.IsNullOrWhiteSpace(Address)&&!Matches(Address,port)?"realm_wrong":null;
  }
  internal string RouteReport(int port,bool localView=false){
    string file=localView?@"WTF\Config.wtf  ·  ":"";
    if(Conflicting)return file+"realmlist / portal  ·  형식 또는 중복 설정 확인 필요";
    string portal=OtherPortal?"다른 주소":VendorPortal?"설치본 주소 남음":EmptyPortal?"빈 값":Describe(localPortal,port);
    // Report only the literal loopback used by the launcher. Do not print
    // hosts, arbitrary ports, alternate addresses or any other file values.
    bool loopback=Address=="127.0.0.1"||(Address=="127.0.0.1:"+port&&Matches(Address,port));
    return file+"realmlist  ·  "+(localView&&loopback?"127.0.0.1 · ":"")+Describe(Address,port)+"     /     portal  ·  "+portal;
  }
  // The rebuilder can also supply these two optional files. A conflicting
  // line is evidence about a file, never about which endpoint was used.
  // No installation, startup or monitoring code depends on this check.
  const string Once=@"WTF\RunOnce.wtf", KoreanList=@"Data\koKR\realmlist.wtf";
  static string ExtraIssue(string folder,string part,int port){
    try{
      var path=SafeFiles.Under(folder,part);
      SafeFiles.NoLinks(folder,path);
      string text;
      using(var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
        if(input.Length>65536)return "확인 불가";
        var bytes=new byte[(int)input.Length];
        for(int pos=0;pos<bytes.Length;){
          int n=input.Read(bytes,pos,bytes.Length-pos);
          if(n==0)return "확인 불가";
          pos+=n;
        }
        if(input.Length!=bytes.Length)return "확인 불가";
        text=new System.Text.UTF8Encoding(false,true).GetString(bytes).TrimStart('\uFEFF');
      }
      if(text.Contains("\0"))return "확인 불가";
      var extra=Parse(text);
      if(extra.Conflicting)return "형식 또는 중복 확인 필요";
      if(extra.ExternalPortal)return "다른 주소";
      if(extra.EmptyPortal)return "portal 빈 값";
      if(extra.localPortal!=null&&!Matches(extra.localPortal,port))return "포트 다름";
      if(extra.Address==null||Matches(extra.Address,port))return null;
      return Describe(extra.Address,port);
    }catch(FileNotFoundException){return null;}
    catch(DirectoryNotFoundException){return null;}
    catch(Exception){return "확인 불가";}
  }
  internal static string AuxiliaryReport(string file,int port,bool localView=false){
    if(port<1||port>65535)return "";
    string folder=Path.GetDirectoryName(file);
    var notes=new System.Collections.Generic.List<string>();
    foreach(string part in new[]{Once,KoreanList}){
      string issue=ExtraIssue(folder,part,port);
      if(issue!=null)notes.Add((localView?part:part==Once?"첫 실행 설정":"한국어 보조 설정")+" · "+issue);
    }
    return notes.Count==0?"":"\n"+string.Join(" / ",notes)+" · 적용 여부 미확인";
  }
  internal string Summary(int port){
    if(Conflicting)return "여러 접속 설정이 달라 확인 필요";
    if(port<1||port>65535)return "서버 로그인 포트 확인 불가";
    if(CanRepair)return "게임 시작 시 이 PC로 접속 주소 변경";
    if(CanFix(port))return "로그인 포트 다름 · 게임 시작 시 자동 적용";
    if(localPortal!=null&&!Matches(localPortal,port))return "이 PC의 접속 포트 확인 필요";
    if(ExternalPortal)return "다른 서버 주소가 남아 있습니다. 게임 설정을 확인하세요.";
    if(string.IsNullOrEmpty(Address))return "접속 주소 미설정";
    return Local(port)?"로컬 주소 설정   "+Address:Loopback(Address)?"로그인 포트 확인 필요":"외부 접속 주소 설정";
  }
  internal static string ErrorFiles(string file){
    try{
      var folder=new DirectoryInfo(Path.Combine(Path.GetDirectoryName(file),"Errors"));
      var last=folder.EnumerateFiles().Where(f=>new[]{".txt",".dmp",".log"}.Contains(f.Extension,StringComparer.OrdinalIgnoreCase))
        .OrderByDescending(f=>f.LastWriteTimeUtc).FirstOrDefault();
      return last==null?"Errors 폴더에 오류 기록 파일 없음":
        "Errors 폴더의 최근 기록    "+last.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss")+"  ·  원인은 내용 확인 필요";
    }catch(DirectoryNotFoundException){return "게임 Errors 폴더 없음";}
    catch(IOException){}catch(UnauthorizedAccessException){}
    return "게임 오류 파일 확인 불가";
  }
}
