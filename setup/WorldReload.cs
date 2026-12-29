using System;
using System.Collections.Generic;
using System.Globalization;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Text;

// Read-only observations, tied to the exact 8.1 r1 executable and its known
// configuration reader. No addresses, command strings or type definitions are
// accepted from the user's conf, network or a change request.
static class WorldReload {
  const int WorldBase=0x2266a30;
  [DllImport("kernel32.dll")]static extern IntPtr OpenProcess(uint access,bool inherit,uint process);
  [DllImport("kernel32.dll")]static extern bool ReadProcessMemory(IntPtr p,IntPtr at,byte[] bytes,IntPtr n,out IntPtr got);
  [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
  static readonly HashSet<string> Restart=new HashSet<string>(new[]{"WorldServerPort","GameType","RealmZone","MaxPlayerLevel","Expansion","DataDir","PlayerBots.ShouldPromptLLM","Console.Enable"},StringComparer.Ordinal);
  internal static bool Requires(string k){return Restart.Contains(k)||k.StartsWith("PlayerBots.AI.",StringComparison.Ordinal);}
  internal static bool Can(string k){
    var rule=WorldRule.Get(k);
    return !Requires(k)&&rule.Slot>=0x4a90&&rule.Slot<=0x51ff&&rule.SupportedType&&rule.Lock=="";
  }
  internal static bool Matches(Process p,IDictionary<string,string> values,HashSet<string> match){
    match.Clear();
    if(p==null||p.HasExited||!Environment.Is64BitProcess)return false;
    IntPtr h=OpenProcess(0x0010,false,(uint)p.Id);if(h==IntPtr.Zero)return false;
    try{
      var image=p.MainModule.BaseAddress;
      foreach(var pair in values){
        var key=pair.Key;
        if(!Can(key))continue;
        var rule=WorldRule.Get(key);
        var buf=new byte[rule.Switch?1:4];IntPtr got;
        if(!ReadProcessMemory(h,IntPtr.Add(image,WorldBase+rule.Slot),buf,(IntPtr)buf.Length,out got)||got.ToInt32()!=buf.Length)return false;
        bool same;
        if(rule.Switch)same=buf[0]==(pair.Value==rule.On?1:pair.Value==rule.Off?0:-1);
        else if(rule.Int){
          int v;same=int.TryParse(pair.Value,NumberStyles.Integer,CultureInfo.InvariantCulture,out v)&&BitConverter.ToInt32(buf,0)==v;
        }else{
          float v;same=float.TryParse(pair.Value,NumberStyles.Float,CultureInfo.InvariantCulture,out v)&&BitConverter.ToSingle(buf,0)==v;
        }
        if(same)match.Add(key);
      }
      return !p.HasExited;
    }catch{return false;}
    finally{CloseHandle(h);}
  }
  internal static string Session(ServerRuntime rt){return rt.World.Pid+" "+rt.World.Since.ToUniversalTime().Ticks;}
  internal static string Stamp(ServerRuntime rt){return Path.Combine(rt.Root,"KO_Patch","world-save.txt");}
  internal static bool PriorPending(ServerRuntime rt,string hash){
    if(!rt.World.Ready)return false;
    if(File.GetLastWriteTimeUtc(rt.WorldConf)<=rt.World.Since.ToUniversalTime())return false;
    try{
      string path=Stamp(rt);SafeFiles.NoLinks(rt.Root,path);
      return !File.Exists(path)||new FileInfo(path).Length>4096||
        File.ReadAllText(path)!=Session(rt)+" "+hash+" verified";
    }catch{return true;}
  }
}

// The dashboard always reports the saved values. A matching, per-session
// receipt can distinguish a verified reload from edits awaiting a restart.
// A missing / stale receipt never proves that a running world has applied a file.
sealed class SavedWorldState {
  readonly HashSet<string> keys=new HashSet<string>(StringComparer.Ordinal);
  string identity;
  internal bool Unknown;
  internal bool Pending(string key){return Unknown||keys.Contains(key);}
  internal bool AiPending{get{return Pending(Kanana.Flag)||Pending("PlayerBots.AI.Model")||Pending("PlayerBots.Chat.Enable")||Pending("PlayerBots.Chat.WhisperResponse");}}
  internal void Refresh(ServerRuntime rt){
    try{
      if(!rt.World.Ready){Unknown=false;identity=null;keys.Clear();return;}
      var written=File.GetLastWriteTimeUtc(rt.WorldConf);
      if(written<=rt.World.Since.ToUniversalTime()){Unknown=false;identity=null;keys.Clear();return;}
      string path=WorldReload.Stamp(rt);
      SafeFiles.NoLinks(rt.Root,path);
      string session=WorldReload.Session(rt);
      string time=session+" "+written.Ticks+" "+File.GetLastWriteTimeUtc(path).Ticks;
      if(time==identity)return;
      identity=time;Unknown=true;keys.Clear();
      if(!File.Exists(path)||new FileInfo(path).Length>65536)return;
      string receipt=File.ReadAllText(path);
      string prefix=session+" "+ServerFiles.Hash(rt.WorldConf)+" ";
      if(receipt==prefix+"verified"){Unknown=false;return;}
      if(!receipt.StartsWith(prefix+"pending\n",StringComparison.Ordinal))return;
      foreach(string k in receipt.Split('\n').Skip(1))if(k.Length>0)keys.Add(k);
      Unknown=keys.Count==0;
    }catch{identity=null;Unknown=true;keys.Clear();}
  }
}

// Only configuration and, on explicit request, the verified model are involved.
// There is no service start/stop, DB change, language patch or full setup here.
sealed class WorldSave {
  internal readonly WorldDocument Document;
  internal readonly ServerRuntime Rt;
  internal readonly Dictionary<string,string> Changes;
  internal readonly bool Model;
  internal readonly Snapshot Backup;
  internal readonly List<string> Applied=new List<string>();
  internal readonly List<string> Waiting=new List<string>();
  internal string Reason="",Outcome="",Session="",SavedHash="";
  internal bool Reload,WasOff,Sent,Verified,Written,Partial,Unknown;
  readonly string generated;
  readonly string local;
  readonly Dictionary<string,string> previous=new Dictionary<string,string>();
  internal WorldSave(string root,WorldDocument document,IDictionary<string,string> changes,bool model,string modelSource){
    Document=document;Model=model;local=modelSource;
    Changes=new Dictionary<string,string>(changes,StringComparer.Ordinal);
    Rt=new ServerRuntime(root);Rt.Poll();
    Backup=new Snapshot(root,null);
    if(Document==null||Document.Rows.Count==0)throw new InvalidDataException("월드 설정을 먼저 읽으세요.");
    SafeFiles.NoLinks(root,Rt.WorldConf);Document.EnsureSame(Rt.WorldConf);
    if(Rt.Issue!=null)throw new IOException("선택한 8.1 서버와 설정 파일의 상태를 확인할 수 없습니다. 서버 점검을 확인하세요.");
    if(!Rt.World.Off&&!Rt.World.Ready)throw new IOException("월드가 시작 또는 종료 중입니다. 상태가 확정된 뒤 다시 시도하세요.");
    generated=Document.Render(Changes,Model);
    foreach(var key in Changes.Keys)previous[key]=Document.Single[key].Value;
    Session=WorldReload.Session(Rt);WasOff=Rt.World.Off;
    if(Changes.Count==0&&!Model){Reason="변경한 항목이 없습니다.";return;}
    if(WasOff)Reason="현재 월드가 꺼져 있어 저장만 합니다. 자동으로 켜지 않습니다.";
    else if(Model||Changes.Keys.Any(WorldReload.Requires))Reason="재실행이 필요한 항목이 포함되어 전체 변경을 함께 보류합니다.";
    else if(!Changes.Keys.All(WorldReload.Can))Reason="리로드 지원을 확인할 수 없는 항목이 있어 전체 변경을 함께 보류합니다.";
    else if(Rt.Get("Console.Enable")!="1")Reason="서버 콘솔을 사용할 수 없어 저장만 합니다.";
    else if(WorldReload.PriorPending(Rt,Document.Fingerprint))Reason="이전에 저장한 변경이 실행 중인 월드와 일치하는지 확인할 수 없어 저장만 합니다.";
    else{
      var match=new HashSet<string>();
      using(var proc=Rt.World.Current()){
        if(proc!=null&&WorldReload.Matches(proc,previous,match)&&match.Count==previous.Count){
          // Don't mistake an unchanged numeric representation (e.g. 1.00)
          // for proof of a successful reload.
          var already=new HashSet<string>();
          if(WorldReload.Matches(proc,Changes,already)&&already.Count<Changes.Count)Reload=true;
          else Reason="현재 적용값과 수치가 같거나 확인할 수 없어 저장만 합니다.";
        }else Reason="실행 중인 월드의 현재 설정값을 대조할 수 없어 저장만 합니다.";
      }
    }
  }
  internal string Title {get{return Reload?"리로드로 적용하겠습니다":"다음 서버 재실행 시 적용됩니다";}}
  internal string Summary(){
    var b=new StringBuilder();
    b.AppendLine("worldserver.conf    •    변경 전 원본을 백업합니다.").AppendLine();
    foreach(var p in Changes.OrderBy(x=>Document.Single[x.Key].Line)){
      var row=Document.Single[p.Key];
      b.AppendLine(row.Line+"행   "+p.Key+"    ["+row.Status+"]");
      b.AppendLine("   "+row.Saved+"    →    "+row.Rule.View(p.Value));
    }
    if(Model)b.AppendLine("\r\nAI 대화용 카나나 모델의 무결성을 확인하고 필요한 파일만 설치합니다. 모델 연결을 저장합니다.");
    if(Changes.ContainsKey("PlayerBots.PlayerbotAmount"))b.AppendLine("\r\n봇 설정값과 실제 접속 수는 다를 수 있습니다. 접속 중인 봇은 메인에서 확인하세요.");
    if(Changes.ContainsKey("StartPlayerLevel"))b.AppendLine("시작 레벨은 새 캐릭터에 적용됩니다.");
    if(!Reload)b.AppendLine().AppendLine(Reason);
    return b.ToString();
  }
  internal void Prepare(WorkReport w){
    EnsureContext();
    if(Model){
      string target=Kanana.Target(Rt.Root);
      SafeFiles.NoLinks(Rt.Root,target);
      string source=Kanana.Prepare(Rt.Root,local,w);
      if(!Kanana.Valid(source,w))throw new IOException("카나나 모델 확인 실패로 월드 설정을 유지했습니다.");
      if(!ServerFiles.SamePath(target,source)){
        w.Check();EnsureContext();
        if(!Rt.World.Off&&File.Exists(target))throw new IOException("사용 중인 모델 교체가 필요합니다. 월드 서버를 직접 종료한 뒤 다시 저장하세요.");
        Backup.Commit(source,target);
        if(!Kanana.Valid(target,w))throw new IOException("설치한 모델의 확인값이 다릅니다. 월드 설정은 유지했습니다.");
      }
    }
    w.Check();EnsureContext();
  }
  internal void PrepareLocalOnly(WorkReport work){work.Check();EnsureContext();}
  void EnsureContext(){
    SafeFiles.NoLinks(Rt.Root,Rt.WorldConf);
    Document.EnsureSame(Rt.WorldConf);Rt.Poll();
    if(Rt.Issue!=null||Rt.World.Off!=WasOff||(!WasOff&&(!Rt.World.Ready||WorldReload.Session(Rt)!=Session)))
      throw new IOException("작업 중 월드의 상태가 바뀌었습니다. 설정을 다시 확인하세요.");
  }
  void Store(){
    EnsureContext();
    byte[] bytes=WorldOptions.Bytes(Rt.WorldConf,generated);
    string expected=WorldDocument.Hash(bytes);
    if(expected!=Document.Fingerprint){
      Backup.Save(Rt.WorldConf);
      var original=Path.Combine(Backup.Where,@"MOPPREMIUM\Repack\worldserver.conf");
      if(ServerFiles.Hash(original)!=Document.Fingerprint)throw new IOException("백업을 대조하지 못해 설정을 유지했습니다.");
      EnsureContext();
      SafeFiles.Atomic(Rt.WorldConf,bytes);
      Written=true;
    }
    SavedHash=ServerFiles.Hash(Rt.WorldConf);
    if(expected!=SavedHash||WorldOptions.Read(Rt.WorldConf)!=generated)throw new IOException("월드 설정 저장 결과가 다릅니다. 리로드를 중지했습니다.");
    var after=WorldDocument.Open(Rt.WorldConf);
    if(Changes.Any(p=>!after.Single.ContainsKey(p.Key)||after.Single[p.Key].Value!=p.Value))
      throw new IOException("저장값을 다시 읽어 확인할 수 없습니다. 리로드를 중지했습니다.");
    if(Model&&(!Kanana.Configured(new ServerRuntime(Rt.Root))))throw new IOException("저장한 AI 설정을 확인하지 못했습니다.");
    if(Backup.Used)Backup.Note("월드 설정 파일 저장 검증 완료   "+Changes.Count+"개"+(Model?" 및 AI 모델":""));
  }
  void Apply(){
    Rt.Reload(true);Rt.Poll();
    var matched=new HashSet<string>();
    if(!Rt.World.Ready||Rt.Issue!=null||WorldReload.Session(Rt)!=Session)throw new IOException("월드 상태가 바뀌었습니다.");
    using(var p=Rt.World.Current()){
      if(p==null||!WorldReload.Matches(p,previous,matched)||matched.Count!=previous.Count)throw new IOException("월드의 적용 전 값이 바뀌었습니다.");
      if(ServerFiles.Hash(Rt.WorldConf)!=SavedHash||p.HasExited)throw new IOException("저장 후 설정 또는 월드 상태가 바뀌었습니다.");
      if(!Native.TypeLine(p.Id,"reload config")){Outcome="리로드 명령 전송 실패";return;}
      Sent=true;
      int stable=0;
      var clock=Stopwatch.StartNew();
      while(clock.ElapsedMilliseconds<9000){
        Thread.Sleep(130);
        if(p.HasExited||!WorldReload.Matches(p,Changes,matched))throw new IOException("서버의 적용값 조회 실패");
        if(matched.Count==Changes.Count){
          if(++stable>=3)break;
        }else stable=0;
      }
      Rt.Poll();
      if(p.HasExited||!Rt.World.Ready||Rt.Issue!=null||WorldReload.Session(Rt)!=Session||ServerFiles.Hash(Rt.WorldConf)!=SavedHash)
        throw new IOException("월드 또는 저장 파일 변경");
      if(stable<3&&matched.Count==Changes.Count)throw new IOException("리로드 결과를 확인할 수 없습니다.");
      foreach(var k in Changes.Keys)if(matched.Contains(k))Applied.Add(k);
      Verified=stable>=3&&Applied.Count==Changes.Count;
      Partial=!Verified&&Applied.Count>0;
      Outcome=Verified?"리로드 후 서버 설정값 확인 완료":Partial?"일부 항목만 반영 확인":"리로드 결과 확인 실패";
    }
  }
  internal void Commit(WorkReport w){
    if(Changes.Count==0&&!Model)throw new InvalidOperationException("변경한 설정이 없습니다.");
    w.Send("원본 백업 및 월드 설정 저장",-1);
    Store();
    if(Reload){
      w.Send("리로드 후 실행 중인 월드의 값을 확인합니다.",-1);
      try{Apply();}catch{Outcome="리로드 결과 확인 불가";Unknown=true;Applied.Clear();Verified=false;}
    }else Outcome=Reason;
    foreach(string k in Changes.Keys)if(!Applied.Contains(k))Waiting.Add(k);
    if(Model)Waiting.Add("PlayerBots.AI.Model");
    if(Written){
      string stamp=WorldReload.Stamp(Rt);
      try{
        SafeFiles.NoLinks(Rt.Root,stamp);
        string marker=Session+" "+SavedHash+" "+(Verified?"verified":"pending");
        if(!Verified)marker+="\n"+string.Join("\n",Waiting);
        SafeFiles.Atomic(stamp,Encoding.UTF8.GetBytes(marker));
      }catch{Outcome+="  ·  적용 내역 기록 불가";}
    }
  }
  internal string Report(){
    var b=new StringBuilder("설정 파일 저장 및 재확인 완료\r\n");
    if(Applied.Count>0){
      b.AppendLine("\r\n현재 월드에서 적용값 확인   "+Applied.Count+"개");
      foreach(string k in Applied)b.AppendLine("   "+k+"    "+Document.Single[k].Rule.View(Changes[k]));
    }
    if(Waiting.Count>0){
      b.AppendLine("\r\n"+(Reload?"현재 적용 미확인 · 재실행 대기":"재실행 대기")+"   "+Waiting.Count+"개");
      foreach(string k in Waiting)b.AppendLine("   "+k+(Changes.ContainsKey(k)?"    "+Document.Single[k].Rule.View(Changes[k]):"   카나나 모델"));
      b.AppendLine("\r\n다음 서버 재실행 시 적용됩니다");
    }
    if(Changes.ContainsKey("PlayerBots.PlayerbotAmount"))b.AppendLine("\r\n접속 봇이 많으면 서버를 끈 뒤 월드 설정 → 지역 배치에서 조정할 수 있습니다.");
    if(Backup.Used)b.AppendLine("\r\n원본 백업\r\n"+Backup.Where);
    return b.ToString();
  }
}
