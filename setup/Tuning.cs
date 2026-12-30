using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;

// User-selectable starting points for a local client and server. These are
// launcher policies, not Blizzard presets, safety thresholds or FPS targets.
sealed class TuningProfile {
  internal readonly string Name;
  internal readonly string[] Values;
  internal bool AI{get{return Values[1]=="1";}}
  TuningProfile(string name,int bots,bool ai,int view,int particles,int detail,int shadow){
    Name=name;
    Values=new[]{bots.ToString(),ai?"1":"0",view.ToString(),particles.ToString(),detail.ToString(),shadow.ToString()};
  }
  internal static readonly TuningProfile[] Choices={
    new TuningProfile("저사양",100,false,400,10,25,512),
    new TuningProfile("중사양",200,true,600,20,40,1024),
    new TuningProfile("고사양",300,true,800,40,60,2048)
  };
  internal static int Suggest(Health h,int threads,out string reason){
    var sample=h.Data;
    double ram=sample.RamTotal/1073741824d,vram=sample.VramTotal/1073741824d;
    if(threads<1||!(ram>0&&ram<131072)||!(vram>0&&vram<131072)||
      new[]{sample.Cpu,sample.Ram,sample.Gpu,sample.Vram}.Any(v=>!v.HasValue||!(v.Value>=0&&v.Value<=100))){
      reason=h.Pc==Level.Checking?"사양·사용률 측정 중입니다.":"측정하지 못한 값이 있어 자동 추천을 보류합니다.";
      return -1;
    }
    int size=threads>=12&&ram>=30&&vram>=7.5?2:threads>=6&&ram>=15&&vram>=3.5?1:0;
    if(h.Pc==Level.High||h.Server==Level.High||sample.Model==ModelState.MemoryError||sample.Model==ModelState.VideoMemoryError){
      reason="지속 부하 또는 모델 메모리 오류를 확인해 낮은 설정부터 제안합니다.";return 0;
    }
    if(h.Pc==Level.Medium||h.Server==Level.Medium){
      reason="지속 부하가 있어 사양 기준보다 한 단계 낮춰 비교합니다.";return Math.Max(0,size-1);
    }
    if(h.Pc==Level.Unknown||h.Pc==Level.Checking||h.Server==Level.Checking||h.Server==Level.Unknown){
      reason="부하 판정 대기 · 장치 용량으로만 고른 임시 후보입니다.";return size;
    }
    reason="논리 CPU 수와 RAM·전용 VRAM 용량을 기준으로 고른 비교 후보입니다.";
    return size;
  }
}

