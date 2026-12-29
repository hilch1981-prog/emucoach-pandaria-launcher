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
      string f=Discovery.ArchiveIn(p,dir);
      if(f!=null)return f;
    }
    return Discovery.Archive(p,root);
  }
  // Both client origins supply the same v4 ZIP. Only the exact client asset is
  // allowed on the CDN, including after a redirect. No arbitrary URL input.
  internal static Uri[] Sources(Package p) {
    var drive=new Uri("https://drive.usercontent.google.com/download?id="+DriveId(p)+"&export=download&confirm=t");
    return p==Package.Client?new[]{new Uri(Package.ClientUrl),drive}:new[]{drive};
  }
  internal static bool Allowed(Uri u) {
    return u!=null && u.IsAbsoluteUri && u.Scheme==Uri.UriSchemeHttps && u.IsDefaultPort && u.UserInfo.Length==0 &&
      (u.Host=="drive.usercontent.google.com" || u.Host=="drive.google.com" ||
       u.Host.EndsWith(".googleusercontent.com",StringComparison.OrdinalIgnoreCase));
  }
  internal static bool Allowed(Package p,Uri origin,Uri candidate){
    if(Allowed(origin))return Allowed(candidate);
    return p==Package.Client && origin!=null && origin.IsAbsoluteUri && origin.AbsoluteUri==Package.ClientUrl &&
           candidate!=null && candidate.IsAbsoluteUri && candidate.AbsoluteUri==Package.ClientUrl;
  }
  internal static bool ValidRange(int status,string range,long length,long pos,long expected) {
    if(pos<0||expected<=pos||length>=0 && length!=expected-pos)return false;
    if(status==200)return pos==0;
    return status==206&&range==string.Format(CultureInfo.InvariantCulture,"bytes {0}-{1}/{2}",pos,expected-1,expected);
  }
  internal static string Resolve(Package p,string local,string parent,WorkReport w) {
    w.Check();
    Uri[] sources=Sources(p);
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
    long pos=Offset(part,p);
    SafeFiles.Space(parent,p.Bytes-pos);
    if(pos<p.Bytes)
      Transfer(p,part,sources,w,(uri,offset,title)=>Receive(uri,p,part,offset,title,w));
    w.Check();
    try{
      using(p.Open(part,w)){}
    }catch(InvalidDataException){
      // Quarantine only our complete, invalid scratch file. Never move user media.
      if(p.Size(part))File.Move(part,part+"."+Guid.NewGuid().ToString("N").Substring(0,8)+".bad");
      throw;
    }
    w.Check();
    File.Move(part,ready);
    return ready;
  }
  static long Offset(string part,Package p){
    long pos=File.Exists(part)?new FileInfo(part).Length:0;
    if(pos>p.Bytes)throw new InvalidDataException("임시 다운로드의 크기를 확인하세요.\n"+part);
    return pos;
  }
  sealed class SourceFailure:IOException {
    internal SourceFailure(string message):base(message){}
  }
  // Keep the same .part when switching origins. The response must begin at
  // exactly its current length, and the caller verifies the entire SHA-256.
  internal static void Transfer(Package p,string part,Uri[] sources,WorkReport w,Action<Uri,long,string> receive){
    string title=p==Package.Client?"게임 클라이언트":p==Package.Server?"게임 서버":"월드 서버";
    bool[] blocked=new bool[sources.Length];
    string[] errors=new string[sources.Length];
    int last=-1;
    for(int turn=0;turn<4;turn++){
      w.Check();
      int index=(last+1)%sources.Length;
      while(blocked[index]){
        index=(index+1)%sources.Length;
        if(index==(last+1)%sources.Length)throw Failure(p,errors);
      }
      var uri=sources[index];
      string host=Allowed(uri)?"Google Drive":"WoWLibrary";
      if(turn>0&&turn>=sources.Length){
        for(int i=0;i<turn+1;i++){w.Check();Thread.Sleep(400);}
      }
      long pos=Offset(part,p);
      if(pos==p.Bytes)return;
      string caption=title+"  ·  "+host;
      string action=pos>0?"이어받기":"다운로드 연결 중";
      if(last>=0)action=(last==index?"다시 시도":"다른 주소로 전환")+"  ·  "+action;
      w.Send(caption+"  ·  "+action,-1);
      last=index;
      try{
        w.Check();
        receive(uri,pos,caption);
        return;
      }catch(WebException ex){
        using(var response=ex.Response as HttpWebResponse){
          int code=response==null?0:(int)response.StatusCode;
          blocked[index]=code>=400&&code<500&&code!=408;
          errors[index]=host+" "+(code==403||code==429?"접속 또는 다운로드 제한":code==0?"연결 실패":"HTTP "+code);
        }
      }catch(SourceFailure ex){
        blocked[index]=true;errors[index]=host+" "+ex.Message;
      }catch(EndOfStreamException){
        errors[index]=host+" 전송 중단";
      }
    }
    w.Check();throw Failure(p,errors);
  }
  static IOException Failure(Package p,string[] reasons){
    var errors=string.Join(" / ",Array.FindAll(reasons,x=>!string.IsNullOrEmpty(x)));
    return new IOException(p.Name+" 다운로드를 완료하지 못했습니다.\n"+errors+
      "\n같은 위치에서 다시 시작하면 이어받습니다.\n"+
      (p==Package.Client?"직접 받은 원본 ZIP은 ‘파일 선택’, 압축을 푼 게임은 ‘폴더 선택’으로 연결하세요.":
        "이미 받은 7z 파일은 풀지 말고 ‘받은 폴더 선택’으로 지정하세요."));
  }
  internal static void CheckReply(int code,string content,string range,long length,long pos,long expected){
    content=content??"";
    if(content.StartsWith("text/",SafeFiles.Ci)||content.IndexOf("html",SafeFiles.Ci)>=0||
       content.IndexOf("json",SafeFiles.Ci)>=0||content.IndexOf("xml",SafeFiles.Ci)>=0)
      throw new SourceFailure("다운로드 제한 또는 안내 페이지");
    if(!ValidRange(code,range,length,pos,expected))
      throw new SourceFailure("파일 크기 또는 이어받기 위치 불일치");
  }
  static void Receive(Uri origin,Package p,string part,long pos,string title,WorkReport w){
    var uri=origin;
    for(int i=0;i<5;i++){
      w.Check();
      if(!Allowed(p,origin,uri))throw new SourceFailure("허용되지 않은 다운로드 주소");
      var request=(HttpWebRequest)WebRequest.Create(uri);
      request.AllowAutoRedirect=false;
      request.ReadWriteTimeout=35000;request.Timeout=25000;
      request.UserAgent="PandariaLauncher/"+LauncherUpdate.Current;
      if(pos>0)request.AddRange(pos);
      using(var reply=(HttpWebResponse)request.GetResponse()){
        int code=(int)reply.StatusCode;
        if(code>=300&&code<400){
          string next=reply.Headers["Location"];
          if(string.IsNullOrEmpty(next)||!Uri.TryCreate(uri,next,out uri))throw new SourceFailure("주소 이동 오류");
          continue;
        }
        CheckReply(code,reply.ContentType,reply.Headers["Content-Range"],reply.ContentLength,pos,p.Bytes);
        w.Check();
        SafeFiles.NoLinks(Path.GetDirectoryName(part),part);
        using(var stream=reply.GetResponseStream())
        using(var output=new FileStream(part,FileMode.Append,FileAccess.Write,FileShare.None,1<<19,FileOptions.SequentialScan)){
          if(output.Length!=pos)throw new IOException("받는 중인 파일이 변경되었습니다.");
          w.Pump(stream,output,title+"  ·  다운로드",pos,p.Bytes,p.Bytes-pos,true);
          output.Flush(true);
        }
        return;
      }
    }
    throw new SourceFailure("주소 이동 횟수 초과");
  }
}
