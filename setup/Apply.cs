using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed partial class Hub {
  Core Selection(bool execute) {
    var c=new Core{Root=root,WorldPath=world,ClientExe=game,KoSource=source,ModelPath=model,CheckOnly=!execute,WillStart=easy};
    if(page==0) {
      c.On.Add("world");
      if(HasGame&&presence.Game==Present.Yes&&!Language.Running(Path.GetDirectoryName(game))) {
        c.ClientDefaults(true);
      }
    }else if(page==4){
      c.ClientSettings(local.Checked);
    }
    c.Journal=line=>{lock(Messages){Messages.Add(line);}};
    return c;
  }
  string Summary(Core c,bool result) {
    var text=new StringBuilder();
    if(c.ServerSelected||c.WillStart)text.AppendLine("서버    "+root);
    if(c.ClientSelected)text.AppendLine("게임    "+game);
    if(c.On.Contains("locale"))
      text.AppendLine(result?"한국어 적용 확인  ·  locale / installLocale = koKR":
        c.KoreanSettingsPending?"게임 언어 변경 예정  ·  locale / installLocale → koKR":"게임 언어 설정  ·  locale / installLocale = koKR");
    if(c.Sources.Count>0)text.AppendLine().AppendLine("릴리즈 및 설치 자료").AppendLine(string.Join("\r\n",c.Sources.Select(x=>"  •  "+x)));
    if(!result) {
      if(c.Todo.Count>0) {
        text.AppendLine().AppendLine("적용 예정");
        foreach(string line in c.Todo)text.AppendLine("  •  "+line);
      }else text.AppendLine().AppendLine("선택한 항목은 모두 적용되어 있습니다.");
      foreach(var change in c.Options){
        var opt=WorldOptions.Field(change.Key);
        text.AppendLine(opt==null?"  •  봇 AI 대화 끄기":"  •  "+opt.Label+"    "+opt.Meaning(originals[change.Key])+"   →   "+opt.Meaning(change.Value));
      }
      if(c.On.Contains("local")&&c.NeedsClient)
        text.AppendLine("  •  이 PC로 접속    127.0.0.1"+(rt.Auth.Port==3724?"":":"+rt.Auth.Port));
      if(c.Checked.Count>0)text.AppendLine().AppendLine("이미 확인한 항목").AppendLine("  "+string.Join("   ·   ",c.Checked));
      if(c.NeedsDb && !c.Rt.Sql.Ready)
        text.AppendLine().AppendLine("DB가 꺼져 있습니다. 실제 적용 단계에서만 DB를 켜서 누락된 부분을 확인합니다.");
      if(c.NeedsDb) {
        text.AppendLine().AppendLine("선택한 DB 작업");
        text.AppendLine("  "+string.Join("   ·   ",Core.Steps.Where(x=>x.Files!=null&&x.Id!="my"&&c.Includes(x)).Select(x=>x.Name)));
      }
    }else{
      text.AppendLine().AppendLine("처리 결과");
      if(c.WillStart)text.AppendLine("  •  데이터베이스, 로그인, 월드 서버 온라인 확인");
      else if(c.NeedsServer)text.AppendLine("  •  적용 완료 후 서버를 꺼 두었습니다.");
      if(c.Options.Count>0||c.On.Contains("ai")){
        foreach(var pair in c.Options){
          var f=WorldOptions.Field(pair.Key);
          text.AppendLine("  •  "+(f==null?"AI 대화    꺼짐":f.Label+"    "+f.Meaning(rt.Get(pair.Key))));
        }
        if(c.On.Contains("ai"))text.AppendLine("  •  AI 대화    "+rt.Info[4]);
        text.AppendLine(c.WillStart?"  •  저장 후 월드 서버 구동 확인":"  •  설정 저장 완료. 다음 월드 시작 시 반영됩니다.");
      }
      if(c.ClientSelected)text.AppendLine("  •  게임 경로 및 선택한 클라이언트 항목 확인");
      string[] lines;
      lock(Messages)lines=Messages.Where(m=>!m.Contains("준비")&&!m.Contains("점검용")&&!m.Contains("적용 중")&&!m.StartsWith("한국어 게임 자료  ·  ")&&!m.Contains("MySQL")).Distinct().ToArray();
      foreach(var m in lines)text.AppendLine("  •  "+m);
      if(c.Backup.Used) text.AppendLine().AppendLine("복구용 백업").AppendLine(c.Backup.Where);
      else text.AppendLine().AppendLine("새로 덮어쓴 파일이나 DB 변경이 없습니다.");
      if(c.On.Contains("ai")&&rt.Ready)
        text.AppendLine().AppendLine(ModelLog.Loaded(rt)?"월드 로그에서 KANANA 모델 초기화 성공을 확인했습니다.":"KANANA 초기화 여부는 월드 로그에서 추가로 확인하세요.");
    }
    if(c.Skips.Count>0)text.AppendLine().AppendLine("보호를 위해 건너뛴 항목").AppendLine(string.Join("\r\n",c.Skips));
    return text.ToString();
  }
  async void Do(bool execute){
    if(Busy)return;
    if(page==3){await SaveWorld(execute);return;}
    if(easy&&execute){StartEasy();return;}
    if(page==5){ShowPage(0);return;}
    if((page==6||easy)&&!execute){RefreshReleases();return;}
    Core job=null;
    bool done=false;
    bool changing=false;
    try {
      Messages.Clear();
      job=Selection(execute);
      SetBusy(job.Work);
      Status("대상을 확인하고 있습니다.",-1);
      await Task.Run(()=>job.Inspect());
      job.Work.Check();
      if(page==4)ClientLanguageResult(job);
      bool start=job.WillStart&&!job.Rt.Ready;
      bool action=execute&&(job.NeedsChanges||start);
      string banner=job.NeedsServer&&job.Rt.Busy?"저장을 요청한 뒤 서버를 정상 종료합니다.":job.NeedsDb?"변경할 자료가 있으면 DB 전체를 먼저 백업합니다.":job.NeedsClient?"변경할 게임 파일을 먼저 백업합니다.":"적용 전에 선택한 경로를 확인하세요.";
      banner+=job.WillStart?(job.NeedsServer||start?"  완료 후 서버를 켭니다.":"  서버는 계속 실행됩니다."):job.NeedsServer?"  완료 후 서버를 꺼 둡니다.":"";
      if(!action)banner=job.NeedsChanges?"점검만 마쳤습니다. 파일과 설정은 바뀌지 않았습니다.":"선택한 항목에서 추가로 적용할 내용이 없습니다.";
      if(action&&job.KoreanCustom>0)banner="기존 한국어 파일 "+job.KoreanCustom+"개의 내용이 다릅니다. 아래 파일을 백업하고 복구합니다.";
      bool accepted;
      using(var dlg=new Review(action?"적용할 내용을 확인하세요":"설치 상태 점검",banner,Summary(job,false),action?"적용하기":null,null))
        accepted=dlg.ShowDialog(this)==DialogResult.OK;
      if(!action||!accepted){
        if(execute&&!job.NeedsChanges&&job.On.Contains("ko"))job.RememberKo();
        Status(action?"적용을 취소했습니다.":"점검 완료  ·  "+(job.Todo.Count>0?job.Todo.Count+"개 항목 확인 필요":"추가 변경 없음"),100);return;
      }
      if(page==4&&job.KoreanCustom>0)job.ApproveClientRepair();
      Status("설치 파일을 준비하고 있습니다.",-1);
      await Task.Run(()=>job.Prepare());
      job.Work.Check();NoCancel();
      if(job.NeedsClient&&Language.Running(job.Client))throw new IOException("게임이 실행 중입니다. 종료한 뒤 다시 적용하세요.");
      await home.Quiet(job);
      changing=job.NeedsServer;
      await Task.Run(()=>job.Commit());
      home.ResetView();
      if(job.WillStart)await home.Power(job.Work);
      if(job.ClientSelected&&job.On.Contains("remember"))game=home.SelectedGame;
      home.ReleaseIssue="";
      world=Discovery.WorldSource(root);
      if(job.On.Contains("ai"))model=null;
      if(page==4)source=null;
      Sync();
      Status("선택 항목 검증 완료",100);
      if(easy&&job.Skips.Count==0){
        home.InstallComplete();
      }else using(var result=new Review("적용을 마쳤습니다",job.Skips.Count>0?"건너뛴 항목이 있습니다. 아래 내용을 확인하세요.":
        job.WillStart?"서버를 켰습니다. ‘게임 시작’이 활성화되면 누르세요.":"작업 기록과 백업 경로를 아래에서 확인하세요.",
        Summary(job,true),null,job.Backup.Used?job.Backup.Where:null))result.ShowDialog(this);
      done=true;
    }catch(Exception x) {
      if(page==4)ClientLanguageFailed(x);
      if(job!=null&&job.Backup!=null&&job.Backup.Used){
        Error(new IOException(x.Message+"\n\n"+(changing&&!rt.Busy?"서버는 꺼진 상태입니다. ":"")+"변경 내역과 백업을 확인하세요.\n"+job.Backup.Where));
      }else Error(x);
    }finally{
      if(Busy)Unlock();
      if(done && page==0)Close();
    }
  }
}
sealed class Review:Studio{
  internal Review(string title,string note,string text,string confirm,string backup):base("판다리아  ·  "+title,787,541) {
    L(this,title,25,14,722,49,25,Ui.White,true);
    L(this,note,27,65,733,44,15,confirm!=null?Ui.Gold:Ui.Teal,true);
    var area=Box(this,26,119,735,321,Design.Card);
    var viewer=Put(area,new TextBox{ReadOnly=true,Multiline=true,WordWrap=true,ScrollBars=ScrollBars.Vertical,BackColor=Design.Card,ForeColor=Design.Clear,
      BorderStyle=BorderStyle.None,Font=Ui.F(15),Text=text,TabStop=true},16,12,707,296);
    viewer.HandleCreated+=(s,e)=>FieldTheme.Scroll(viewer);
    viewer.SelectionLength=0;
    if(backup!=null)B(this,"백업 열기","folder",3,26,466,150,46,()=>Browse(backup));
    var cancel=B(this,confirm==null?"확인":"취소",confirm==null?"ok":"back",confirm==null?0:3,confirm==null?604:464,463,confirm==null?157:129,48,
      ()=>DialogResult=confirm==null?DialogResult.OK:DialogResult.Cancel);
    if(confirm!=null)B(this,confirm,"ok",0,604,463,157,48,()=>DialogResult=DialogResult.OK);
    else AcceptButton=cancel;
    CancelButton=cancel;
    Shown+=(s,e)=>{viewer.DeselectAll();cancel.Focus();};
  }
}