sealed class TuningState {
  internal readonly string Root,Game;
  internal readonly WorldDocument Doc;
  internal const int AiSlot=6,MapSlot=7,Count=8;
  internal readonly int Cores=ThreadAdvice.PhysicalCores();
  internal readonly int MapBudget;
  internal readonly string[] Values=Enumerable.Repeat("확인 불가",Count).ToArray();
  internal readonly bool[] Allowed=new bool[Count];
  internal readonly string OriginalGame,GameHash,GameIssue,WorldIssue;
  internal readonly bool ModelPresent,Active,OtherModel;
  internal readonly bool WorldOn,CanReadOffline;
  internal readonly int WorldPid;
  internal FieldReport Placement;
  internal BotLive Live;
  internal BotPopulation.Location Seen;
  internal int ActiveFields{get{return Seen==null?0:Seen.Zones;}}
  internal BotPopulation.Location Projection(BotBudget target){
    return target==null||!target.Follow||Seen==null?null:Placement.Population.Build(target).Recount(Seen);
  }
  internal string PlacementIssue;
  internal bool Reserved;
  internal BotBudget Budget{get{return Placement!=null&&Placement.Population!=null?Placement.Population.Current:null;}}
  internal void Attach(FieldReport report,Snap s){
    var now=DateTime.UtcNow;
    Placement=report;Live=WorldOn&&s!=null&&s.WorldPid==WorldPid?BotLive.From(s,now):null;
    Seen=null;PlacementIssue=null;
    if(Budget==null){PlacementIssue=report==null?"DB 배치 조회 필요":report.PopulationIssue??"배치 확인 불가";return;}
    if(Reserved){PlacementIssue="봇 배치 예약 중 · 봇 설정에서 확인";return;}
    if(Read("PlayerBots.PlayerbotEnableWorld")!="1"){PlacementIssue="필드 봇 꺼짐 · 기존 설정 유지";return;}
    if(Budget.Follow&&!BotLayout.ReadyForDynamic(Doc)){PlacementIssue="동적 관리 설정 확인 필요";return;}
    if(WorldOn){
      if(Live==null){PlacementIssue="실시간 인원 확인 후 다시 진단";return;}
      if(Live.Unknown>0){PlacementIssue="역할 미확인 "+Live.Unknown+"명 · 다시 진단";return;}
      if(Budget.Follow){
        var areas=Placement.Population.Active(report,s,now);
        if(areas==null){PlacementIssue="유저 위치 확인 후 다시 진단";return;}
        Seen=areas;
      }
    }else if(!CanReadOffline)PlacementIssue="서버 시작 또는 종료 후 다시 진단";
    if(Budget.Total==0)PlacementIssue="모든 배치 꺼짐 · 직접 설정 필요";
  }
  internal BotBudget Proposal(TuningProfile profile){
    if(profile==null||!Allowed[0]||Reserved||WorldIssue!=null||Budget==null||PlacementIssue!=null||WorldOn&&Live==null)return null;
    return BotAdvisor.Pick(Budget,BotBudget.Number(profile.Values[0]),Live,ActiveFields);
  }
  internal void ConfirmSample(Snap s){
    if(!WorldOn)return;
    var now=DateTime.UtcNow;
    var observed=BotLive.From(s,now);
    var areas=Budget.Follow?Placement.Population.Active(Placement,s,now):null;
    if(observed==null||Live==null||s.WorldPid!=WorldPid||observed.Unknown!=0||observed.Other!=Live.Other||
       Budget.Follow&&(areas==null||!areas.SameAreas(Seen)))
      throw new IOException("접속 현황이나 배치 기준이 달라졌습니다. 다시 진단해 주세요.");
  }
  internal readonly string Whisper,Chat;
  internal static bool CanSet(string text,string key){
    if(text==null||text.Contains("\0")||!TuningKeys.Graphics.Contains(key))return false;
    int n=Regex.Matches(text,@"(?im)^[ \t]*SET[ \t]+"+Regex.Escape(key)+@"(?=[ \t""\r\n]|$)").Count;
    if(n>1||n==1&&TuningKeys.Number(Language.Setting(text,key))=="—")return false;
    try{Language.Set(text,key,"1");return true;}catch(InvalidDataException){return false;}
  }
  string Read(string k){
    WorldRow row;
    return Doc!=null&&Doc.Single.TryGetValue(k,out row)&&row.Editable&&row.Rule.Valid(row.Value)?row.Value:null;
  }
  internal TuningState(string root,string file){
    Root=root;Game=file;
    try{
      var rt=new ServerRuntime(root);rt.Poll();
      if(rt.Issue!=null)throw new IOException();
      SafeFiles.NoLinks(root,rt.WorldConf);
      Doc=WorldDocument.Open(rt.WorldConf);
      WorldOn=rt.World.Ready&&rt.Sql.Ready;CanReadOffline=!rt.Busy;WorldPid=rt.World.Pid;
      Reserved=PendingBots.Stamp(root)!=null;
      MapBudget=ThreadAdvice.Available(rt.Get("UseProcessors"));
      var amount=Read(MapWorkers.Bots);var flag=Read(Kanana.Flag);
      if(amount!=null){Allowed[0]=true;Values[0]=amount;}
      if(flag!=null){Allowed[1]=true;Values[1]=flag;}
      foreach(int index in new[]{AiSlot,MapSlot}){
        string value=Read(index==AiSlot?ThreadAdvice.AI:MapWorkers.Key);
        int threads;
        if(int.TryParse(value,out threads)){
          Values[index]=value;
          Allowed[index]=threads>0;
        }
      }
      Chat=Read(TuningKeys.Chat);Whisper=Read(TuningKeys.Whisper);
      ModelPresent=Package.Model.Size(Kanana.Target(root));
      string model=rt.Get("PlayerBots.AI.Model");
      OtherModel=!String.IsNullOrWhiteSpace(model)&&!String.Equals(model,Core.Model,StringComparison.OrdinalIgnoreCase);
    }catch{WorldIssue="월드 설정 확인 불가";}
    try{
      if(InstallState.CheckGame(file)!=Present.Yes){GameIssue="호환 게임 확인 필요";return;}
      Active=Language.Running(Path.GetDirectoryName(file));
      var path=TuningKeys.ConfigPath(file);
      OriginalGame=TuningKeys.ClientText(file);
      GameHash=File.Exists(path)?ServerFiles.Hash(path):null;
      if(GameHash!=null&&WorldDocument.Hash(WorldOptions.Bytes(path,OriginalGame))!=GameHash)throw new IOException();
      if(Active)GameIssue="게임을 종료해야 그래픽 저장 가능";
      for(int i=0;i<4;i++){
        var key=TuningKeys.Graphics[i];
        var current=Language.Setting(OriginalGame,key);
        bool ok=CanSet(OriginalGame,key);
        Values[i+2]=ok?(current==""?"미지정":TuningKeys.Number(current)):"형식 확인";
        Allowed[i+2]=!Active&&ok;
      }
    }catch{GameIssue="게임 설정 확인 불가";for(int i=2;i<6;i++)Allowed[i]=false;}
  }
  // Check the effective choices including the user's opt-ins. An unchecked
  // "enable AI" or "enable bots" must not implicitly enable thread changes.
  internal int Threads(int slot,TuningProfile preset,bool setBots,bool setAI){
    if(preset==null||slot!=MapSlot&&slot!=AiSlot||!Allowed[slot]||WorldIssue!=null)return 0;
    if(slot==AiSlot){
      if(!Allowed[1]||OtherModel||!ModelPresent||Cores>Environment.ProcessorCount||
         !(setAI?preset.AI:Values[1]=="1"))return 0;
      return ThreadAdvice.ForAI(Cores);
    }
    int bots,maps;
    if(!Allowed[0]||!int.TryParse(setBots?preset.Values[0]:Values[0],out bots)||!int.TryParse(Values[slot],out maps))return 0;
    return ThreadAdvice.ForMaps(Cores,Environment.ProcessorCount,MapBudget,bots,maps);
  }
  internal bool Possible(int index,TuningProfile preset){
    if(index<0||index>=AiSlot||!Allowed[index])return false;
    if(index==0){
      var planned=Proposal(preset);
      return planned!=null&&(Values[0]=="0"||!planned.Same(Budget));
    }
    if(index==1&&preset.AI&&(Chat==null||Whisper==null||!ModelPresent||OtherModel))return false;
    return Values[index]!=preset.Values[index]||index==1&&preset.AI&&(Chat!="1"||Whisper!="1");
  }
  internal static string Show(int n,string value){
    if(n>=AiSlot&&TuningKeys.Number(value)!="—")return value+"개";
    return n==1?(value=="1"?"켜짐":value=="0"?"꺼짐":value):n==0&&TuningKeys.Number(value)!="—"?value+"명":value;
  }
}

