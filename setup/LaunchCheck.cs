using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

enum BeforeStart { Ready, Checking, MissingServer, MissingKo, MissingGame, Update, InstallModel, Install, Failed, Offline }

sealed class LaunchCheck {
  internal BeforeStart Result;
  internal string Message;
  internal int Destination;
  internal string[] Required=new string[0];
  internal InstallState Local;
  internal ReleaseStatus[] Versions;
  internal static LaunchCheck Stop(BeforeStart result,string message,int destination=0){
    return new LaunchCheck{Result=result,Message=message,Destination=destination};
  }
  internal static LaunchCheck Inspect(InstallState v,ReleaseStatus[] releases,bool game,bool server){
    if(v==null||server&&(v.Server==Present.Checking||v.Korean==Present.Checking)||game&&v.Game==Present.Checking)
      return Stop(BeforeStart.Checking,"설치 상태를 확인 중입니다. 잠시 후 다시 시도하세요.");
    if(server){
      if(v.Server==Present.No)return Stop(BeforeStart.MissingServer,"서버가 설치되어 있지 않습니다. 서버를 설치하세요");
      if(v.Server!=Present.Yes)return Stop(BeforeStart.Failed,"서버 설치를 확인할 수 없습니다. 간편 설치에서 서버 폴더와 월드 파일을 확인하세요.");
      if(v.Korean==Present.No)return Stop(BeforeStart.MissingKo,"한글 패치가 설치되어 있지 않습니다. 간편 설치에서 한글 패치를 적용하세요.");
      if(v.Korean!=Present.Yes)return Stop(BeforeStart.Failed,"한글 패치 적용 여부를 확인할 수 없습니다. 간편 설치에서 다시 확인하세요.");
    }
    if(server&&!game){
      if(v.Model==Present.Checking)return Stop(BeforeStart.Checking,"AI 대화 설정과 모델을 확인 중입니다.");
      if(v.Model==Present.Failed)return Stop(BeforeStart.Failed,"AI 대화 설정과 모델을 확인할 수 없습니다. 월드 설정을 확인하세요.",3);
      if(v.EnabledAI&&!v.Ai)return Stop(BeforeStart.InstallModel,"AI 대화가 켜져 있지만 로컬 AI 모델이 준비되지 않았습니다. 간편 설치에서 모델을 설치하세요.");
    }
    if(game){
      if(v.Game==Present.No)return Stop(BeforeStart.MissingGame,"게임을 설치하거나 32비트 Wow.exe가 있는 게임 폴더를 선택하세요.");
      if(v.Game!=Present.Yes)return Stop(BeforeStart.Failed,"게임 파일을 확인할 수 없습니다. 빌드 18414의 32비트 Wow.exe와 Data 폴더를 확인하세요.");
      if(v.Model==Present.Checking)return Stop(BeforeStart.Checking,"AI 대화 설정과 모델을 확인 중입니다.");
      if(v.Model==Present.Failed)return Stop(BeforeStart.Failed,"AI 대화 설정이나 모델을 확인할 수 없습니다. 월드 설정을 확인하세요.",3);
    }
    var all=releases??new ReleaseStatus[0];
    var updates=all.Where(s=>s.Confirmed&&s.Newer&&(!game||s.Channel.Id=="launcher"||server&&s.Channel.Id=="ko")).ToArray();
    if(updates.Length>0)return Stop(BeforeStart.Update,"업데이트를 하세요.\n\n"+string.Join("\n",updates.Select(s=>s.Channel.Title+"   "+s.From+" → "+s.To))+"\n\n‘선택 적용’을 마친 뒤 다시 시작하세요.",6);
    var needs=new List<string>();
    var missing=new List<string>();
    foreach(var c in E81Channel.All){
      bool addon=c.IsAddon;
      if(addon&&!game&&v.Game!=Present.Yes||c.Id=="ko"&&!server)continue;
      var status=all.FirstOrDefault(s=>s.Channel==c);
      if(status==null||!status.Confirmed||status.Info==null||status.Issue!=null){
        missing.Add(c.Title);continue;
      }
      if(game&&addon&&(status.Installed==null||status.Newer||status.Missing||status.Modified))needs.Add(c.Id);
    }
    if(missing.Count>0){
      string unavailable=string.Join(", ",missing)+" 최신 버전을 확인할 수 없습니다.";
      return game?Stop(BeforeStart.Failed,unavailable+"\n게임을 실행하지 않았습니다. 연결 상태를 확인하고 다시 시도하세요.",6):
        Stop(BeforeStart.Offline,unavailable+"\n현재 설치된 버전으로 서버를 켤까요?",6);
    }
    if(game&&v.EnabledAI&&!v.Ai)needs.Add("ai");
    if(needs.Count>0){
      string list=string.Join(", ",needs.Select(id=>id=="ai"?"로컬 AI 대화 모델":E81Channel.For(id).Title));
      string note=needs.Contains("ai")?"\n모델과 월드 설정을 적용합니다. 실행 중인 월드는 정상 종료 후 다시 켭니다.":"";
      if(all.Any(s=>s.Modified&&needs.Contains(s.Channel.Id)))note+="\n수정된 애드온 파일은 백업 후 배포본으로 교체합니다.";
      return new LaunchCheck{Result=BeforeStart.Install,Required=needs.ToArray(),Local=v,Versions=all,
        Message=list+"\n\n설치가 필요합니다. 설치하시겠습니까?"+note+"\n검증이 끝나면 게임 시작을 계속합니다."};
    }
    return Stop(BeforeStart.Ready,"실행 준비 완료");
  }
  internal Core GameJob(string root,string file,WorkReport w){
    if(Result!=BeforeStart.Install||Required.Length==0)throw new InvalidOperationException("설치할 항목이 없습니다.");
    var job=new Core(w){Root=root,ClientExe=file,CacheOnly=true,ReleaseOnly=true,RepairAddons=true};
    foreach(string id in Required){
      if(id=="ai"){
        var rt=new ServerRuntime(root);
        if(rt.Problem!=null||rt.Get(Kanana.Flag)!="1"||!Local.EnabledAI||rt.Get("PlayerBots.AI.Model")!=Local.ModelName)
          throw new IOException("AI 설정이 변경되었습니다. 다시 확인하세요.");
        job.ModelPath=Discovery.Archive(Package.Model,root);
        job.PreserveEnabledAI=true;
      }else{
        if(!E81Channel.AddonIds.Contains(id))throw new InvalidOperationException();
        var item=Versions.Single(s=>s.Channel.Id==id&&s.Confirmed&&s.Issue==null);
        job.Releases.Add(id,E81Feed.Cached(root,item.Info,w));
      }
      job.On.Add(id);
    }
    job.Inspect();
    if(job.Skips.Count!=0)throw new IOException(string.Join("\n",job.Skips));
    if(job.NeedsWorld||job.NeedsDb)throw new IOException("월드 파일과 한글 패치를 간편 설치에서 먼저 확인하세요.");
    job.Prepare();w.Check();
    return job;
  }
}

