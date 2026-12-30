using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

sealed class Option {
  internal readonly string Key,Label,Hint;
  internal readonly decimal Min,Max;
  internal readonly int Precision;
  internal readonly string[] Values,Names;
  internal Option(string key,string name,string hint,decimal min,decimal max,int precision) {
    Key=key;Label=name;Hint=hint;Min=min;Max=max;Precision=precision;
  }
  internal Option(string key,string name,string hint,string[] values,string[] names) {
    Key=key;Label=name;Hint=hint;Values=values;Names=names;
  }
  internal bool Valid(string v) {
    if(Values!=null)return Values.Contains(v);
    decimal x;
    return Regex.IsMatch(v,@"^[0-9]+(?:\.[0-9]+)?$") &&
      decimal.TryParse(v,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out x)&& x>=Min&&x<=Max && decimal.Round(x,Precision)==x;
  }
  internal string Meaning(string value) {
    if(Values==null)return value;
    int i=Array.IndexOf(Values,value);
    return i<0?value:Names[i];
  }
}
static class WorldOptions {
  internal static readonly Option[] Fields={
    new Option("GameType","서버 유형","일반 또는 전쟁 서버",new[]{"0","1","4","6","8","16"},new[]{"일반 (PvE)","전쟁 (PvP)","일반 (4)","역할 수행","역할 수행 전쟁","자유 전투"}),
    new Option("PlayerBots.PlayerbotAmount","봇 인원","설정 범위 0~1,000명 · 0은 끄기 · 실제 접속 수는 지역 배치 등에 따라 달라집니다.",0,1000,0),
    new Option("Rate.XP.Kill","처치 경험치","몬스터 처치 보상 배율",0,100,2),
    new Option("Rate.XP.Quest","퀘스트 경험치","퀘스트 완료 보상 배율",0,100,2),
    new Option("Rate.XP.Explore","탐험 경험치","새 지역 발견 보상 배율",0,100,2),
    new Option("Rate.Drop.Money","골드 획득","몬스터가 떨어뜨리는 돈의 배율",0,100,2),
    new Option("Rate.Reputation.Gain","평판 획득","평판 보상 배율",0,100,2),
    new Option("AllowTwoSide.Interaction.Group","진영 간 파티","얼라이언스와 호드의 파티 허용",new[]{"0","1"},new[]{"분리","함께 가능"}),
    new Option("StartPlayerLevel","시작 레벨","새 캐릭터에만 적용",1,90,0),
    new Option("MaxPlayerLevel","최고 레벨","판다리아 최대 90레벨",1,90,0)
  };
  internal static Option Field(string key){return Fields.FirstOrDefault(f=>f.Key==key);}
  internal static bool IsStock(string name,string text) {
    var h=ServerFiles.Hash(new MemoryStream(Encoding.UTF8.GetBytes(text.Replace("\r\n","\n"))));
    return (name=="worldserver"&&h=="42B31C424D6F064AB47110FDD827FBA408DA6E3380997775E14CB8298D32E08C")||
           (name=="authserver"&&h=="49E2C2911B31936C18F210A726142E42871CD72764C9A6AF098A1F18258A320F");
  }
  internal static byte[] Bytes(string path,string text) {
    bool bom=false;
    if(File.Exists(path))using(var s=File.OpenRead(path))bom=s.ReadByte()==239 && s.ReadByte()==187 && s.ReadByte()==191;
    if(text.Length>0 && text[0]=='\uFEFF')text=text.Substring(1);
    var u=new UTF8Encoding(bom,true);
    return u.GetPreamble().Concat(u.GetBytes(text)).ToArray();
  }
  internal static string Read(string path) {
    if(!File.Exists(path))return "";
    try{return new UTF8Encoding(false,true).GetString(File.ReadAllBytes(path)).TrimStart('\uFEFF');}
    catch(DecoderFallbackException){throw new InvalidDataException(Path.GetFileName(path)+"이 UTF-8 형식이 아닙니다. 원본을 보존하고 중단했습니다.");}
  }
  // A modified line retains its exact indentation, spacing and any inline comment.
  internal static string Put(string text,string key,string value) {
    if(!Regex.IsMatch(key,@"^[A-Za-z][a-zA-Z0-9.]*$") || value.Contains("\n") || value.Contains("\r"))
      throw new InvalidDataException("설정 이름이나 값이 올바르지 않습니다.");
    var r=new Regex(@"(?m)^([ \t]*"+Regex.Escape(key)+@"[ \t]*=[ \t]*)(""[^""\r\n]*""|[^#;\r\n \t]+)([ \t]*(?:[#;][^\r\n]*)?)(?=\r?$)");
    if(r.IsMatch(text))return r.Replace(text,m=>m.Groups[1].Value+value+m.Groups[3].Value);
    if(Regex.IsMatch(text,@"(?m)^[ \t]*"+Regex.Escape(key)+@"[ \t]*=")) throw new InvalidDataException(key+" 기존 값의 형식을 확인하세요.");
    string nl=text.Contains("\r\n") || !text.Contains("\n")?"\r\n":"\n";
    return text+(text.Length==0||text.EndsWith("\n")?"":nl)+key+" = "+value+nl;
  }
  // Korean clients check the realm time zone independently of the server's name filter.
  // Zone 6 selects Korea. A zero strictness preserves both Hangul and existing non-Korean player names.
  internal static string KoreanNames(string text) {
    return Put(Put(text,"RealmZone","6"),"StrictPlayerNames","0");
  }
  internal static void EnsureNamesBeforeStart(ServerRuntime rt) {
    if(!rt.World.Off)return;
    ServerFiles.RequireBase(rt.Root,false);
    string file=rt.WorldConf;
    SafeFiles.NoLinks(rt.Root,file);
    string original=Read(file);
    if(string.IsNullOrWhiteSpace(original))throw new IOException("월드 설정 파일을 확인하세요.");
    // A previous installation may have deliberately changed its name policy.
    // Apply defaults when installing the patch, never undo a later manual edit.
    if(!IsStock("worldserver",original))return;
    string desired=KoreanNames(original);
    if(desired==original)return;
    rt.Poll();
    if(!rt.World.Off||rt.Issue!=null||Read(file)!=original)throw new IOException("서버 또는 월드 설정이 변경되어 이름 설정을 보류했습니다.");
    var backup=new Snapshot(rt.Root,null);
    backup.Replace(file,Bytes(file,desired));
    if(Read(file)!=desired)throw new IOException("한글 캐릭터 이름 설정을 검증하지 못했습니다. "+backup.Where);
    backup.Note("캐릭터 이름   ·   한국 지역 및 한글 이름 허용");
    rt.Reload(true);
    if(rt.Issue!=null||rt.Get("RealmZone")!="6"||rt.Get("StrictPlayerNames")!="0")
      throw new IOException("한글 캐릭터 이름 설정을 다시 확인하세요. "+backup.Where);
    rt.Log("한글 캐릭터 이름 허용   ·   변경 전 백업 "+backup.Where);
  }
  internal static string Change(string text,Dictionary<string,string> edits) {
    foreach(var p in edits) {
      Option f=Field(p.Key);
      if((f==null||!f.Valid(p.Value)) && !(p.Key=="PlayerBots.AI.Enabled"&&p.Value=="0")&&
         !(p.Key==MapWorkers.Key&&(p.Value=="1"||p.Value=="2"||p.Value=="4")))
        throw new InvalidDataException("허용 범위를 벗어난 설정입니다. "+p.Key);
      text=Put(text,p.Key,p.Value);
    }
    if(edits.ContainsKey("MaxPlayerLevel")||edits.ContainsKey("StartPlayerLevel")){
      int start=Value(text,"StartPlayerLevel",1),end=Value(text,"MaxPlayerLevel",90);
      if(start>end)throw new InvalidDataException("시작 레벨을 최고 레벨 이하로 입력하세요.");
    }
    return text;
  }
  static int Value(string text,string key,int fallback){
    var matches=Regex.Matches(text,@"(?m)^[ \t]*"+key+@"[ \t]*=[ \t]*(\d+)");
    return matches.Count==0?fallback:int.Parse(matches[matches.Count-1].Groups[1].Value);
  }
}
