using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

enum IslandState { None, Installed, Changed, Conflict }

// An optional world-data set. sql/gm_island.sql names its version and the row
// count of every table in its first line. Nothing is installed automatically.
partial class Core {
  internal const string IslandOn="island",IslandOff="island_off";
  internal bool IslandWork {get{return On.Contains(IslandOn)||On.Contains(IslandOff);}}
  internal static string[] IslandHeader(string sql){
    var m=Regex.Match(sql,@"\A-- GM island ([1-9][0-9]{0,4}) ([0-9]+(?:,[0-9]+)+)\n");
    if(!m.Success)throw new InvalidDataException("GM의 섬 설치 자료를 확인할 수 없습니다.");
    return new[]{m.Groups[1].Value,m.Groups[2].Value};
  }
  internal static IslandState JudgeIsland(string version,string counts,string[] wanted){
    if(!Regex.IsMatch(version??"",@"^[0-9]+\z")||!Regex.IsMatch(counts??"",@"^[0-9]+(,[0-9]+)+\z")||
       counts.Split(',').Length!=wanted[1].Split(',').Length)
      throw new IOException("GM의 섬 설치 상태를 확인할 수 없습니다.");
    if(version=="0")return counts.Split(',').All(x=>x=="0")?IslandState.None:IslandState.Conflict;
    return version==wanted[0]&&counts==wanted[1]?IslandState.Installed:IslandState.Changed;
  }
  internal IslandState ReadIsland(){
    string found=Q("SELECT COUNT(*) FROM information_schema.tables WHERE table_schema='world' AND table_name='pandaria_gm_island'");
    if(found=="1")found=Q("SELECT COALESCE(MAX(version),0) FROM world.pandaria_gm_island");
    string counts=Run("world",new MemoryStream(BuiltIn("gm_island_check"),false));
    if(counts==null)throw new IOException("GM의 섬 자료를 읽지 못했습니다. "+Error);
    return JudgeIsland(found,counts,IslandHeader(Encoding.UTF8.GetString(BuiltIn("gm_island"))));
  }
  bool IslandDone(bool install){
    var state=ReadIsland();
    if(state==IslandState.Conflict)
      throw new IOException("이 서버에서 이미 사용하는 번호가 섬 자료와 겹칩니다. 기존 자료를 보호하기 위해 변경하지 않았습니다.");
    return state==(install?IslandState.Installed:IslandState.None);
  }
  // Read only. A stopped database is opened for the check and closed again.
  internal IslandState InspectIsland(){
    if(!Discovery.IsServer(Root))throw new IOException("MOPPREMIUM 폴더와 버전을 확인하세요.");
    Root=SafeFiles.Full(Root);Snapshot.CheckInterrupted(Root);
    Rt=new ServerRuntime(Root);Rt.Poll();
    if(Rt.Issue!=null)throw new IOException(Rt.Issue);
    bool closed=Rt.Sql.Off;
    if(closed&&!(Rt.Auth.Off&&Rt.World.Off)||!closed&&!Rt.Sql.Ready)throw new IOException("서버가 켜지거나 꺼지는 중입니다. 잠시 뒤 다시 확인하세요.");
    try{
      if(closed)StartDb();else UseDb();
      var state=ReadIsland();VerifySql();
      return state;
    }finally{if(closed)EndDb();}
  }
}

