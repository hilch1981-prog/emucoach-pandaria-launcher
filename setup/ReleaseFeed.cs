using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Threading;
using System.Security.Cryptography;

// Dedicated per-product stable channels. No token, shell script, custom URL or downloaded executable.
sealed class E81Channel {
  internal readonly string Id, Title, Repo, Folder;
  internal readonly Version Floor;
  E81Channel(string id,string title,string repo,string folder,string floor) {
    Id=id;Title=title;Repo=repo;Folder=folder;Floor=new Version(floor);
  }
  internal static readonly E81Channel[] All={
    new E81Channel("launcher","통합 런처","emucoach-pandaria-launcher","PandariaLauncher","3.1.0"),
    new E81Channel("gm","GM 미니바","emucoach-gm-addon","GMminibar-LoA","1.1.1"),
    new E81Channel("chat","봇 대화","emucoach-botchat-kr","BotChatKR","5.1.1"),
    new E81Channel("ko","한글/디비오류 패치","emucoach-korean-patch","Pandaria-koKR","2.4.1"),
    new E81Channel("control","봇 제어 · 던전","emucoach-bot-control-kr","MoP_BotControl_KR","1.1.0")
  };
  internal bool IsAddon {get{return Id=="gm"||Id=="chat"||Id=="control";}}
  internal static IEnumerable<string> AddonIds {get{return All.Where(c=>c.IsAddon).Select(c=>c.Id);}}
  internal string Releases {get{return "https://github.com/hilch1981-prog/"+Repo+"/releases";}}
  internal string Asset(Version v){return Folder+"-EmuCoach-8.1-v"+v+".zip";}
  internal string Toc(string game){return Path.Combine(Path.GetDirectoryName(game),@"Interface\AddOns",Folder,Folder+".toc");}
  internal static Version ReadToc(string text) {
    var m=Regex.Match(text.TrimStart('\uFEFF'),@"(?m)^##[ \t]*Version:[ \t]*([0-9]{1,5}\.[0-9]{1,5}(?:\.[0-9]{1,5})?)(?:[ \t]*\r?$)");
    Version v;
    if(!Version.TryParse(m.Groups[1].Value,out v))return null;
    return v.Build<0?new Version(v.Major,v.Minor,0):v;
  }
  internal static E81Channel For(string id){return All.First(c=>c.Id==id);}
  internal bool Wanted(HashSet<string> on) {
    if(Id=="launcher")return false;
    return Id=="ko" ? on.Overlaps(new[]{"ko","botfix","names","zones","guild","ah"}):on.Contains(Id);
  }
}
sealed class E81Info {
  internal E81Channel Channel;
  internal Version Version;
  internal string Name,Hash;
  internal int Size;
  internal byte[] Signed;
  internal static E81Info Parse(E81Channel c,byte[] data) {
    if(data==null||data.Length<540||data.Length>2048||data.Any(b=>b>127||b==0||b==13))
      throw new InvalidDataException("배포 정보의 형식을 확인하세요.");
    string[] a=Encoding.ASCII.GetString(data).Split('\n');
    if(a.Length!=9||a[8]!=""||a[0]!="EMUCOACH/8.1"||a[1]!="18414"||a[2]!=c.Id||
      !Regex.IsMatch(a[3],@"^(?:0|[1-9]\d{0,4})(?:\.(?:0|[1-9]\d{0,4})){2}$")||
      !Regex.IsMatch(a[5],@"^[1-9][0-9]{0,7}$")||!Regex.IsMatch(a[6],"^[0-9A-F]{64}$")||
      !Regex.IsMatch(a[7],@"^[A-Za-z0-9+/]{512}$"))
      throw new InvalidDataException(c.Title+" 배포 대상 또는 형식이 맞지 않습니다.");
    var version=new Version(a[3]); int length=int.Parse(a[5]);
    if(version<c.Floor || a[4]!=c.Asset(version)||length>40*1024*1024)
      throw new InvalidDataException(c.Title+" 배포 버전이나 크기가 지원 범위를 벗어납니다.");
    var raw=Encoding.ASCII.GetBytes(string.Join("\n",a.Take(7))+"\n");
    using(var reader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("E81.pub")))
    using(var rsa=new RSACryptoServiceProvider(new CspParameters(24){Flags=CspProviderFlags.CreateEphemeralKey})){
      rsa.PersistKeyInCsp=false;
      rsa.FromXmlString(reader.ReadToEnd().Trim());
      if(rsa.KeySize!=3072||!rsa.VerifyData(raw,"SHA256",Convert.FromBase64String(a[7])))
        throw new InvalidDataException(c.Title+" 배포 서명 검증에 실패했습니다. 설치를 중단합니다.");
    }
    return new E81Info{Channel=c,Version=version,Name=a[4],Size=length,Hash=a[6],Signed=data};
  }
  internal string Url {get{return Channel.Releases+"/download/emucoach-8.1-v"+Version+"/"+Name;}}
}
sealed class LauncherRequiredException:IOException {
  internal readonly Version Required;
  internal LauncherRequiredException(string path,Version need,Version current)
    :base("DB 수정 "+Path.GetFileName(path).Substring(0,4)+"에는 런처 "+need+" 이상이 필요합니다.\n"+
      "현재 런처 "+current+"에서 설치를 중단했습니다. 최신 런처를 먼저 실행하세요. 받은 7z 두 개는 그대로 사용하세요."){
    Required=need;
  }
}
sealed class E81Bundle {
  internal static void CheckLauncher(string path,string sql,Version current){
    var minimum=WorldDataFix.MinimumLauncher(path,sql);
    if(minimum!=null&&current<minimum)throw new LauncherRequiredException(path,minimum,current);
  }
  internal readonly E81Info Info;
  internal readonly Dictionary<string,byte[]> Files=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);
  internal string Origin;
  internal static readonly UTF8Encoding Utf=new UTF8Encoding(false,true);
  internal static readonly string[] BaseFiles=("auction auction_world bot_guilds bot_guilds2 bot_zones botfix ko_bot_names ko_full ko_more ko_patch_81 ko_patch_81_reward_text pets_ko rest_ko system_ko")
      .Split(' ').Select(x=>"sql/"+x+".sql").Concat(new[]{"conf/authserver.conf","conf/worldserver.conf","dbc/AreaTable.dbc","dbc/CreatureFamily.dbc"}).ToArray();
  internal static bool Allowed(E81Channel c,string path) {
    if(c.Id=="launcher")return path==LauncherUpdate.Exe||path==LauncherUpdate.Guide;
    if(c.Id=="ko")return BaseFiles.Contains(path)||Regex.IsMatch(path,@"\Asql/updates/[0-9]{4}[-_][a-z0-9_]{1,40}\.sql\z");
    return path==c.Folder+"/"+c.Folder+".toc" ||
      (path.StartsWith(c.Folder+"/",StringComparison.Ordinal)&&
       Regex.IsMatch(path.Substring(c.Folder.Length+1),@"\A(?:(?!(?:CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])(?:/|\.))[A-Za-z0-9_-]{1,55}/){0,3}(?!(?:CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])\.)[A-Za-z0-9_-]{1,55}\.lua\z",RegexOptions.IgnoreCase));
  }
  internal static string Digest(byte[] bytes){using(var stream=new MemoryStream(bytes,false))return ServerFiles.Hash(stream);}
  internal E81Bundle(E81Info info,byte[] zip,WorkReport w) {
    Info=info;
    var c=info.Channel;
    if(zip.Length!=info.Size || Digest(zip)!=info.Hash)throw new InvalidDataException(c.Title+" ZIP의 SHA-256 확인값이나 크기가 맞지 않습니다.");
    using(var z=new ZipArchive(new MemoryStream(zip,false),ZipArchiveMode.Read,false)){
      if(z.Entries.Count<2||z.Entries.Count>256)throw new InvalidDataException("압축 파일 수가 지원 범위를 벗어났습니다.");
      long total=0;
      foreach(var e in z.Entries) {
        w.Check();
        string path=e.FullName;
        if(!Allowed(c,path)||Files.ContainsKey(path)||e.Length<1||e.Length>48L*1024*1024||(total+=e.Length)>96L*1024*1024)
          throw new InvalidDataException(c.Title+" 압축 내부 경로, 중복 또는 크기 오류입니다.");
        var data=new byte[(int)e.Length];
        using(var input=e.Open()){
          int at=0,n;
          while(at<data.Length && (n=input.Read(data,at,Math.Min(262144,data.Length-at)))>0){at+=n;w.Check();}
          if(at!=data.Length || input.ReadByte()!=-1)throw new InvalidDataException("압축을 온전히 읽을 수 없습니다.");
        }
        if(path==LauncherUpdate.Exe){
          if(data.Length<4096||data[0]!=77||data[1]!=90)throw new InvalidDataException("런처 파일 형식이 맞지 않습니다.");
        }else if(!path.EndsWith(".dbc")){
          string t=Utf.GetString(data).TrimStart('\uFEFF');
          if(t.IndexOf('\0')>=0)throw new InvalidDataException("문서 인코딩 오류입니다.");
          if(path.EndsWith(".conf") && Regex.IsMatch(t,"(?m)^[ \\t]*[\\w.]+[ \\t]*=(?![ \\t]*\"\"[ \\t]*\\r?$)"))
            throw new InvalidDataException("설정 양식에 대상 PC의 기존 값만 사용할 수 있습니다.");
          if(path.EndsWith(".sql")){
            if(Regex.IsMatch(t,@"(?im)^[ \t]*(?:source\b|system\b|\\[!.]|load\s+data\b|install\s+plugin\b|set\s+global\b|grant\b|create\s+user\b|alter\s+user\b)"))throw new InvalidDataException("이 패치에서 지원하지 않는 SQL 명령입니다.");
            if(path.StartsWith("sql/updates/")&&WorldDataFix.IsFix(path)){
              CheckLauncher(path,t,LauncherUpdate.Current);
              WorldDataFix.ForFile(path,t);
            }
            if(data[0]==239)data=Utf.GetBytes(t);
          }
        }else if(data.Length<20||Encoding.ASCII.GetString(data,0,4)!="WDBC")throw new InvalidDataException("DBC 형식이 맞지 않습니다.");
        Files.Add(path,data);
      }
    }
    if(c.Id=="launcher"){
      if(Files.Count!=2 || !Files.ContainsKey(LauncherUpdate.Exe) || !Files.ContainsKey(LauncherUpdate.Guide))throw new InvalidDataException("런처 ZIP 구성을 확인하세요.");
    }else if(c.Id=="ko"){
      if(!BaseFiles.All(Files.ContainsKey))throw new InvalidDataException("한글 패치에 필요한 파일이 빠져 있습니다.");
      var list=Migrations.ToArray();
      if(list.Select(x=>Path.GetFileName(x).Substring(0,4)).Distinct().Count()!=list.Length)throw new InvalidDataException("번역과 DB 수정 파일의 번호가 중복됩니다.");
    }else{
      byte[] toc;
      if(!Files.TryGetValue(c.Folder+"/"+c.Folder+".toc",out toc))throw new InvalidDataException("애드온 설명 파일이 없습니다.");
      string text=Utf.GetString(toc).TrimStart('\uFEFF');
      var lines=text.Split('\n').Select(x=>x.Trim()).Where(x=>x.Length>0).ToArray();
      if(E81Channel.ReadToc(text)!=info.Version||!lines.Contains("## Interface: 50400")||!lines.Contains("## X-EmuCoach: 8.1")||!lines.Contains("## X-Build: 18414"))
        throw new InvalidDataException("애드온 이름, 버전 또는 클라이언트 빌드를 확인하세요.");
      var refs=lines.Where(x=>!x.StartsWith("#")).Select(x=>c.Folder+"/"+x.Replace('\\','/')).ToArray();
      if(refs.Length!=Files.Count-1||refs.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=refs.Length||
          !refs.All(x=>x.EndsWith(".lua",StringComparison.Ordinal)&&Files.ContainsKey(x)))
        throw new InvalidDataException("애드온 설명과 파일 목록이 다릅니다.");
    }
  }
  internal int FixCount {get{return Migrations.Count(WorldDataFix.IsFix);}}
  internal void VerifyHistory(E81Bundle previous){
    string[] old=previous.Migrations.ToArray(),now=Migrations.ToArray();
    if(!old.SequenceEqual(now.Take(old.Length))||old.Any(key=>Digest(previous.Files[key])!=Digest(Files[key])))
      throw new InvalidDataException("기존 번역과 DB 수정의 번호, 이름, 내용은 유지하고 마지막에 새 번호를 추가하세요.");
  }
  internal IEnumerable<string> Migrations {get{return Files.Keys.Where(x=>x.StartsWith("sql/updates/",StringComparison.Ordinal)).OrderBy(x=>x,StringComparer.Ordinal);}}
}
static class E81Feed {
  internal const string Folder=@"KO_Patch\GitHub81";
  internal static string Local(string root,string relative){
    string f=SafeFiles.Under(root,Folder+"\\"+relative);
    SafeFiles.NoLinks(root,f);
    return f;
  }
  internal static bool Trusted(Uri u) {
    return u.IsAbsoluteUri && u.Scheme=="https" && u.IsDefaultPort && string.IsNullOrEmpty(u.UserInfo) &&
      new[]{"github.com","release-assets.githubusercontent.com","objects.githubusercontent.com","github-releases.githubusercontent.com"}.Contains(u.IdnHost);
  }
  internal static byte[] Fetch(string url,int exact,WorkReport w,string label){
    var next=new Uri(url);
    ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
    int limit=exact>0?exact:2048;
    var timer=System.Diagnostics.Stopwatch.StartNew();
    for(int i=0;i<6;i++){
      if(!Trusted(next))throw new InvalidDataException("등록된 다운로드 주소가 아닙니다.");
      w.Check();
      var req=(HttpWebRequest)WebRequest.Create(next);
      req.UserAgent="PandariaLauncher/"+LauncherUpdate.Current;
      req.Timeout=exact==0?7000:18000;req.ReadWriteTimeout=15000;
      req.AllowAutoRedirect=false;req.UseDefaultCredentials=false;
      req.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
      req.Accept="application/octet-stream";
      try{
        using(var response=(HttpWebResponse)req.GetResponse()) {
          int code=(int)response.StatusCode;
          if(code==301||code==302||code==303||code==307||code==308){
            string redirect=response.Headers[HttpResponseHeader.Location];
            if(string.IsNullOrEmpty(redirect))throw new InvalidDataException("잘못된 배포 경로입니다.");
            next=new Uri(next,redirect);continue;
          }
          if(code!=200||response.ContentLength>limit || (exact>0&&response.ContentLength>=0&&response.ContentLength!=exact))
            throw new InvalidDataException("배포 파일 크기가 예상과 다릅니다.");
          using(var src=response.GetResponseStream())
          using(var ms=new MemoryStream(limit)){
            var buf=new byte[65536];int n;
            while((n=src.Read(buf,0,buf.Length))>0){
              if(ms.Length+n>limit)throw new InvalidDataException("다운로드 크기 제한을 초과했습니다.");
              if(timer.Elapsed.TotalSeconds>200)throw new WebException("다운로드 시간 초과");
              ms.Write(buf,0,n);w.Check();
              if(exact>0)w.Send(label,ms.Length,exact);
            }
            if(exact>0 && ms.Length!=exact)throw new InvalidDataException("배포 파일을 끝까지 받지 못했습니다.");
            return ms.ToArray();
          }
        }
      }catch(WebException x){
        if(x.Response!=null)x.Response.Dispose();
        throw new WebException("업데이트 연결 실패  ·  "+x.Status);
      }
    }
    throw new InvalidDataException("공식 배포 경로를 확인하지 못했습니다.");
  }
  static byte[] Bounded(string name,int max) {
    using(var input=new FileStream(name,FileMode.Open,FileAccess.Read,FileShare.Read)){
      if(input.Length>max)throw new InvalidDataException("보관 파일이 예상 크기를 초과했습니다.");
      byte[] bytes=new byte[(int)input.Length];int i=0,n;
      while(i<bytes.Length&&(n=input.Read(bytes,i,bytes.Length-i))>0)i+=n;
      if(i!=bytes.Length)throw new InvalidDataException("보관 파일을 읽지 못했습니다.");
      return bytes;
    }
  }
  internal static E81Info Known(string root,E81Channel c) {
    var meta=Local(root,c.Id+".update");
    return File.Exists(meta)?E81Info.Parse(c,Bounded(meta,2048)):null;
  }
  internal static byte[] VerifiedPackage(string root,E81Info info){
    var bytes=Bounded(Local(root,info.Name),info.Size);
    if(bytes.Length!=info.Size||E81Bundle.Digest(bytes)!=info.Hash)
      throw new InvalidDataException("보관한 패치 파일이 변경되었습니다. 다시 확인하세요.");
    return bytes;
  }
  internal static E81Bundle Cached(string root,E81Info info,WorkReport w){
    var zip=Local(root,info.Name);
    if(!File.Exists(zip))throw new FileNotFoundException(info.Channel.Title+" 보관본을 다시 받아야 합니다.");
    return new E81Bundle(info,Bounded(zip,info.Size),w){Origin="검증된 보관본"};
  }
  internal static E81Bundle Previous(string root,E81Info info,WorkReport w,bool offline){
    try{return Cached(root,info,w);}catch(IOException){if(offline)throw;}catch(InvalidDataException){if(offline)throw;}
    SafeFiles.Space(root,info.Size);
    var bytes=Fetch(info.Url,info.Size,w,"이전 한글 패치 확인");
    var b=new E81Bundle(info,bytes,w);
    SafeFiles.Atomic(Local(root,info.Name),bytes);
    return b;
  }
  internal static void Compare(E81Info previous,E81Info latest) {
    if(previous==null)return;
    if(previous.Channel.Id!=latest.Channel.Id||latest.Version<previous.Version ||
      latest.Version==previous.Version && latest.Hash!=previous.Hash)
      throw new InvalidDataException("낮은 버전이나 같은 버전으로 바뀐 파일을 받지 않습니다. 릴리즈를 확인하세요.");
  }
  // Some intermediary caches reuse the 'latest' redirect even with NoCacheNoStore.
  // Keep the signed package URL immutable. Refresh only the small manifest lookup.
  internal static string ManifestUrl(E81Channel channel){
    return channel.Releases+"/latest/download/EmuCoach-8.1.update?recheck="+Guid.NewGuid().ToString("N");
  }
  // A latest-release redirect can briefly lag behind a signed package already
  // seen by this PC. Retry that one case only. Never accept a downgrade, a
  // changed digest at the same version, or an invalid signature.
  internal static E81Info ConfirmLatest(E81Info known,E81Info first,Func<E81Info> refresh){
    var info=known!=null&&first.Channel==known.Channel&&first.Version<known.Version?refresh():first;
    Compare(known,info);
    return info;
  }
  internal static E81Bundle Get(string root,E81Channel c,WorkReport w,bool offline=false){
    lock(c){
      w.Check();
      E81Info old=null;
      bool invalidCache=false;
      try{old=Known(root,c);}catch(InvalidDataException){if(offline)throw;invalidCache=true;}
      if(offline)return old==null?null:Cached(root,old,w);
      w.Send("업데이트   ·   "+c.Title+" 최신 배포 확인",-1);
      try {
        var first=E81Info.Parse(c,Fetch(ManifestUrl(c),0,w,c.Title));
        var info=ConfirmLatest(old,first,()=>{
          w.Check();
          w.Send(c.Title+"   ·   이전 배포 정보가 표시되어 다시 확인합니다.",-1);
          return E81Info.Parse(c,Fetch(ManifestUrl(c),0,w,c.Title));
        });
        if(old!=null && old.Version==info.Version){
          try{
            var saved=Cached(root,info,w);
            saved.Origin="정식 배포 확인 · 보관본";return saved;
          }catch(IOException){}catch(InvalidDataException){}
        }
        var zip=Local(root,info.Name);
        SafeFiles.Space(root,info.Size+2048);
        var bytes=Fetch(info.Url,info.Size,w,c.Title+"   ·   v"+info.Version+" 다운로드");
        var bundle=new E81Bundle(info,bytes,w){Origin="정식 배포 다운로드"};
        w.Check();
        SafeFiles.Atomic(zip,bytes);
        SafeFiles.Atomic(Local(root,c.Id+".update"),info.Signed);
        return bundle;
      }catch(WebException){
        w.Check();
        if(invalidCache)throw new InvalidDataException(c.Title+" 보관 정보가 손상되었습니다. 인터넷 연결 후 다시 확인하세요.");
        if(old==null)return null;
        var keep=Cached(root,old,w);keep.Origin="연결 대기 · 서명 확인한 보관본";return keep;
      }
    }
  }
}