sealed class TuningPlan {
  internal readonly TuningState State;
  internal readonly TuningProfile Preset;
  internal readonly WorldSave Server;
  internal readonly string Preview,ClientText;
  internal readonly Snapshot ClientBackup;
  internal readonly List<string> Selected=new List<string>();
  internal bool ClientSaved,Restored;
  internal readonly BotBudget Planned;
  internal bool PopulationApplied,PopulationQueued;
  internal FieldReport Persisted;
  internal TuningPlan(TuningState state,TuningProfile preset,bool[] selected){
    State=state;Preset=preset;
    if(!TuningProfile.Choices.Contains(preset)||selected==null||(selected.Length!=6&&selected.Length!=TuningState.Count)||!selected.Any(x=>x))
      throw new IOException("변경할 항목을 먼저 선택하세요.");
    var diff=new StringBuilder();
    var edits=new Dictionary<string,string>();
    bool enable=false;
    var text=state.OriginalGame;
    for(int i=0;i<selected.Length;i++){
      if(!selected[i])continue;
      if(i>=TuningState.AiSlot){
        int workers=state.Threads(i,preset,selected[0],selected[1]);
        string key=i==TuningState.AiSlot?ThreadAdvice.AI:MapWorkers.Key;
        string next=workers.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if(workers<=0||state.Values[i]==next||!state.Doc.Single[key].Rule.Valid(next))
          throw new IOException("스레드 비교 조건이 바뀌었습니다. 다시 진단하세요.");
        edits.Add(key,next);
        continue;
      }
      if(!state.Possible(i,preset))throw new IOException("수정할 값을 다시 확인하세요.");
      string value=preset.Values[i];
      if(i==0){
        Planned=state.Proposal(preset);
        if(Planned==null)throw new IOException("접속 총원 기준을 다시 확인하세요.");
        // Positive PlayerbotAmount is not a limit. Only re-enable when the
        // user explicitly checks the opt-in row with the old switch at zero.
        if(state.Values[0]=="0")edits.Add(MapWorkers.Bots,value);
      }
      else if(i==1){
        enable=preset.AI;
        if(state.Values[1]!=value)edits.Add(Kanana.Flag,value);
        if(enable){
          if(state.Chat!="1")edits.Add(TuningKeys.Chat,"1");
          if(state.Whisper!="1")edits.Add(TuningKeys.Whisper,"1");
        }
      }else{
        var key=TuningKeys.Graphics[i-2];
        text=Language.Set(text,key,value);Selected.Add(key);
        diff.AppendLine("   "+TuningKeys.Labels[i-2]+"   "+key+"     "+state.Values[i]+"  →  "+value);
      }
    }
    var body=new StringBuilder(preset.Name+" 비교안   ·   체크한 항목만 변경합니다.\r\n");
    if(Planned!=null){
      body.AppendLine().AppendLine("접속 봇 목표 "+preset.Values[0]+"명  ·  하드웨어별 비교 기준");
      body.AppendLine(BotAdvisor.Explain(state.Placement.Population,Planned,state.Live,state.WorldOn,true));
      var forecast=state.Projection(Planned);
      if(state.Live==null)body.AppendLine("서버 꺼짐 · 실제 총원과 기타 봇은 미측정입니다."+(Planned.Follow?" 유저 필드 1곳과 결투 지점 전체를 가정합니다.":""));
      else{
        if(forecast!=null)body.AppendLine("진단 시 유저 필드 "+forecast.Zones+"곳   ·   "+forecast.Summary+
          "\r\n"+(forecast.Zones==0?"유저 필드가 없어 필드 한 곳에 배치할 수량으로 제안합니다. ":"")+"지역이 바뀌면 활성화할 결투 지점과 필드 수가 달라집니다. 모든 결투 지점 몫을 남겨 계산했습니다.");
        body.AppendLine("배치 예상 "+(forecast==null?Planned.Total:forecast.Expected)+"명 + 측정한 기타 "+state.Live.Other+
          "명   =   "+((forecast==null?Planned.Total:forecast.Expected)+state.Live.Other)+"명 예상");
      }
      if(state.Values[0]=="0")body.AppendLine("직접 체크한 봇 기능을 다시 켭니다.");
    }
    if(edits.Any()){
      Server=new WorldSave(state.Root,state.Doc,edits,enable,enable?Kanana.Target(state.Root):null);
      body.AppendLine().AppendLine(Server.Title).AppendLine(Server.Summary());
      if(edits.ContainsKey(ThreadAdvice.AI))
        body.AppendLine("로컬 AI 스레드   ·   물리 "+state.Cores+"코어를 기준으로 비교합니다. 다음 월드 실행 시 반영됩니다.");
      if(edits.ContainsKey(MapWorkers.Key))
        body.AppendLine("맵 스레드   ·   물리 코어, 사용 가능 CPU와 봇 설정을 고려합니다. 직접 변경하면 자동 조절을 중지합니다.");
      if(enable)body.AppendLine("로컬 AI와 일반 봇 대화·귓속말 응답을 켭니다. 설치한 로컬 모델의 무결성을 확인합니다.");
    }
    if(Selected.Count>0){
      ClientText=text;
      ClientBackup=new Snapshot(state.Root,Path.GetDirectoryName(state.Game));
      CheckGame();
      body.AppendLine("\r\nWTF\\Config.wtf   ·   원본 백업 후 다음 게임 실행 시 사용").Append(diff);
    }
    Preview=body.AppendLine("\r\n서버와 게임은 자동으로 시작하거나 종료하지 않습니다.").ToString();
  }
  void CheckGame(){
    string path=TuningKeys.ConfigPath(State.Game);
    if(InstallState.CheckGame(State.Game)!=Present.Yes||Language.Running(Path.GetDirectoryName(State.Game)))
      throw new IOException("게임을 종료하고 설치 경로를 다시 확인하세요.");
    SafeFiles.NoLinks(Path.GetDirectoryName(State.Game),path);
    if((File.Exists(path)?ServerFiles.Hash(path):null)!=State.GameHash)
      throw new IOException("미리보기 후 Config.wtf가 바뀌었습니다. 다시 진단하세요.");
  }
  internal void Prepare(WorkReport work){
    if(Planned!=null){
      var rt=new ServerRuntime(State.Root);rt.Poll();
      BotStore.CheckConfig(rt,State.Doc,Planned);
      if(State.WorldOn?(!rt.World.Ready||rt.World.Pid!=State.WorldPid):rt.Busy)throw new IOException("서버 상태가 달라졌습니다. 다시 진단하세요.");
      if(PendingBots.Stamp(State.Root)!=null)throw new IOException("기존 예약을 먼저 확인하세요.");
      var verified=new Core(work){Root=State.Root}.QueryFields(!State.WorldOn).Population;
      if(verified==null||verified.Fingerprint!=State.Placement.Population.Fingerprint)
        throw new IOException("DB 배치가 변경되었습니다. 다시 진단하세요.");
    }
    if(ClientText!=null)CheckGame();
    if(Server==null)return;
    if(Server.Changes.ContainsKey(ThreadAdvice.AI)&&
       (ThreadAdvice.PhysicalCores()!=State.Cores||!Package.Model.Size(Kanana.Target(State.Root))))
      throw new IOException("CPU 또는 모델이 달라졌습니다. 다시 진단하세요.");
    if(Server.Model){
      string file=Kanana.Target(State.Root);
      SafeFiles.NoLinks(State.Root,file);
      if(!Kanana.Valid(file,work))throw new IOException("로컬 AI 모델 검증 실패 · 간편 설치에서 먼저 확인하세요.");
    }
    // No package download from this page. Use only a locally verified model.
    Server.PrepareLocalOnly(work);
  }
  internal string Commit(WorkReport work){
    work.Check();
    string expected=null;
    try{
      if(ClientText!=null){
        CheckGame();
        var p=TuningKeys.ConfigPath(State.Game);
        byte[] bytes=WorldOptions.Bytes(p,ClientText);expected=WorldDocument.Hash(bytes);
        ClientBackup.Save(p);
        if(State.GameHash!=null&&ServerFiles.Hash(Path.Combine(ClientBackup.Where,@"Client\WTF\Config.wtf"))!=State.GameHash)
          throw new IOException("게임 설정 백업을 확인하지 못했습니다.");
        CheckGame();
        SafeFiles.Atomic(p,bytes);ClientSaved=true;
        if(ServerFiles.Hash(p)!=expected||WorldOptions.Read(p)!=ClientText||Selected.Any(k=>Language.Setting(ClientText,k)!=Preset.Values[Array.IndexOf(TuningKeys.Graphics,k)+2]))
          throw new IOException("게임 설정 저장 결과가 다릅니다.");
        ClientBackup.Note("선택한 그래픽 설정 "+Selected.Count+"개를 저장하고 확인했습니다.");
      }
      if(Server!=null){Server.Commit(work);MapWorkers.ManualChange(Server);}
      if(Planned!=null){
        var doc=State.Doc;
        if(Server!=null&&Server.Written){
          doc=WorldDocument.Open(Server.Rt.WorldConf);
          if(doc.Fingerprint!=Server.SavedHash)throw new IOException("저장된 월드 설정을 확인하세요.");
        }
        if(!Planned.Same(State.Budget)){
          var job=new Core(work){Root=State.Root};
          job.SaveBotBudget(doc,State.Placement.Population,Planned,State.WorldOn);
          PopulationQueued=job.BotReserved;PopulationApplied=job.ZoneVerified;
          Persisted=job.VerifiedFields;
          if(!PopulationQueued&&!PopulationApplied)throw new IOException("배치 저장을 확인하지 못했습니다.");
        }
      }
    }catch(Exception ex){
      if(ClientSaved&&(Server==null||!Server.Written)){
        try{
          var p=TuningKeys.ConfigPath(State.Game);
          SafeFiles.NoLinks(Path.GetDirectoryName(State.Game),p);
          if(!Language.Running(Path.GetDirectoryName(State.Game))&&ServerFiles.Hash(p)==expected){
            if(State.GameHash!=null){
              byte[] b=File.ReadAllBytes(Path.Combine(ClientBackup.Where,@"Client\WTF\Config.wtf"));
              if(WorldDocument.Hash(b)==State.GameHash){SafeFiles.Atomic(p,b);Restored=ServerFiles.Hash(p)==State.GameHash;}
            }else{
              // It did not exist before this plan. Preserve the uncommitted copy in the backup.
              var keep=Path.Combine(Path.GetDirectoryName(p),"Config.wtf."+Guid.NewGuid().ToString("N")+".cancelled");
              File.Move(p,keep);Restored=!File.Exists(p);
            }
          }
        }catch{Restored=false;}
      }
      throw new IOException(ex.Message+(Planned==null?"":"\n봇 배치 결과는 봇 설정에서 다시 확인하세요."+
        (Server!=null&&Server.Written?" 월드 설정 파일은 저장되었습니다.":""))+(ClientSaved?Restored?"\n게임 설정 원복 확인":"\n게임 설정 확인 필요   "+ClientBackup.Where:"")+
        (Server!=null&&Server.Backup.Used?"\n월드 백업   "+Server.Backup.Where:""),ex);
    }
    var result=new StringBuilder();
    if(PopulationQueued||PopulationApplied)result.AppendLine(PopulationQueued?"봇 배치 예약 저장 · 다음 런처 월드 시작 직전에 검증 후 적용":"봇 배치 DB 저장·재확인 완료 · 다음 월드 시작 시 적용")
      .AppendLine(Planned.Summary).AppendLine(Planned.TotalLabel);
    if(Server!=null)result.AppendLine(Server.Report()).AppendLine(Server.Outcome);
    if(ClientSaved)result.AppendLine().AppendLine("게임 그래픽 "+Selected.Count+"개 저장·재확인 완료   ·   다음 게임 실행 시 사용").AppendLine("게임 백업   "+ClientBackup.Where);
    return result.ToString();
  }
}
