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
  internal bool VendorPortal,VendorRealm,OtherPortal,Conflicting;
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
  internal static string RemoveVendorPortal(string text) {
    return Lines.Replace(text,m=>{
      if(!m.Groups["name"].Value.Equals("portal",SafeFiles.Ci)||!Vendor(m.Groups["v"].Value.Trim())||!Plain(m))return m.Value;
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
        else if(value.Length>0){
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
    return Parse(WorldOptions.Read(Path.Combine(Path.GetDirectoryName(file),@"WTF\Config.wtf")));
  }
  static bool Matches(string address,int port){
    if(string.IsNullOrEmpty(address)||port<1||port>65535)return false;
    return (ServerRuntime.Local(address)&&port==3724)||
      address.Equals("127.0.0.1:"+port,SafeFiles.Ci)||address.Equals("localhost:"+port,SafeFiles.Ci);
  }
  internal bool Local(int port){
    return !ExternalPortal&&!Conflicting&&Matches(Address,port)&&(localPortal==null||Matches(localPortal,port));
  }
  internal bool CanFix(int port){
    return port>=1&&port<=65535&&(CanRepair||
      (!Conflicting&&!ExternalPortal&&localPortal==null&&Loopback(Address)&&!Local(port)));
  }
  internal bool SameTarget(GameConnection other){
    return string.Equals(Address,other.Address,SafeFiles.Ci)&&VendorPortal==other.VendorPortal&&
      VendorRealm==other.VendorRealm&&OtherPortal==other.OtherPortal&&Conflicting==other.Conflicting&&
      string.Equals(localPortal,other.localPortal,SafeFiles.Ci);
  }
  internal bool CanRepair {
    get {return !Conflicting&&!OtherPortal&&localPortal==null&&(VendorPortal||VendorRealm)&&
      (string.IsNullOrEmpty(Address)||VendorRealm||Loopback(Address));}
  }
  internal string Summary(int port){
    if(Conflicting)return "여러 접속 설정이 달라 확인 필요";
    if(port<1||port>65535)return "서버 로그인 포트 확인 불가";
    if(CanRepair)return "SF 접속 설정 남음 · 게임 시작 시 자동 적용";
    if(CanFix(port))return "로그인 포트 다름 · 게임 시작 시 자동 적용";
    if(localPortal!=null&&!Matches(localPortal,port))return "로컬 portal 포트 확인 필요";
    if(ExternalPortal)return "외부 portal 설정 있음 · 로컬 연결 확인 필요";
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
