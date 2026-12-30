using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

// Only the 24 koKR data archives in the launcher's signed 18414 list.
// The historical distribution host serves HTTP and labels MPQs text/plain.
// Never accept a URL, size or digest from a remote manifest or a redirect.
// A .part stays outside Data until a full, locally pinned SHA-256 matches.
sealed class KoreanMedia {
  readonly WorkReport work;
  readonly string parent;
  readonly Dictionary<Language.Item,string> files=new Dictionary<Language.Item,string>();
  readonly Dictionary<Language.Item,long> offsets=new Dictionary<Language.Item,long>();
  readonly HashSet<Language.Item> fromCache=new HashSet<Language.Item>();
  readonly Dictionary<Language.Item,string> stamps=new Dictionary<Language.Item,string>();
  // Only avoid redundant reads between a successful check and a guarded copy.
  // The copy and the installed file still get separate digest checks.
  void Remember(Language.Item item,string file){
    string stamp=Language.Stamp(file);
    if(stamp==null)throw new IOException("한국어 파일을 확인할 수 없습니다. "+item.Name);
    lock(stamps)stamps[item]=stamp;
  }
  internal bool Unchanged(Language.Item item){
    string stamp;
    return stamps.TryGetValue(item,out stamp)&&stamp==Language.Stamp(files[item]);
  }
  readonly HashSet<string> searched=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  internal KoreanMedia(string folder,WorkReport w){
    parent=SafeFiles.Full(folder);work=w;
  }
  internal static Uri Origin(Language.Item item,bool alternate){
    if(!Language.ValidName(item.Name)||!Language.Items.Contains(item))
      throw new InvalidDataException("한글 자료의 파일명을 확인하세요.");
    return new Uri("http://dist.blizzard.com.edgesuite.net/wow-pod-retail/"+
      (alternate?"EU":"NA")+"/15890.direct/Data/koKR/"+item.Name);
  }
  internal static string Part(string folder,Language.Item item){
    return SafeFiles.Under(ArchiveSource.Cache(folder),@"koKR-18414\"+item.Hash.Substring(0,24)+".part");
  }
  internal static long Offset(string path,Language.Item item){
    var file=new FileInfo(path);
    return file.Exists&&file.Length<item.Size?file.Length:0L;
  }
  internal static string Amount(long bytes){
    if(bytes==0)return "0 KB";
    if(bytes>=1000000000L)return (bytes/1000000000m).ToString("0.00")+" GB";
    if(bytes>=1000000L)return (bytes/1000000m).ToString("0.#")+" MB";
    return Math.Max(1,(bytes+999)/1000).ToString("N0")+" KB";
  }
  internal int Count {get{return offsets.Count;}}
  internal long Remaining {get{return offsets.Sum(x=>x.Key.Size-x.Value);}}
  internal string PathFor(Language.Item item){return files[item];}
  internal bool Has(Language.Item item){return files.ContainsKey(item);}
  internal void Reuse(IEnumerable<Language.Item> needed){
    foreach(var item in needed.Where(i=>!Has(i))){
      work.Check();
      string part=Part(parent,item);
      SafeFiles.NoLinks(parent,part);
      var f=new FileInfo(part);
      if(!f.Exists||f.Length!=item.Size||!Language.Verify(part,item,false))continue;
      files[item]=part;fromCache.Add(item);Remember(item,part);
    }
  }
  internal void Local(string dir,IList<Language.Item> needed,bool audit) {
    if(string.IsNullOrEmpty(dir)||!searched.Add(dir)||!Directory.Exists(dir))return;
    string volume=Path.GetPathRoot(Path.GetFullPath(dir));
    if(string.IsNullOrEmpty(volume)||volume.StartsWith(@"\\")||new DriveInfo(volume).DriveType!=DriveType.Fixed)return;
    SafeFiles.NoLinks(volume,dir);
    foreach(var item in needed.Where(i=>!Has(i))){
      work.Check();
      string file=Path.Combine(dir,item.Name);
      if(!File.Exists(file))continue;
      SafeFiles.NoLinks(dir,file);
      if(Language.Matches(dir,item,audit)){files[item]=file;Remember(item,file);}
    }
  }
  internal void Plan(IList<Language.Item> needed){
    foreach(var item in needed.Where(i=>!Has(i))){
      string part=Part(parent,item);
      SafeFiles.NoLinks(parent,part);
      offsets[item]=Offset(part,item);
      files[item]=part;fromCache.Add(item);
    }
  }
  // The CDN may return a full file when it ignores Range. Only an exact
  // full-length response can be restarted. Never append it to a prefix.
  internal static long ResponseStart(int code,string type,string range,long length,long pos,long size){
    string media=(type??"").Split(';')[0].Trim().ToLowerInvariant();
    if(media!="text/plain"&&media!="application/octet-stream"&&media!="binary/octet-stream"&&media!="application/x-mpq")
      throw new InvalidDataException("한국어 파일 대신 다른 응답을 받았습니다.");
    long start=code==200?0:pos;
    if(pos<0||pos>=size||length!=size-start||code==200&&!string.IsNullOrEmpty(range)||
       !ArchiveSource.ValidRange(code,range,length,start,size))
      throw new InvalidDataException("한국어 파일 크기 또는 이어받기 위치가 다릅니다.");
    return start;
  }
  readonly object progress=new object();
  long total,done;
  volatile bool stopping;
  void Check(){
    work.Check();
    if(stopping)throw new OperationCanceledException();
  }
  void Progress(long bytes){
    lock(progress){
      done+=bytes;
      work.Send("한국어 화면과 음성 다운로드",done,total);
    }
  }
  void ReadPart(Language.Item item,string path,Uri url,long pos){
    var req=(HttpWebRequest)WebRequest.Create(url);
    req.AllowAutoRedirect=false;req.UseDefaultCredentials=false;req.PreAuthenticate=false;
    req.ReadWriteTimeout=25000;req.Timeout=15000;
    req.UserAgent="PandariaLauncher/"+LauncherUpdate.Current;
    if(pos>0)req.AddRange(pos);
    using(var r=(HttpWebResponse)req.GetResponse()){
      long start=ResponseStart((int)r.StatusCode,r.ContentType,r.Headers["Content-Range"],r.ContentLength,pos,item.Size);
      if(r.ResponseUri!=url||!string.IsNullOrEmpty(r.ContentEncoding)&&r.ContentEncoding!="identity")
        throw new InvalidDataException("한국어 자료의 주소 또는 형식을 확인할 수 없습니다.");
      Check();
      SafeFiles.NoLinks(parent,path);
      using(var input=r.GetResponseStream())
      using(var output=new FileStream(path,FileMode.OpenOrCreate,FileAccess.Write,FileShare.None,1<<18,FileOptions.SequentialScan)){
        if(output.Length!=pos)throw new IOException("한국어 임시 파일이 변경되었습니다.");
        if(start!=pos){output.SetLength(start);Progress(start-pos);}
        output.Position=start;
        byte[] buffer=new byte[1<<18];
        while(start<item.Size){
          Check();int count;
          try{count=input.Read(buffer,0,(int)Math.Min(item.Size-start,buffer.Length));}
          catch(IOException ex){throw new EndOfStreamException("한국어 파일 전송이 중단되었습니다.",ex);}
          if(count==0)throw new EndOfStreamException("한국어 파일 전송이 중단되었습니다.");
          Check();output.Write(buffer,0,count);start+=count;Progress(count);
        }
        output.Flush(true);
      }
    }
  }
  void Quarantine(string path){
    SafeFiles.NoLinks(parent,path);
    File.Move(path,path+"."+Guid.NewGuid().ToString("N").Substring(0,6)+".bad");
  }
  void Download(Language.Item item){
    string path=files[item],reason="연결 실패";
    SafeFiles.NoLinks(parent,path);
    Directory.CreateDirectory(Path.GetDirectoryName(path));
    for(int attempt=0;attempt<4;attempt++){
      Check();
      SafeFiles.NoLinks(parent,path);
      long pos=File.Exists(path)?new FileInfo(path).Length:0;
      if(pos>=item.Size){
        if(pos==item.Size&&Language.Verify(path,item,false))return;
        Quarantine(path);pos=0;
      }
      if(attempt>1){for(int i=0;i<5;i++){Check();Thread.Sleep(120);}}
      try{
        ReadPart(item,path,Origin(item,(attempt%2)!=0),pos);
        Check();
        if(Language.Verify(path,item,false))return;
        reason="SHA-256 불일치";
        Progress(-item.Size);Quarantine(path);
        if(attempt>0)break;
      }catch(WebException ex){
        using(var r=ex.Response as HttpWebResponse)
          reason=r==null?"연결 실패":"HTTP "+(int)r.StatusCode;
      }catch(EndOfStreamException){reason="연결 중단";}
       catch(InvalidDataException ex){reason=ex.Message;}
    }
    throw new IOException("한국어 자료를 받지 못했습니다. "+item.Name+"  ·  "+reason+
      "\n같은 위치에서 다시 시도하면 받은 부분부터 이어받습니다. 기존 게임은 ‘게임 설정’에서 18414용 한글 자료 폴더를 선택할 수도 있습니다.");
  }
  internal void Prepare(){
    work.Check();
    if(offsets.Count==0)return;
    if(InstallSpace.Available(parent)<Remaining+SafeFiles.Reserve)
      throw new IOException("한국어 자료를 받을 공간이 부족합니다. "+Amount(Remaining)+" 이상을 확보하세요.");
    total=offsets.Keys.Sum(i=>i.Size);done=total-Remaining;
    work.Send("한국어 자료 "+Count+"개  ·  "+(done>0?"이어받기":"다운로드")+"  "+Amount(Remaining),-1);
    // Two independent transfers keep the UI responsive without a large
    // parallel connection pool. Report the first real error, not sibling cancellation.
    Exception error=null;
    Parallel.ForEach(offsets.Keys.OrderByDescending(x=>x.Size),new ParallelOptions{MaxDegreeOfParallelism=2},(item,state)=>{
      try{Download(item);Remember(item,files[item]);}
      catch(Exception ex){Interlocked.CompareExchange(ref error,ex,null);stopping=true;state.Stop();}
    });
    work.Check();
    if(error!=null)throw error;
    offsets.Clear();
    work.Send("한국어 다운로드  ·  SHA-256 확인 완료",100);
  }
  // A verified scratch file stays available for retry until the entire
  // client transaction succeeds. Never remove an existing game or source.
  internal void Finish(){
    foreach(var item in fromCache){
      try{
        var file=Part(parent,item);
        SafeFiles.NoLinks(parent,file);
        if(ServerFiles.SamePath(file,files[item])&&Language.Verify(file,item,false))File.Delete(file);
      }catch(IOException){}catch(UnauthorizedAccessException){}
    }
  }
}
