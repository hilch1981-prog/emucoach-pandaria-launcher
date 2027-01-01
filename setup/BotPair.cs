using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using System.Linq;

// Embedded addons are part of the launcher itself. Never label an embedded fallback
// as a newly confirmed GitHub release, or use it to ignore a bad signature.
static class BotPair {
  internal static bool Has(E81Channel c){return c!=null&&(c.Id=="chat"||c.Id=="control");}
  internal static readonly Version Control=new Version(1,5,1), Chat=new Version(5,3,0);
  // The existing command bridge still works on earlier builds. The chat tab needs both new APIs.
  internal static readonly Version ChatTabControl=new Version(1,6,0), ChatTabChat=new Version(5,5,0);
  internal static bool Prefer(E81Channel c,Version cached,Version bundled){
    return c!=null&&c.IsAddon&&bundled!=null&&(cached==null||cached<bundled);
  }
  internal static string Guide(ReleaseStatus[] states){
    const string normal="봇 제어와 봇 대화를 게임 안에서 모두 켜세요.";
    if(states==null)return normal;
    var chat=states.FirstOrDefault(v=>v.Channel.Id=="chat");
    var control=states.FirstOrDefault(v=>v.Channel.Id=="control");
    if(chat==null||control==null)return normal;
    if(chat.Issue=="클라이언트 연결 필요"||control.Issue=="클라이언트 연결 필요")return "게임 폴더를 연결하면 봇 애드온을 확인합니다.";
    if(control.Installed==null&&chat.Installed==null)return "봇 대화와 봇 제어를 선택해 설치하세요.";
    if(control.Installed==null)return "봇 제어를 선택해 설치하면 파티 연동이 가능합니다.";
    if(chat.Installed==null)return "봇 대화를 설치하면 지역 공개 채널에서 봇의 말을 볼 수 있습니다.";
    if(control.Missing||chat.Missing||control.Modified||chat.Modified)return "두 봇 애드온의 파일과 복구 선택을 확인하세요.";
    if(control.Installed<Control||chat.Installed<Chat)return "파티 연동에는 제어 1.5.1과 대화 5.3.0 이상이 필요합니다.";
    if(control.Installed<ChatTabControl||chat.Installed<ChatTabChat)
      return "파티 연동은 지원합니다. 게임 안에서 대화 탭을 쓰려면 제어 1.6.0과 대화 5.5.0 이상으로 갱신하세요.";
    return normal;
  }
  internal static string Detail(E81Channel c,ReleaseStatus[] states){
    return !Has(c)?"":Guide(states)+"\n공개 채널은 /봇대화 상태, 대화 탭은 /봇 대화, 파티 연동은 /봇 설정에서 확인하세요.\n게임 안에서 실제로 켜져 있는지는 런처에서 확인할 수 없습니다.";
  }
}

partial class Core {
  internal readonly HashSet<string> EmbeddedChoice=new HashSet<string>();
  static readonly Dictionary<string,Version> bundledVersions=new Dictionary<string,Version>();
  internal static Version BundledVersion(E81Channel c){
    if(c==null||!c.IsAddon)return null;
    lock(bundledVersions){
      Version v;
      if(bundledVersions.TryGetValue(c.Id,out v))return v;
      if(Assembly.GetExecutingAssembly().GetManifestResourceInfo("list.gz")==null)return null;
      string rel=c.Folder+"/"+c.Folder+".toc";
      var entry=ListOf("A/").SingleOrDefault(p=>p[0]==rel);
      if(entry==null)return null;
      var text=E81Bundle.Utf.GetString(BuiltIn(entry[1]));
      v=E81Channel.ReadToc(text);
      if(!OwnAddon(c,text)||v==null||v<c.Floor)throw new InvalidDataException(c.Title+" 내장본의 버전과 대상을 확인하세요.");
      bundledVersions[c.Id]=v;
      return v;
    }
  }
  internal static Dictionary<string,byte[]> BundledFiles(E81Channel c){
    var files=ListOf("A/").Where(x=>x[0].StartsWith(c.Folder+"/",StringComparison.Ordinal)).ToDictionary(x=>x[0],x=>BuiltIn(x[1]));
    if(!c.IsAddon)return files;
    string rel=c.Folder+"/"+c.Folder+".toc";
    if(!files.ContainsKey(rel)||files.Keys.Any(x=>!E81Bundle.Allowed(c,x)))throw new InvalidDataException(c.Title+" 내장본 경로가 잘못되었습니다.");
    var text=E81Bundle.Utf.GetString(files[rel]).TrimStart('\uFEFF');
    var refs=text.Split('\n').Select(x=>x.Trim()).Where(x=>x.Length>0&&!x.StartsWith("#")).Select(x=>c.Folder+"/"+x.Replace('\\','/')).ToArray();
    if(E81Channel.ReadToc(text)!=BundledVersion(c)||refs.Length!=files.Count-1||refs.Distinct().Count()!=refs.Length||
       refs.Any(x=>!x.EndsWith(".lua",StringComparison.Ordinal)||!files.ContainsKey(x)))
      throw new InvalidDataException(c.Title+" 내장본 설명과 파일 목록이 다릅니다.");
    return files;
  }
}
