using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

// Display metadata only. A date can never authorize an update, change the signed
// version or supply a download URL. Match the exact stable tag of the signed file.
static class ReleaseDates {
  [DataContract] sealed class Publication {
    [DataMember(Name="tag_name",IsRequired=true)] public string Tag {get;set;}
    [DataMember(Name="draft",IsRequired=true)] public bool Draft {get;set;}
    [DataMember(Name="prerelease",IsRequired=true)] public bool Preview {get;set;}
    [DataMember(Name="published_at",IsRequired=true)] public string Published {get;set;}
  }
  static readonly Dictionary<string,DateTimeOffset> seen=new Dictionary<string,DateTimeOffset>();
  internal static DateTimeOffset? Parse(Stream json,string tag) {
    try{
      var data=(Publication)new DataContractJsonSerializer(typeof(Publication)).ReadObject(json);
      DateTimeOffset date;
      if(data==null||data.Draft||data.Preview||data.Tag!=tag||
        !DateTimeOffset.TryParseExact(data.Published,"yyyy-MM-dd'T'HH:mm:ss'Z'",CultureInfo.InvariantCulture,
          DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out date))return null;
      return date;
    }catch(SerializationException){return null;}catch(System.Xml.XmlException){return null;}
  }
  internal static DateTimeOffset? Published(E81Info info,WorkReport w) {
    if(info==null)return null;
    string tag="emucoach-8.1-v"+info.Version;
    string url="https://api.github.com/repos/hilch1981-prog/"+info.Channel.Repo+"/releases/tags/"+tag;
    DateTimeOffset value;
    lock(seen)if(seen.TryGetValue(url,out value))return value;
    try{
      w.Check();
      ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
      var req=(HttpWebRequest)WebRequest.Create(url);
      req.UserAgent="PandariaLauncher/"+LauncherUpdate.Current;
      req.Accept="application/json";req.Timeout=5000;req.ReadWriteTimeout=5000;
      req.UseDefaultCredentials=false;req.AllowAutoRedirect=false;
      using(var res=(HttpWebResponse)req.GetResponse()){
        if(res.StatusCode!=HttpStatusCode.OK||res.ContentLength>524288)return null;
        using(var input=res.GetResponseStream())using(var output=new MemoryStream()){
          var bytes=new byte[8192];int n;
          while((n=input.Read(bytes,0,bytes.Length))>0){
            w.Check();
            if(output.Length+n>524288)return null;
            output.Write(bytes,0,n);
          }
          output.Position=0;
          var date=Parse(output,tag);
          if(date.HasValue)lock(seen)seen[url]=date.Value;
          return date;
        }
      }
    }catch(WebException e){if(e.Response!=null)e.Response.Dispose();return null;}
    catch(IOException){return null;}
  }
  internal static string LocalDay(DateTimeOffset date){
    return date.ToLocalTime().ToString("M월 d일",CultureInfo.InvariantCulture);
  }
}

sealed class ReleaseNotice {
  internal string Text;
  internal bool Caution,Update;
  internal ReleaseNotice(string text,bool caution=false,bool update=false){Text=text;Caution=caution;Update=update;}
  internal static ReleaseNotice Describe(ReleaseStatus[] data,bool checking,bool failed,bool applying,string error) {
    if(applying)return new ReleaseNotice("업데이트 적용 중…");
    if(checking)return new ReleaseNotice("업데이트 확인 중…");
    if(failed)return new ReleaseNotice("업데이트 확인 실패 · 다시 확인 예정",true);
    if(data==null)return new ReleaseNotice("업데이트 확인 중…");
    bool incomplete=data.Length!=E81Channel.All.Length||data.Any(s=>!s.Confirmed||
      s.Info==null||s.Issue!=null&&s.Issue!="클라이언트 연결 필요");
    var fresh=data.Where(s=>s.Confirmed&&s.Newer).ToArray();
    if(fresh.Any(s=>s.Deferred)){
      var held=fresh.First(s=>s.Deferred);
      string date=held.Published.HasValue?ReleaseDates.LocalDay(held.Published.Value)+" ":"";
      return new ReleaseNotice(date+"패치 보류 · "+(incomplete?"일부 확인 실패":"선택 적용 필요"),true,true);
    }
    if(fresh.Length!=0){
      var dates=fresh.Where(s=>s.Published.HasValue).Select(s=>s.Published.Value).ToArray();
      string text=dates.Length==0?"업데이트 있음 · 게시일 확인 실패":
        ReleaseDates.LocalDay(dates.Max())+"자 업데이트"+(incomplete?" 있음 · 일부 확인 실패":
           dates.Length==fresh.Length?"가 있습니다":" 있음 · 일부 날짜 미확인");
      return new ReleaseNotice(text,true,true);
    }
    if(incomplete)return new ReleaseNotice("업데이트 확인 실패 · 다시 확인 예정",true);
    if(!string.IsNullOrEmpty(error)||data.Any(s=>s.Deferred))return new ReleaseNotice("자동 적용 보류 · 상태를 확인하세요",true);
    if(data.Any(s=>s.Missing))return new ReleaseNotice("애드온 파일 복구가 필요합니다",true);
    if(data.Any(s=>s.Modified))return new ReleaseNotice("일부 애드온 파일이 변경되었습니다",true);
    if(data.Any(s=>s.Legacy))return new ReleaseNotice("기존 한글 패치 확인 필요",true);
    if(data.Any(s=>s.Installed==null&&s.Available))return new ReleaseNotice("업데이트 없음 · 설치 가능한 항목 있음");
    return new ReleaseNotice("새 업데이트가 없습니다");
  }
}
