using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

// The bundled index has no connection strings or personal values. Only the
// versioned 8.1 distribution, never an operator's backup, supplies defaults.
// b,t / i / f are the 8.1 boolean, integer and float readers. Upper-case tags
// mean the stock representation only; the binary's usage is not established.
sealed class WorldRule {
  internal string Key,Kind,Default,Group,Description,Bounds,Caption;
  internal int Slot;
  internal static readonly Dictionary<string,WorldRule> Index=ReadIndex();
  static Dictionary<string,WorldRule> ReadIndex(){
    var all=new Dictionary<string,WorldRule>(StringComparer.Ordinal);
    using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("World81.tsv")){
      if(stream==null)return all;
      using(var reader=new StreamReader(stream,new UTF8Encoding(false,true))){
        string line;
        while((line=reader.ReadLine())!=null){
          if(string.IsNullOrWhiteSpace(line))continue;
          var s=line.Split('\t');
          if(s.Length!=8||s[7].Length==0)throw new InvalidDataException("8.1 설정 기준표를 확인하세요.");
          all.Add(s[0],new WorldRule{Key=s[0],Caption=s[7],Kind=s[1],Default=s[2],Group=s[3],Description=s[4],Bounds=s[5],Slot=s[6]=="-"?0:int.Parse(s[6],NumberStyles.HexNumber,CultureInfo.InvariantCulture)});
        }
      }
    }
    return all;
  }
  internal static WorldRule Get(string key){
    WorldRule item;
    return Index.TryGetValue(key,out item)?item:new WorldRule{Key=key,Caption="별도 항목",Kind="?",Group="별도 항목",Default="",Description="",Bounds=""};
  }
  internal bool Switch {get{return Kind=="b"||Kind=="t"||Kind=="B";}}
  internal bool Int {get{return Kind=="i"||Kind=="I";}}
  internal bool Real {get{return Kind=="f"||Kind=="F";}}
  internal bool SupportedType {get{return Kind=="b"||Kind=="t"||Kind=="f"||Kind=="i";}}
  internal bool Text {get{return Key=="Motd"||Key=="PlayerStart.String"||Key=="Beta.Message"||Key=="BattlePay.WalletName";}}
  internal string On {get{return Kind=="b"?"1":"true";}}
  internal string Off {get{return Kind=="b"?"0":"false";}}
  internal string SwitchText(string v){return v==On?"활성":v==Off?"비활성":"형식 확인";}
  internal string View(string v){
    if(Switch)return SwitchText(v)+" ("+v+")";
    var f=WorldOptions.Field(Key);
    return f!=null&&f.Names!=null?f.Meaning(v)+" ("+v+")":v==""?"빈 문자열":v;
  }
  internal string TypeText {
    get{return Switch?"켜기 / 끄기":Key=="GameType"?"서버 유형":Int?"정수":Real?"숫자":Text?"문구":"보기 전용";}
  }
  internal string LimitInfo {
    get{
      var opt=WorldOptions.Field(Key);
      if(opt!=null&&opt.Values==null)return "런처 "+opt.Min+" ~ "+opt.Max+(opt.Precision>0?" · 소수 "+opt.Precision+"자리":"");
      if(Bounds.Length!=0)return "원본 범위 "+Bounds;
      if(Int||Real)return "숫자 형식 검사 · 허용 범위 미확인";
      return Switch?"허용값 "+On+" / "+Off:Text?"원본 따옴표 유지 · 255자 이내":"";
    }
  }
  static readonly Regex Number=new Regex(@"^-?\d{1,10}(?:\.\d{1,9})?$",RegexOptions.CultureInvariant);
  static readonly Regex Private=new Regex(@"(?i)(?:databaseinfo|password|passphrase|passwd|credential|secret|apikey|accesskey|private.?key|api.?key|auth.?key|session.?id|connectionstring|(^|[._])(?:pwd|pin|token|salt|auth|account|guid|ip|address|dsn)($|[._]))");
  internal bool Sensitive {get{return Private.IsMatch(Key);}}
  internal static bool SafeText(string v){
    return v!=null&&v.Length<=255&&!v.Any(char.IsControl)&&v.IndexOfAny(new[]{'"','#',';','\\','@','='})<0&&
      !Regex.IsMatch(v,@"(?i)(?:https?:|Bearer\s|token|password|secret|credent|비밀번호|암호|\d{1,3}(\.\d{1,3}){3}|[a-z0-9_+/=-]{24,})");
  }
  internal bool Format(string v){
    if(v==null||Sensitive)return false;
    if(Switch)return v==On||v==Off;
    if(Int||Real)return Number.IsMatch(v)&&(Real||!v.Contains("."));
    return Text&&SafeText(v);
  }
  internal string Lock{
    get{
      if(Sensitive)return "민감 정보 보호";
      if(Key=="RealmZone"||Key=="StrictPlayerNames"||Key=="DBC.Locale")return "한글 패치에서 관리";
      if(Key=="PlayerBots.AI.Model")return "AI 모델 선택에서 관리";
      if(Key=="DataDir"||Key=="RealmID"||Key=="WorldServerPort"||Key=="Console.Enable"||Key=="UseProcessors"
         ||Key.StartsWith("Ra.")||Key.StartsWith("SOAP.")||Key.StartsWith("Network.")||Key.Contains("Database.")
         ||Key.Contains("Security")||Key.StartsWith("Logger.")||Key.StartsWith("Appender."))return "연결·실행 환경 보호";
      if(Kind=="?")return "8.1 기준 정보 없음";
      if(Kind=="s"&&!Text)return "경로·목록 또는 복합값 보호";
      return "";
    }
  }
  internal bool Valid(string v){
    if(!Format(v)||Lock!="")return false;
    var f=WorldOptions.Field(Key);if(f!=null)return f.Valid(v);
    if(Switch||Text)return true;
    decimal n;
    if(!decimal.TryParse(v,NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out n))return false;
    if(n>int.MaxValue||n<(Key=="Network.OutKBuff"?-1:0))return false;
    if(Bounds!=""){
      var parts=Bounds.Split('-');
      if(n<decimal.Parse(parts[0],CultureInfo.InvariantCulture)||n>decimal.Parse(parts[1],CultureInfo.InvariantCulture))return false;
    }
    return true;
  }
}
sealed class WorldRow {
  internal WorldRule Rule;
  internal string Key,Value,Reason;
  internal bool Hidden,Quoted,Duplicate;
  internal int Line,Offset,Length;
  internal bool Editable{get{return !Duplicate&&Reason==""&&!Hidden;}}
  internal string Default{get{return !Hidden&&!Duplicate&&Rule.Default.Length!=0?Rule.Default:null;}}
  internal bool Resettable{get{return Editable&&Default!=null&&Rule.Valid(Default);}}
  internal string Saved{get{return Hidden?"보호됨":Rule.View(Value);}}
  internal string DefaultText{get{return Hidden?"보호됨":Default==null?"확인 불가":Rule.View(Default);}}
  internal string Status{get{return !Editable?(Duplicate?"중복 키":Reason):WorldReload.Can(Key)?"리로드 후보":WorldReload.Requires(Key)?"재실행":"리로드 미확인";}}
  internal string Explanation {
    get{
      string s=Rule.Description.Length==0?"대응하는 설명을 확인할 수 없습니다.":Rule.Description;
      if(Duplicate)return s+" 같은 이름이나 대소문자 차이가 있는 항목이 함께 있어 원본을 유지합니다.";
      if(!Editable)return s+"  "+Reason;
      return s+"  "+(Rule.SupportedType?"8.1 설정 읽기 형식":"8.1 원본 표기 · 서버 사용 여부 미확인")+"   "+Rule.LimitInfo;
    }
  }
}
sealed class WorldDocument {
  readonly string source;
  internal readonly string Fingerprint;
  internal readonly List<WorldRow> Rows=new List<WorldRow>();
  internal readonly Dictionary<string,WorldRow> Single=new Dictionary<string,WorldRow>(StringComparer.Ordinal);
  internal readonly int Other;
  static readonly Regex Assignment=new Regex(@"^[ \t]*([^#;\[\]\s=]+)[ \t]*=[ \t]*");
  static readonly Regex KeyShape=new Regex(@"^[\p{L}\p{Nd}_.-]{1,145}$");
  internal WorldDocument(string text,string hash){
    source=text;Fingerprint=hash;
    int start=0,line=0;
    while(start<text.Length){
      int end=text.IndexOfAny(new[]{'\r','\n'},start);if(end<0)end=text.Length;
      string row=text.Substring(start,end-start);line++;
      int next=end+1;if(end<text.Length&&text[end]=='\r'&&next<text.Length&&text[next]=='\n')next++;
      int origin=start;start=next;
      string left=row.TrimStart();
      if(left.Length==0||left[0]=='#'||left[0]==';'||left[0]=='[')continue;
      Match m=Assignment.Match(row);
      if(!m.Success){Other++;continue;}
      string key=m.Groups[1].Value;
      bool safeKey=KeyShape.IsMatch(key);
      if(!safeKey)key="기타 항목 ("+line+"행)";
      var rule=WorldRule.Get(key);
      int a=m.Length,b=a;bool valid=true;
      bool quoted=a<row.Length&&row[a]=='"';
      if(quoted){
        a++;b=row.IndexOf('"',a);
        if(b<0){valid=false;b=row.Length;}
        else{
          string tail=row.Substring(b+1).TrimStart();
          valid=tail.Length==0||tail[0]=='#'||tail[0]==';';
        }
      }else{
        b=row.IndexOfAny(new[]{'#',';'},a);if(b<0)b=row.Length;
        while(b>a&&char.IsWhiteSpace(row[b-1]))b--;
      }
      string v=row.Substring(a,b-a);
      bool known=rule.Kind!="?";
      bool plain=Regex.IsMatch(v,@"^(?:[+-]?[0-9]{1,10}(?:\.[0-9]{1,9})?|true|false)$");
      bool echo=valid&&safeKey&&known&&!rule.Sensitive&&(plain||rule.Text&&quoted&&WorldRule.SafeText(v));
      string reason=rule.Lock;
      if(reason.Length==0&&(!valid||!echo||!known||!rule.Format(v)||(rule.Text&&!quoted)))reason="기존 값 형식 확인 필요";
      var info=new WorldRow{Rule=rule,Key=key,Line=line,Offset=origin+a,Length=b-a,Quoted=quoted,Hidden=!echo,Value=echo?v:null,Reason=reason};
      Rows.Add(info);
    }
    foreach(var group in Rows.GroupBy(x=>x.Key,StringComparer.OrdinalIgnoreCase)){
      if(group.Count()>1){foreach(var row in group)row.Duplicate=true;}
      else Single.Add(group.First().Key,group.First());
    }
  }
  internal static string Hash(byte[] bytes){using(var ms=new MemoryStream(bytes,false))return ServerFiles.Hash(ms);}
  internal static WorldDocument Open(string path){return ReadCurrent(path,null);}
  internal static WorldDocument ReadCurrent(string path,WorldDocument prior){
    byte[] b=File.ReadAllBytes(path);
    if(b.Length==0)throw new InvalidDataException("월드 설정이 비어 있습니다.");
    string hash=Hash(b);
    if(prior!=null&&prior.Fingerprint==hash)return prior;
    string text;
    try{text=new UTF8Encoding(false,true).GetString(b);}
    catch(DecoderFallbackException){throw new InvalidDataException("UTF-8 월드 설정만 편집할 수 있습니다. 파일은 그대로 유지했습니다.");}
    if(text.Length>0&&text[0]=='\uFEFF')text=text.Substring(1);
    if(text.Contains("\0"))throw new InvalidDataException("월드 설정 형식을 확인하세요. 파일은 그대로 유지했습니다.");
    return new WorldDocument(text,hash);
  }
  internal void EnsureSame(string path){
    if(ServerFiles.Hash(path)!=Fingerprint)throw new IOException("다른 곳에서 월드 설정이 바뀌었습니다. ‘다시 읽기’ 후 변경하세요.");
  }
  internal string Render(IDictionary<string,string> changes,bool model){
    var rewritten=new Dictionary<string,string>(StringComparer.Ordinal);
    foreach(var p in changes){
      WorldRow row;
      if(!Single.TryGetValue(p.Key,out row)||!row.Editable)throw new InvalidDataException("확인되지 않은 항목이나 보호된 항목은 변경할 수 없습니다.");
      if(!row.Rule.Valid(p.Value))throw new InvalidDataException(row.Key+"의 입력값을 확인하세요. "+row.Rule.TypeText+"   "+row.Rule.LimitInfo);
      if(p.Value!=row.Value)rewritten.Add(row.Key,p.Value);
    }
    Func<string,string> final=key=>changes.ContainsKey(key)?changes[key]:Single.ContainsKey(key)?Single[key].Value:null;
    if(changes.ContainsKey("StartPlayerLevel")||changes.ContainsKey("MaxPlayerLevel")){
      int low,high;
      if(!int.TryParse(final("StartPlayerLevel"),out low)||!int.TryParse(final("MaxPlayerLevel"),out high)||low<1||high>90||low>high)
        throw new InvalidDataException("시작 레벨은 최고 레벨 이하여야 합니다. 런처는 1~90레벨을 지원합니다.");
    }
    if(model){
      WorldRow row;
      if(final(Kanana.Flag)!="1"||!Single.TryGetValue("PlayerBots.AI.Model",out row)||!row.Quoted)
        throw new InvalidDataException("AI 모델 항목이 없거나 형식이 다릅니다. 원본을 확인하세요.");
      rewritten[row.Key]=Core.Model;
    }
    if((changes.ContainsKey(Kanana.Flag)||changes.ContainsKey("PlayerBots.Chat.Enable")||changes.ContainsKey("PlayerBots.Chat.WhisperResponse")||model)
         &&final(Kanana.Flag)=="1"&&(final("PlayerBots.Chat.Enable")!="1"||final("PlayerBots.Chat.WhisperResponse")!="1"))
      throw new InvalidDataException("AI 대화에는 봇 대화와 귓속말 응답이 모두 필요합니다. 두 항목을 활성화하거나 AI 대화를 꺼 주세요.");
    var output=new StringBuilder(source.Length+64);
    int at=0;
    foreach(var row in Rows){
      string v;
      if(!rewritten.TryGetValue(row.Key,out v))continue;
      output.Append(source,at,row.Offset-at);output.Append(v);at=row.Offset+row.Length;
    }
    output.Append(source,at,source.Length-at);
    return output.ToString();
  }
}
