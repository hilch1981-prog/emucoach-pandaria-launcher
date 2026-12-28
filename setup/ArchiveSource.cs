using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Threading;

// Public installation media supplied by the operator. Neither a web view nor a login
// cookie is used. The trusted digest belongs to Package, never to the HTTP response.
static class ArchiveSource {
  static string DriveId(Package p) {
    if(p==Package.Server)return "1XmeN7EIF3_epwv0sPWY9dZhYzDOesZvC";
    if(p==Package.World)return "1aMwB8IO3oS4BH5cusIJdWshpmE03NzpY";
    if(p==Package.Client)return "1lixmTtMqvmJQpQgtEjpXddrwBfx_oyAm";
    throw new ArgumentException("지원하지 않는 설치 파일입니다.");
  }
  internal static string Cache(string parent){return SafeFiles.Under(parent,"Pandaria-Downloads");}
  static string Partial(Package p,string parent){
    return SafeFiles.Under(Cache(parent),p.Name+"."+p.Digest.Substring(0,12)+".part");
  }
  internal static long Remaining(Package p,string parent){
    if(p.Size(SafeFiles.Under(Cache(parent),p.Name)))return 0;
    var file=new FileInfo(Partial(p,parent));
    return file.Exists&&file.Length<=p.Bytes?p.Bytes-file.Length:p.Bytes;
  }
  internal static string Local(Package p,string parent,string root) {
    foreach(string dir in new[]{parent,Cache(parent)}) {
      string f=SafeFiles.Under(dir,p.Name);
      if(p.Size(f))return f;
    }
    return Discovery.Archive(p,root);
  }
  internal static bool Allowed(Uri u) {
    return u.IsAbsoluteUri && u.Scheme==Uri.UriSchemeHttps && u.IsDefaultPort && u.UserInfo.Length==0 &&
      (u.Host=="drive.usercontent.google.com" || u.Host=="drive.google.com" ||
       u.Host.EndsWith(".googleusercontent.com",StringComparison.OrdinalIgnoreCase));
  }
  internal static bool ValidRange(int status,string range,long length,long pos,long expected) {
    if(pos<0||expected<=pos||length>=0 && length!=expected-pos)return false;
    if(status==200)return pos==0;
    return status==206&&range==string.Format(CultureInfo.InvariantCulture,"bytes {0}-{1}/{2}",pos,expected-1,expected);
  }
  internal static string Resolve(Package p,string local,string parent,WorkReport w) {
    w.Check();
    string id=DriveId(p);
    if(!string.IsNullOrWhiteSpace(local)){
      if(!p.Size(local))throw new InvalidDataException(p.Name+" 크기가 다릅니다. 다운로드가 끝난 원본을 선택하세요.");
      return local;
    }
    string dir=Cache(parent),ready=SafeFiles.Under(dir,p.Name),part=Partial(p,parent);
    SafeFiles.NoLinks(parent,ready);SafeFiles.NoLinks(parent,part);
    Directory.CreateDirectory(dir);
    if(p.Size(ready))return ready;
    if(File.Exists(ready))throw new IOException("같은 이름의 다른 파일이 있습니다. 파일을 옮기거나 다른 설치 위치를 선택하세요.\n"+ready);
    ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
    string title=p==Package.Client?"게임 클라이언트":p==Package.Server?"게임 서버":"월드 서버";
    for(int turn=0;turn<4;turn++){
      w.Check();
      long pos=File.Exists(part)?new FileInfo(part).Length:0;
      if(pos>p.Bytes)throw new InvalidDataException("임시 다운로드의 크기를 확인하세요.\n"+part);
      SafeFiles.Space(parent,p.Bytes-pos);
      try{
        if(pos<p.Bytes){
          w.Send(title+"  ·  "+(pos>0?"이어받기":"다운로드 연결 중")+(turn==0?"":"    재시도 "+turn),-1);
          Receive(new Uri("https://drive.usercontent.google.com/download?id="+id+"&export=download&confirm=t"),p,part,pos,title,w);
        }
        w.Check();
        using(p.Open(part,w)){}
        w.Check();
        File.Move(part,ready);
        return ready;
      }catch(InvalidDataException){
        // Preserve a damaged partial separately. It must never become the reusable archive.
        if(p.Size(part))File.Move(part,part+"."+Guid.NewGuid().ToString("N").Substring(0,8)+".bad");
        throw;
      }catch(WebException ex){
        using(var response=ex.Response as HttpWebResponse){
          int code=response==null?0:(int)response.StatusCode;
          if(turn==3 || code>=400&&code<500)throw Failure(p);
        }
      }catch(IOException){
        if(turn==3)throw Failure(p);
      }
      for(int i=0;i<=turn+1;i++){w.Check();Thread.Sleep(500);}
    }
    throw Failure(p);
  }
  static IOException Failure(Package p){
    return new IOException(p.Name+"을 받지 못했습니다. 연결과 여유 공간을 확인한 뒤 같은 위치에서 다시 설치하면 이어받습니다.\n직접 받은 원본을 설치 위치에 두고 다시 시도할 수도 있습니다.");
  }
  static void Receive(Uri uri,Package p,string part,long pos,string title,WorkReport w){
    for(int i=0;i<5;i++){
      w.Check();
      if(!Allowed(uri))throw new InvalidDataException("설치 원본의 주소를 확인할 수 없습니다.");
      var request=(HttpWebRequest)WebRequest.Create(uri);
      request.AllowAutoRedirect=false;
      request.ReadWriteTimeout=35000;request.Timeout=25000;
      request.UserAgent="PandariaLauncher/"+LauncherUpdate.Current;
      if(pos>0)request.AddRange(pos);
      using(var reply=(HttpWebResponse)request.GetResponse()){
        int code=(int)reply.StatusCode;
        if(code>=300&&code<400){
          string next=reply.Headers["Location"];
          if(string.IsNullOrEmpty(next))throw Failure(p);
          uri=new Uri(uri,next);continue;
        }
        if((reply.ContentType??"").StartsWith("text/",SafeFiles.Ci))
          throw new InvalidDataException("Google Drive에서 "+p.Name+" 다운로드를 제한했습니다.\n한도 또는 공유 상태를 확인하고 나중에 다시 시도하세요. 원본이 있으면 ‘파일 선택’으로 설치할 수 있습니다.");
        if(!ValidRange(code,reply.Headers["Content-Range"],reply.ContentLength,pos,p.Bytes))
          throw new InvalidDataException(p.Name+"의 다운로드가 제한되었거나 파일 크기가 다릅니다. 직접 받은 원본을 설치 위치에 두고 다시 시도하세요.");
        w.Check();
        using(var stream=reply.GetResponseStream())
        using(var output=new FileStream(part,FileMode.Append,FileAccess.Write,FileShare.None,1<<19,FileOptions.SequentialScan)){
          if(output.Length!=pos)throw new IOException("받는 중인 파일이 변경되었습니다.");
          w.Pump(stream,output,title+"  ·  다운로드",pos,p.Bytes,p.Bytes-pos);
          output.Flush(true);
        }
        return;
      }
    }
    throw Failure(p);
  }
}