partial class Main {
  WorkReport launchWork;
  internal bool KoreanRepair;
  bool checkingDatabase;
  async Task<bool> VerifyStartDb(WorkReport w){
    checkingDatabase=true;
    try{
      Say("서버의 실제 한글 데이터와 DB 적용 상태를 확인합니다.");
      bool matches=await Task.Run(()=>{
        var check=new Core(w){Root=root,CheckOnly=true,CacheOnly=true};
        var installed=Core.Receipt(root);
        if(installed!=null){
          if(File.Exists(E81Feed.Local(root,installed.Name)))check.Releases["ko"]=E81Feed.Cached(root,installed,w);
          else if(installed.Version>E81Channel.For("ko").Floor)throw new IOException("설치한 패치의 확인 자료를 찾지 못했습니다. 간편 설치에서 다시 확인하세요.");
        }
        if(!check.Done(Core.Steps.Single(s=>s.Id=="dbc")))return false;
        return check.CheckReadyDatabase();
      });
      w.Check();KoreanRepair=!matches;
      return matches;
    }finally{checkingDatabase=false;}
  }
  internal async Task<LaunchCheck> Examine(string file,bool game,bool server,WorkReport w){
    string folder=root;
    var local=Task.Run(()=>InstallState.Review(folder,file,w));
    // Both checks are read-only for the running game and world. Keep the
    // normal missing-server route even when the network is unavailable.
    var fetch=Discovery.IsServer(folder)?EnsureReleases(true):null;
    var v=await local;
    w.Check();
    if(server&&(v.Server!=Present.Yes||v.Korean!=Present.Yes)||game&&v.Game!=Present.Yes)
      return LaunchCheck.Inspect(v,null,game,server);
    var remote=await (fetch??EnsureReleases(true));
    w.Check();
    var latest=remote==null?null:await Task.Run(()=>ReleaseStatus.Recheck(remote,folder,file,w));
    w.Check();
    return LaunchCheck.Inspect(v,latest,game,server);
  }
  async Task<long> InstallBeforePlay(LaunchCheck plan,string file,WorkReport w,long session){
    var job=await Task.Run(()=>plan.GameJob(root,file,w));
    w.Check();
    if(!ServerFiles.SamePath(file,client)||Language.Running(Path.GetDirectoryName(file)))throw new IOException("게임 경로 또는 실행 상태가 바뀌었습니다.");
    if(!CheckPlay(session))throw new OperationCanceledException();
    bool restart=job.NeedsServer&&job.Rt.Ready;
    if(job.NeedsServer&&job.Rt.Busy&&!restart)throw new IOException("서버 일부가 동작 중입니다. 서버를 정상 종료한 뒤 다시 설치하세요.");
    releaseWriting=true;RenderUpdates();
    try{
      await Quiet(job);
      await Task.Run(()=>job.Commit());
      var local=await Task.Run(()=>InstallState.Review(root,file,w));
      var final=await Task.Run(()=>ReleaseStatus.Recheck(plan.Versions,root,file,w));
      var verified=LaunchCheck.Inspect(local,final,true,false);
      if(verified.Result!=BeforeStart.Ready||plan.Required.Contains("ai")&&!local.Ai)
        throw new IOException("설치 후 버전이나 실제 파일이 일치하지 않습니다. 게임을 시작하지 않았습니다.");
      Receive(final);runtime.Reload(true);
      if(restart){
        // Only the explicitly approved AI installation may replace the running
        // server set. Do not carry the old click over an unrelated restart.
        await Power(w);
        long started=PlayGate.Clock;
        while(!GameOnline){
          w.Check();
          if(IsDisposed||!runtime.Ready||runtime.Issue!=null||playGate.Unavailable||PlayGate.Clock-started>30000)
            throw new IOException("설치는 끝났지만 서버의 접속 준비를 확인하지 못했습니다. 준비 후 ‘게임 시작’을 눌러 주세요.");
          await Task.Delay(250);
        }
        session=playGate.Session;
      }
      if(!Discovery.ValidExe(file)||!ServerFiles.SamePath(file,client))throw new IOException("게임 경로가 변경되었습니다.");
      Say("설치와 파일 검증을 마쳤습니다.");
      return session;
    }finally{releaseWriting=false;if(!IsDisposed)RenderUpdates();}
  }
  void Inform(string message){
    prompting=true;
    try{MessageBox.Show(this,message,"판다리아  ·  실행 전 확인",MessageBoxButtons.OK,MessageBoxIcon.Information);}
    finally{prompting=false;}
  }
  string languageNotice;
  async Task PrepareGameProfile(string file,WorkReport w){
    languageNotice=null;
    if(!Discovery.ValidExe(file)||!Discovery.IsServer(root))return;
    if(await Task.Run(()=>InstallState.CheckGame(file))!=Present.Yes)return;
    int port=runtime.Auth.Port;
    long session=playGate.Session;
    Say("한국어 자료와 이 PC의 접속 주소를 확인합니다.");
    releaseWriting=true;RenderUpdates();
    try{
      if(!ServerFiles.SamePath(file,client))throw new IOException("게임 경로가 변경되었습니다.");
      string note=await Task.Run(()=>Core.LinkProfile(root,file,w,false,port,
        message=>(bool)Invoke(new Func<bool>(()=>!IsDisposed&&CheckPlay(session)&&Ask(message,true)&&CheckPlay(session))),null));
      nextClientRead=DateTime.MinValue;
      languageNotice=note;
      if(note!=null){Say(note);runtime.Log(note);}
      else runtime.Log("게임 설정 확인 완료  ·  한국어 / 이 PC");
    }catch(Exception issue){
      string kind=issue.Data[typeof(GameConnection)] as string;
      if(kind=="realm_wrong"||kind=="portal_left")reports.Offer(kind);
      throw;
    }finally{releaseWriting=false;if(!IsDisposed)RenderUpdates();}
  }
  async Task<bool> CheckWorldBeforePlay(long session,WorkReport work){
    if(!CheckPlay(session,true))return false;
    bool answered=false;
    Func<bool> current=()=>!IsDisposed&&phase==0&&!switching&&opening&&launchWork==work&&session==playGate.Session;
    Say("게임 시작 전 월드 서버 응답 확인 중…");
    var result=await WorldTiming.Query(runtime,current,playGate,()=>answered=true);
    work.Check();
    if(IsDisposed)return false;
    // Open ports and a READY line cannot outweigh a timed-out server info.
    if(playGate.Silent(runtime)){
      Buttons();
      Inform("월드 서버의 응답을 10초 안에 확인하지 못해 게임을 열지 않았습니다.\n\n"+
        "잠시 후 F5 → 월드 지연 조회를 눌러 주세요. 정상 응답이 오면 다시 시작할 수 있습니다.\n"+
        "계속 멈추면 접속 중인 사람이 없는지 확인하고 서버를 정상 종료한 뒤 맵 스레드 설정을 확인하세요.");
      return false;
    }
    if(!current()||!CheckPlay(session))return false;
    if(answered)return true;
    // Custom servers may disable the console. Preserve that option without
    // presenting an unavailable measurement as a successful response.
    return Ask(result+"\n\n실행 기록과 포트는 일치하지만 현재 월드 응답은 확인할 수 없습니다.\n게임을 실행하시겠습니까?",true)&&CheckPlay(session);
  }
  async void OpenAfterCheck(bool game){
    if(opening||phase!=0||prompting||switching||hubOpen||releaseWriting)return;
    if(recoveryRequired){Say("자동 갱신 중단   ·   백업과 적용 기록을 먼저 확인하세요.",true);return;}
    if(game){
      ReadRealm(true);
      if(remoteRealm==null){Inform("‘접속 서버’ 설정을 확인하세요.");return;}
      if(RemoteChosen){await PlayRemote();return;}
    }
    long session=playGate.Session;
    // This also protects programmatic and keyboard entry. A disabled click
    // never queues a game launch or changes Config.wtf.
    if(game&&!GameOnline)return;
    checkingGame=game;opening=true;CancelAudit();
    var w=launchWork=new WorkReport();
    int route=-1;
    bool proceed=false,withChat=false;
    try{
      Buttons();Say("설치 파일 확인 중");Refresh();await Task.Yield();if(IsDisposed)return;
      if(game){if(!CheckPlay(session,true))return;}
      else{
        runtime.Reload(true);runtime.Poll();
        if(!DbPortRepair.Resolve(runtime,text=>Ask(text,true))){
          Say("DB 포트를 변경하지 않았습니다. 서버 시작을 취소했습니다.");return;
        }
      }
      string file=client;
      if(game&&Discovery.ValidExe(file)&&Language.Running(Path.GetDirectoryName(file))){Say("선택한 게임이 이미 실행 중입니다.");return;}
      if(game && Discovery.ValidExe(file)){
        if(!ConfirmGameChat(out withChat))return;
        w.Check();
        if(!CheckPlay(session,true)||!ServerFiles.SamePath(file,client))return;
        if(Language.Running(Path.GetDirectoryName(file))){Say("선택한 게임이 이미 실행 중입니다.");return;}
      }
      Say("실행 전 설치 파일과 업데이트를 확인합니다.");
      w.Progress=(line,p)=>{
        if(!IsDisposed&&IsHandleCreated&&opening)BeginInvoke(new Action(()=>{if(opening&&launchWork==w&&!IsDisposed)Say(line);}));
      };
      if(game)await PrepareGameProfile(file,w);
      w.Check();
      if(IsDisposed)return;
      bool requiresServer=!game;
      var plan=await Examine(file,game,requiresServer,w);
      w.Check();
      if(IsDisposed)return;
      if(game&&!CheckPlay(session))return;
      switch(plan.Result){
        case BeforeStart.Ready:proceed=true;break;
        case BeforeStart.Offline:
          if(Ask(plan.Message,true))proceed=true;
          else Say("최신 버전 확인 불가   ·   서버 시작을 취소했습니다.");
          break;
        case BeforeStart.Install:
          if(!Ask(plan.Message,true)){Say("설치를 취소했습니다. 게임을 실행하지 않았습니다.");break;}
          session=await InstallBeforePlay(plan,file,w,session);
          proceed=true;break;
        default:
          Inform(plan.Message);route=plan.Destination;break;
      }
      if(proceed&&requiresServer&&!runtime.Ready&&!await VerifyStartDb(w)){
        proceed=false;route=0;
        if(!IsDisposed)Inform("한글/디비오류 패치가 일부 적용되지 않았습니다. 간편 설치에서 패치를 적용하세요.");
      }
      w.Check();
      if(game&&proceed&&!await CheckWorldBeforePlay(session,w))proceed=false;
      if(game&&proceed&&!ServerFiles.SamePath(file,client))throw new IOException("선택한 게임이 바뀌어 다시 확인해야 합니다.");
    }catch(OperationCanceledException){proceed=false;if(!IsDisposed)Say("실행 전 확인을 취소했습니다.");}
    catch(Exception x){
      proceed=false;
      if(!IsDisposed){runtime.Log("실행 전 확인 중단   "+x.Message);Say("실행 중단   ·   "+x.Message,true);Inform("실행을 중단했습니다.\n\n"+x.Message);}
    }finally{launchWork=null;opening=false;if(!IsDisposed)Buttons();}
    if(IsDisposed||switching||phase!=0||hubOpen||releaseWriting||prompting)return;
    if(route>=0){OpenHub(route);return;}
    if(!proceed)return;
    if(game)StartGame(session,withChat);else StartServer();
  }
}
