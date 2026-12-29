using System;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

static class Kanana {
  internal const string Flag="PlayerBots.AI.Enabled";
  internal static bool DefaultOn(ServerRuntime rt){
    string value=rt.Get(Flag);
    if(value=="1")return true;
    // The untouched distribution ships with AI off. Respect a user's saved off
    // setting, including after future automatic Korean updates.
    try{return value=="0"&&WorldOptions.IsStock("worldserver",WorldOptions.Read(rt.WorldConf))&&Core.Receipt(rt.Root)==null;}
    catch{return false;}
  }
  internal static bool Configured(ServerRuntime rt){
    return rt.Get(Flag)=="1"&&rt.Get("PlayerBots.AI.Model").Equals(Core.Model,SafeFiles.Ci)&&Package.Model.Size(Target(rt.Root));
  }
  internal static string Target(string root) { return Path.Combine(root,@"Repack\ai_models",Core.Model); }
  // Preview only. Never accept a timestamp or name alone as a model check.
  // ChangeTime includes in-place edits even when LastWriteTime is restored.
  // Unsupported filesystems simply get another full read. No file is held open.
  [StructLayout(LayoutKind.Sequential)]struct BasicInfo{
    internal long Created,Read,Modified,Changed;
    internal uint Attributes;
  }
  [StructLayout(LayoutKind.Sequential)]struct Identity{internal ulong Volume,Low,High;}
  [DllImport("kernel32.dll",EntryPoint="GetFileInformationByHandleEx")]
  static extern bool ReadTimes(SafeFileHandle h,int kind,out BasicInfo info,int length);
  [DllImport("kernel32.dll",EntryPoint="GetFileInformationByHandleEx")]
  static extern bool ReadID(SafeFileHandle h,int kind,out Identity info,int length);
  static string Stamp(FileStream stream){
    try{
      BasicInfo a;Identity b;
      if(!ReadTimes(stream.SafeFileHandle,0,out a,Marshal.SizeOf(typeof(BasicInfo)))||a.Changed<=0||
        !ReadID(stream.SafeFileHandle,18,out b,Marshal.SizeOf(typeof(Identity)))||b.Low==0&&b.High==0)return null;
      return string.Join("|",stream.Name,b.Volume,b.Low,b.High,stream.Length,a.Created,a.Changed,a.Modified);
    }catch(EntryPointNotFoundException){return null;}
  }
  static readonly object memoLock=new object();
  static string proof;
  static long checkedAt;
  internal static bool Valid(string file,WorkReport w){return Check(file,w,false);}
  internal static bool Check(string file,WorkReport w,bool preview){
    w.Check();if(!Package.Model.Size(file))return false;
    using(var s=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read,1<<20,FileOptions.SequentialScan)){
      string stamp=Stamp(s);
      if(preview&&stamp!=null)lock(memoLock){
        if(proof==stamp&&Stopwatch.GetTimestamp()-checkedAt<90*Stopwatch.Frequency)return true;
      }
      bool ok=w.Hash(s,"KANANA  ·  SHA-256 검사")==Package.Model.Digest;
      w.Check();
      if(stamp!=null)lock(memoLock){
        if(ok&&stamp==Stamp(s)){proof=stamp;checkedAt=Stopwatch.GetTimestamp();}
        else if(proof==stamp)proof=null;
      }
      return ok;
    }
  }
  // An incomplete download has its own extension and can never be selected as a server model.
  internal static string Prepare(string root,string local,WorkReport w) {
    string dest=Target(root);
    SafeFiles.NoLinks(root,dest);
    if(Valid(dest,w))return dest;
    var cache=Path.Combine(root,@"KO_Patch\cache");
    string part=Path.Combine(cache,Core.Model+".part");
    SafeFiles.NoLinks(root,part);
    Directory.CreateDirectory(cache);
    if(!string.IsNullOrEmpty(local)&&!ServerFiles.SamePath(local,dest)) {
      if(ServerFiles.SamePath(local,part))throw new InvalidDataException("완료된 .gguf 파일을 선택하세요.");
      SafeFiles.Space(root,Package.Model.Bytes);
      using(var input=Package.Model.Open(local,w)){
        var temporary=part+"."+Guid.NewGuid().ToString("N").Substring(0,8);
        try{
          using(var output=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            w.Pump(input,output,"KANANA  ·  보유 파일 준비",0,input.Length,input.Length);
          if(File.Exists(part))File.Replace(temporary,part,null);else File.Move(temporary,part);
        } finally { if(File.Exists(temporary))File.Delete(temporary); }
      }
    }
    if(Valid(part,w))return part;
    if(File.Exists(part) && new FileInfo(part).Length>=Package.Model.Bytes)File.Delete(part);
    ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
    long furthest=File.Exists(part)?new FileInfo(part).Length:0L;
    for(int attempt=0;attempt<3;attempt++) {
      w.Check();
      long pos=File.Exists(part)?new FileInfo(part).Length:0L;
      SafeFiles.Space(root,Package.Model.Bytes-pos);
      try {
        w.Send("KANANA  ·  "+(pos>0?"이어받기":"다운로드 연결 중")+(attempt>0?"    재시도 "+attempt:""),-1);
        Download(part,pos,w);
        if(Valid(part,w))return part;
        if(File.Exists(part))File.Delete(part);
        if(pos==0)throw new InvalidDataException("KANANA 확인값이 다릅니다. 기존 모델과 설정은 유지했습니다.");
      }catch(WebException) {
        if(Advanced(part,ref furthest))attempt=0;
        if(attempt==2)throw new IOException("KANANA 다운로드에 연결할 수 없습니다. 인터넷을 확인해 다시 누르거나 모델 페이지에서 받은 Q4_K_M 파일을 선택하세요.");
      }catch(IOException) {
        if(Advanced(part,ref furthest))attempt=0;
        if(attempt==2)throw new IOException("모델을 끝까지 받지 못했습니다. 네트워크와 저장 공간을 확인한 뒤 이어받으세요.");
      }
      for(int i=0;i<10;i++){w.Check();Thread.Sleep(150);}
    }
    throw new InvalidDataException("보유한 모델 파일을 다시 확인하세요.");
  }
  // Only a new furthest point renews the retries, so the loop always ends.
  internal static bool Advanced(string part,ref long furthest){
    long now=File.Exists(part)?new FileInfo(part).Length:0L;
    if(now<=furthest)return false;
    furthest=now;return true;
  }
  static void Download(string part,long pos,WorkReport w) {
    Uri uri=new Uri(Core.Url);
    for(int redirects=0;redirects<=8;redirects++) {
      if(uri.Scheme!=Uri.UriSchemeHttps)throw new InvalidDataException("모델 다운로드 주소가 올바르지 않습니다.");
      var request=(HttpWebRequest)WebRequest.Create(uri);
      request.AllowAutoRedirect=false;
      request.Timeout=25000;request.ReadWriteTimeout=30000;
      request.UserAgent="PandariaLauncher/"+LauncherUpdate.Current;
      if(pos>0)request.AddRange(pos);
      using(var response=(HttpWebResponse)request.GetResponse()) {
        int code=(int)response.StatusCode;
        if(code>=300&&code<400){
          string location=response.Headers["Location"];
          if(string.IsNullOrEmpty(location))throw new InvalidDataException("모델 다운로드 위치를 확인할 수 없습니다.");
          uri=new Uri(uri,location);continue;
        }
        if(code==200)pos=0;
        else if(code==206) {
          string range=response.Headers["Content-Range"]??"";
          if(!Regex.IsMatch(range,@"^bytes "+pos+@"-\d+/"+Package.Model.Bytes+"$"))throw new InvalidDataException("모델 이어받기 범위가 다릅니다.");
        }else throw new WebException("모델 다운로드 상태 오류");
        long size=Package.Model.Bytes;
        if(response.ContentLength>=0 && response.ContentLength!=size-pos)throw new InvalidDataException("모델 크기가 지정한 버전과 다릅니다.");
        using(var input=response.GetResponseStream())using(var output=new FileStream(part,pos>0?FileMode.Append:FileMode.Create,FileAccess.Write,FileShare.None)){
          if(output.Length!=pos)throw new IOException("임시 파일의 크기가 변경되었습니다.");
          w.Pump(input,output,"KANANA  ·  다운로드",pos,size,size-pos);
          output.Flush(true);
        }
        return;
      }
    }
    throw new InvalidDataException("모델 제공 사이트의 다운로드 주소를 다시 확인하세요.");
  }
}
