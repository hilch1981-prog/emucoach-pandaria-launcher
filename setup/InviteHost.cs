using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Net.NetworkInformation;
using System.Globalization;

static partial class RealmRoute {
  internal static string HostFile(string root){return SafeFiles.Under(root,@"KO_Patch\invite-ip.txt");}
  internal static string Requested(string root){
    string ip=ServerChoice.Read(root,HostFile(root));
    if(ip==""||ip=="127.0.0.1"||ServerChoice.V4(ip))return ip;
    throw new IOException("내 서버 초대 주소를 확인하세요.");
  }
  internal static string Invitation(string ip,int port){
    if(!ServerChoice.V4(ip)||port<1||port>65535)throw new InvalidDataException("초대할 IPv4와 로그인 포트를 확인하세요.");
    return ip+":"+port.ToString(CultureInfo.InvariantCulture);
  }
  internal static void Queue(string root,string ip){
    if(ip!="127.0.0.1"&&!ServerChoice.V4(ip))throw new InvalidDataException("IPv4 주소만 입력하세요. 포트는 서버 설정에서 읽습니다.");
    string f=HostFile(root);
    SafeFiles.NoLinks(root,f);
    new Snapshot(root,null).Replace(f,Encoding.ASCII.GetBytes(ip));
    if(Requested(root)!=ip)throw new IOException("예약 저장을 확인하지 못했습니다.");
  }
  internal static bool PublicV4(string ip){
    if(!ServerChoice.V4(ip))return false;
    byte[] b=IPAddress.Parse(ip).GetAddressBytes();
    return b[0]!=10&&!(b[0]==172&&b[1]>=16&&b[1]<=31)&&!(b[0]==192&&b[1]==168)&&
      !(b[0]==100&&b[1]>=64&&b[1]<=127)&&!(b[0]==198&&(b[1]==18||b[1]==19))&&
      !(b[0]==192&&b[1]==0&&(b[2]==0||b[2]==2))&&!(b[0]==198&&b[1]==51&&b[2]==100)&&!(b[0]==203&&b[1]==0&&b[2]==113);
  }
  // Called only by the IPv4 lookup button. No server, account or client details are sent.
  internal static string PublicAddress(){
    var req=(HttpWebRequest)WebRequest.Create("https://api.ipify.org/");
    req.AllowAutoRedirect=false;req.Timeout=req.ReadWriteTimeout=7000;req.KeepAlive=false;
    using(var resp=(HttpWebResponse)req.GetResponse()){
      if(resp.StatusCode!=HttpStatusCode.OK||resp.ContentLength>64)throw new IOException();
      using(var s=resp.GetResponseStream()){
        byte[] b=new byte[65];int pos=0,n;
        while(pos<b.Length&&(n=s.Read(b,pos,b.Length-pos))>0)pos+=n;
        var ip=Encoding.ASCII.GetString(b,0,pos).Trim();
        if(pos>=b.Length||!PublicV4(ip))throw new IOException();
        return ip;
      }
    }
  }
  internal static bool Wildcard(ServerRuntime rt){
    return ServerFiles.Value(rt.Login,"BindIP","")=="0.0.0.0"&&rt.Get("BindIP")=="0.0.0.0";
  }
  internal static void CheckShare(ServerRuntime rt){
    if(rt.Problem!=null||rt.WorldProblem!=null||Id(rt)<=0||rt.Auth.Port<1||rt.World.Port<1)
      throw new IOException("서버 설정과 로그인·월드 포트를 확인하세요.");
    if(!Wildcard(rt))throw new IOException("두 서버의 BindIP가 모두 0.0.0.0일 때만 초대를 지원합니다. 수신 설정은 자동 변경하지 않습니다.");
  }
  // Single 8.1 realm only. Never interpolate arbitrary strings into an SQL statement.
  static string HostRead(LocalDatabase db,int id,bool locked,out int port){
    var rows=db.Query("SELECT id,gamebuild,port,HEX(address),IF(server_remote_path IS NULL OR server_remote_path='',1,0) FROM auth.realmlist ORDER BY id LIMIT 2"+(locked?" FOR UPDATE":""),2);
    var f=rows.Count==1?rows[0].Split('\t'):new string[0];
    if(id<1||f.Length!=5||f[0]!=id.ToString(CultureInfo.InvariantCulture)||f[1]!="18414"||f[4]!="1"||
       !int.TryParse(f[2],out port)||port<1||port>65535||f[3].Length>30||f[3].Length%2!=0)
      throw new IOException("기본 8.1 단일 서버 목록만 변경할 수 있습니다.");
    var host=Encoding.ASCII.GetString(Enumerable.Range(0,f[3].Length/2).Select(i=>Convert.ToByte(f[3].Substring(i*2,2),16)).ToArray());
    if(host!="127.0.0.1"&&host!="localhost"&&!ServerChoice.V4(host))throw new IOException("사용자 지정 월드 주소를 유지했습니다. 기본 IPv4 구성만 지원합니다.");
    return host;
  }
  static string Rewrite(int id,string from,int p,string to,int next){
    if(id<1||p<1||p>65535||next<1||next>65535||new[]{from,to}.Any(v=>v!="localhost"&&v!="127.0.0.1"&&!ServerChoice.V4(v)))
      throw new InvalidDataException("월드 주소 또는 포트 오류");
    return "UPDATE auth.realmlist SET address='"+to+"',port="+next+" WHERE id="+id+" AND gamebuild=18414 AND BINARY address='"+from+"' AND port="+p+
      " AND (server_remote_path IS NULL OR server_remote_path='')";
  }
  internal static string CurrentHost(ServerRuntime rt,out int port){
    if(!rt.Sql.Ready||rt.Problem!=null)throw new IOException("DB 실행 후 확인할 수 있습니다.");
    using(var db=new LocalDatabase(rt,false))return HostRead(db,Id(rt),false,out port);
  }
  internal static string VerifiedInvite(ServerRuntime rt,string ip){
    rt.Reload(true);rt.Poll();CheckShare(rt);
    int port;
    if(!rt.Ready||rt.Conflict||rt.Issue!=null)throw new IOException("세 서버가 모두 켜진 뒤 초대 주소를 복사하세요.");
    var listeners=IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners();
    if(new[]{rt.Auth.Port,rt.World.Port}.Any(p=>!listeners.Any(x=>x.Port==p&&x.Address.Equals(IPAddress.Any))))
      throw new IOException("로그인과 월드의 전체 IPv4 수신을 확인하지 못했습니다.");
    if(CurrentHost(rt,out port)!=ip||port!=rt.World.Port||Requested(rt.Root)!=ip)
      throw new IOException("초대 주소 적용 후 서버를 다시 켜고 주소와 포트를 확인하세요.");
    return Invitation(ip,rt.Auth.Port);
  }
  internal static bool PrepareHost(ServerRuntime rt,string ip,Func<string,bool> allow){
    int id=Id(rt),p=rt.World.Port,oldPort,currentPort,pid=rt.Sql.Pid;
    DateTime start=rt.Sql.Since;
    if(ip!="127.0.0.1")CheckShare(rt);
    string previous=CurrentHost(rt,out oldPort);
    if(previous==ip&&oldPort==p)return true;
    if(!allow("로그인 후 게임에 안내할 월드 주소를 변경합니다.\n\n현재   "+previous+":"+oldPort+"\n변경   "+ip+":"+p+
      "\n\n기존 값을 백업한 뒤 이 주소로 서버를 시작할까요?\n취소하면 로그인과 월드를 시작하지 않습니다."))return false;
    using(var db=new LocalDatabase(rt,true)){
      Verify(rt,db,id,p,pid,start);
      db.RequireTables("auth","realmlist");
      db.Exec("SET TRANSACTION ISOLATION LEVEL SERIALIZABLE; START TRANSACTION");
      if(HostRead(db,id,true,out currentPort)!=previous||currentPort!=oldPort||Requested(rt.Root)!=ip)
        throw new IOException("초대 설정이 바뀌었습니다. 다시 확인하세요.");
      string path=SafeFiles.Under(rt.Root,@"KO_Patch\backup\RealmHost\"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,8)+".sql");
      SafeFiles.NoLinks(rt.Root,path);
      var restore=Encoding.ASCII.GetBytes("-- Restore only while login and world are offline.\r\n"+Rewrite(id,ip,p,previous,oldPort)+";\r\n");
      SafeFiles.Atomic(path,restore);
      if(!File.ReadAllBytes(path).SequenceEqual(restore))throw new IOException("월드 주소 백업을 확인하지 못했습니다.");
      if(db.One(Rewrite(id,previous,oldPort,ip,p)+"; SELECT ROW_COUNT()")!="1"||HostRead(db,id,true,out currentPort)!=ip||currentPort!=p)
        throw new IOException("월드 주소 변경을 확인하지 못했습니다.");
      Verify(rt,db,id,p,pid,start);
      if(ip!="127.0.0.1")CheckShare(new ServerRuntime(rt.Root));
      db.Commit();
      if(HostRead(db,id,false,out currentPort)!=ip||currentPort!=p)throw new IOException("저장된 월드 주소 재확인에 실패했습니다.");
      rt.Log("월드 주소 변경 확인 · 백업 KO_Patch\\backup\\RealmHost\\"+Path.GetFileName(path));
    }
    return true;
  }
}