sealed class GmIslandPage:Studio {
  readonly Main home;
  readonly string root,game;
  readonly Label state,detail;
  readonly Btn install,remove,refresh;
  IslandState? current;
  internal GmIslandPage(Main owner):base("판다리아  ·  GM의 섬",708,470){
    home=owner;root=owner.Server.Root;game=owner.SelectedGame;
    L(this,"GM의 섬 꾸미기",26,18,644,44,26,Ui.White,true);
    L(this,"GM의 섬을 눈 덮인 겨울 성역 ‘그랜드 마스터의 섬’으로 꾸밉니다. 원할 때만 설치합니다.",27,65,654,27,15,Ui.White);
    var info=Box(this,26,104,656,164,Design.Card);
    L(info,"주민과 상점    직업 기술, 전문기술, 은행, 우편과 장비 상점",16,8,624,30,15,Design.Clear);
    L(info,"의뢰    이야기 ‘열세 번째 손님’을 포함한 57개",16,38,624,30,15,Design.Clear);
    L(info,"뱃길    섬의 배에서 알카즈 섬, 뾰족창 마을, 거인의 섬으로 이동",16,68,624,30,15,Design.Clear);
    L(info,"월드 DB만 변경합니다. 게임 파일, 캐릭터, 다른 지역은 바꾸지 않습니다.",16,98,624,28,14,Design.Sub);
    L(info,"적용 전에 DB 전체를 백업하며 오류가 나면 백업으로 자동 복구합니다.",16,126,624,28,14,Design.Sub);
    state=L(this,"설치 상태 확인 전",27,282,654,32,18,Ui.Gold,true);
    detail=L(this,"",27,314,654,46,14,Design.Sub);
    Footer(27,366,654);
    refresh=B(this,"다시 확인","refresh",2,26,412,128,44,Check,14);
    remove=B(this,"원래대로","back",2,300,412,122,44,()=>Work(false),14);
    install=B(this,"설치","ok",0,430,410,138,48,()=>Work(true),15);
    CloseButton=B(this,"닫기","back",3,580,412,102,44,StopOrClose);
    Show(null);
    Shown+=(s,e)=>BeginInvoke(new Action(Check));
  }
  static string Describe(IslandState s){
    return s==IslandState.None?"설치하지 않았습니다.":s==IslandState.Installed?"설치되어 있습니다.":
      s==IslandState.Changed?"일부 자료가 배포본과 다릅니다.":"다른 자료와 번호가 겹쳐 설치할 수 없습니다.";
  }
  void Show(IslandState? value){
    current=value;
    state.Text=value==null?"설치 상태를 확인하세요.":Describe(value.Value);
    state.ForeColor=value==IslandState.Installed?Ui.Teal:value==IslandState.Conflict?Ui.Red:Ui.Gold;
    detail.Text=value==IslandState.Installed?"GM 미니바나 .tele GMIsland 명령으로 이동하세요.":
      value==IslandState.Changed?"‘복구’를 누르면 섬 자료를 배포본으로 되돌립니다. 직접 고친 섬 자료는 사라집니다.":
      value==IslandState.Conflict?"직접 추가한 NPC나 아이템 번호를 확인하세요. 기존 자료는 변경하지 않습니다.":
      value==IslandState.None?"설치하려면 서버를 꺼야 합니다. 켜져 있으면 확인 후 정상 종료합니다.":"";
    install.Text=install.AccessibleName=value==IslandState.Changed?"복구":"설치";
    Ready();
  }
  void Ready(){
    refresh.Enabled=!Busy;
    install.Enabled=!Busy&&(current==IslandState.None||current==IslandState.Changed);
    remove.Enabled=!Busy&&(current==IslandState.Installed||current==IslandState.Changed);
  }
  async void Check(){
    if(Busy||IsDisposed)return;
    var w=new WorkReport();BeginWork(w,false);Ready();
    IslandState? found=null;
    try{
      Status("섬 자료를 확인합니다.",-1);
      found=await Task.Run(()=>new Core(w){Root=root}.InspectIsland());
      Status("확인을 마쳤습니다.",100);
    }catch(Exception x){Error(x);}
    finally{EndWork();if(!IsDisposed)Show(found);}
  }
  async void Work(bool add){
    if(Busy)return;
    Core job=null;bool finished=false;
    var w=new WorkReport();BeginWork(w,true);Ready();
    try{
      Status("서버와 섬 자료를 확인합니다.",-1);
      job=new Core(w){Root=root,ClientExe=game,WorldPath=Discovery.WorldSource(root)};
      job.On.Add(add?Core.IslandOn:Core.IslandOff);
      await Task.Run(()=>job.Inspect());w.Check();
      bool restart=job.Rt.Ready;
      if(job.NeedsServer){
        string ask=(add?"GM의 섬을 꾸밉니다.":"GM의 섬을 설치 전 모습으로 되돌립니다.\n\n섬에서 받은 의뢰와 아이템은 더 이상 사용할 수 없습니다.")+
          "\n\n월드 DB를 변경하기 전에 DB 전체를 백업합니다."+
          (job.Rt.Busy?"\n서버를 정상 종료하고 적용합니다."+(restart?" 완료 후 다시 켭니다.":""):"")+"\n계속할까요?";
        if(!Confirm(ask))throw new OperationCanceledException();
        await Task.Run(()=>job.Prepare());w.Check();NoCancel();
        await home.Quiet(job);
        await Task.Run(()=>job.Commit());
        home.ResetView();
        if(restart)await home.Power(w);
      }
      finished=true;
      Status(add?"GM의 섬 설치와 확인을 마쳤습니다.":"GM의 섬을 원래대로 되돌렸습니다.",100);
    }catch(Exception x){
      if(job!=null&&job.InCommit)home.ResetView();
      Error(x);
    }finally{
      EndWork();
      if(!IsDisposed)Show(finished?(IslandState?)(add?IslandState.Installed:IslandState.None):null);
    }
  }
}
