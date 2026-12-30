using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

// Respect manual choices. Resolve CPU and bot settings just before world startup.
static class MapWorkers {
  internal const string Key="MapUpdate.Threads";
  internal const string Bots="PlayerBots.PlayerbotAmount";
  internal static bool Candidate(string threads,string bots){
    int t,n;
    return int.TryParse(threads,NumberStyles.None,CultureInfo.InvariantCulture,out t)&&t>1&&
      int.TryParse(bots,NumberStyles.None,CultureInfo.InvariantCulture,out n)&&n>0;
  }
  static string Record(string root){
    var p=SafeFiles.Under(root,@"KO_Patch\map-worker-choice.txt");
    SafeFiles.NoLinks(root,p);return p;
  }
  const string Header="8.1-map-workers-v2 ";
  static string Choice(string root){
    var p=Record(root);
    if(!File.Exists(p))return "";
    return new FileInfo(p).Length<=100?File.ReadAllText(p).Trim():"invalid";
  }
  internal static bool Reviewed(string root){return Choice(root).Length>0;}
  internal static bool Automatic(string root,string current){
    int n;
    return int.TryParse(current,NumberStyles.None,CultureInfo.InvariantCulture,out n)&&n>0&&
      Choice(root)==Header+"auto "+current;
  }
  internal static void SetAutomatic(string root,string current,bool on){
    int n;
    if(!int.TryParse(current,NumberStyles.None,CultureInfo.InvariantCulture,out n)||n<=0)
      throw new IOException("맵 스레드의 저장값을 확인할 수 없습니다.");
    string value=Header+(on?"auto ":"manual ")+current;
    var file=Record(root);
    Directory.CreateDirectory(Path.GetDirectoryName(file));
    SafeFiles.NoLinks(root,file);
    SafeFiles.Atomic(file,Encoding.UTF8.GetBytes(value+"\r\n"));
    if(Choice(root)!=value)throw new IOException("맵 자동 설정 저장을 확인할 수 없습니다.");
  }
  // A direct edit always wins, including a manual value saved in the
  // launcher while the world is already running.
  internal static void ManualChange(WorldSave save){
    var rt=save.Rt;
    try{
      if(save.Written&&save.Changes.ContainsKey(Key)&&Automatic(rt.Root,save.Document.Single[Key].Value))
        SetAutomatic(rt.Root,save.Changes[Key],false);
    }catch(IOException){rt.Log("맵 자동 선택 확인 필요 · 직접 변경한 값 유지");}
     catch(UnauthorizedAccessException){rt.Log("맵 자동 설정 쓰기 불가 · 직접 변경한 값 유지");}
  }
  internal static int Suggest(ServerRuntime rt,out string note){
    int maps,bots,cores=ThreadAdvice.PhysicalCores(),logical=Environment.ProcessorCount;
    int available=ThreadAdvice.Available(rt.Get("UseProcessors"));
    note="CPU 또는 맵·봇 설정 확인 불가 · 현재값 유지";
    if(!int.TryParse(rt.Get(Key),NumberStyles.None,CultureInfo.InvariantCulture,out maps)||
       !int.TryParse(rt.Get(Bots),NumberStyles.None,CultureInfo.InvariantCulture,out bots))return 0;
    int n=ThreadAdvice.ForMaps(cores,logical,available,bots,maps);
    if(n>0)note="물리 "+cores+"코어 · 논리 "+logical+"개 · 사용 가능 "+available+"코어 · "+
      (bots>0?"봇 "+bots+"명 설정 · 안정성 우선":"봇 0명 설정 · CPU 기준");
    return n;
  }
  internal static string InstallTarget(ServerRuntime rt,bool auto){
    string current=rt.Get(Key),note;
    if(!auto)return current;
    int n=Suggest(rt,out note);
    return n==0?current:n.ToString(CultureInfo.InvariantCulture);
  }
  internal static bool BeforeStart(ServerRuntime rt,Func<string,DialogResult> choose){
    if(!rt.World.Off)return true;
    string current=rt.Get(Key);
    bool automatic=Automatic(rt.Root,current);
    if(!automatic&&(Reviewed(rt.Root)||!Candidate(current,rt.Get(Bots))))return true;
    string note;
    int workers=Suggest(rt,out note);
    if(workers==0){rt.Log("맵 스레드 자동 설정 보류 · "+note);return true;}
    var doc=WorldDocument.Open(rt.WorldConf);
    WorldRow item,bots;
    if(!doc.Single.TryGetValue(Key,out item)||!item.Editable||!doc.Single.TryGetValue(Bots,out bots)||
       bots.Value!=rt.Get(Bots)||item.Value!=current||!item.Rule.Valid(current)||!bots.Rule.Valid(bots.Value)){
      rt.Log("맵 스레드 자동 설정 보류 · 저장값 확인 필요");return true;
    }
    string next=workers.ToString(CultureInfo.InvariantCulture);
    if(!item.Rule.Valid(next))throw new IOException("맵 스레드 범위를 확인하세요.");
    if(!automatic){
      var answer=choose("서버를 켤 때 맵 스레드를 자동으로 맞출까요?\n\n"+note+"\n"+
        "맵 스레드 "+current+"개 → "+next+"개 · 봇 수와 AI 설정은 유지합니다.\n\n"+
        "예    변경 전에 백업하고 다음 실행부터도 자동 조절\n아니요    현재 설정 유지\n취소    서버 켜기 취소\n\n"+
        "PC 진단 및 추천 설정에서 자동 조절을 끌 수 있습니다.");
      if(answer!=DialogResult.Yes&&answer!=DialogResult.No)return false;
      doc.EnsureSame(rt.WorldConf);
      if(answer==DialogResult.No){SetAutomatic(rt.Root,current,false);return true;}
    }
    rt.Reload(true);rt.Poll();
    doc.EnsureSame(rt.WorldConf);
    if(!rt.World.Off||rt.Issue!=null||rt.Get(Key)!=current||
       (automatic&&!Automatic(rt.Root,current))||Suggest(rt,out note)!=workers)
      throw new IOException("서버 또는 맵 설정이 바뀌어 중단했습니다. 다시 확인하세요.");
    if(current!=next){
      var save=new WorldSave(rt.Root,doc,new Dictionary<string,string>{{Key,next}},false,null);
      if(!save.WasOff)throw new IOException("월드가 이미 실행 중입니다. 설정을 유지합니다.");
      var w=new WorkReport();save.Prepare(w);save.Commit(w);
      rt.Reload(true);rt.Poll();
      if(!save.Written||rt.Get(Key)!=next||!rt.World.Off||rt.Issue!=null)
        throw new IOException("맵 스레드 저장 결과를 확인하지 못해 시작을 중단했습니다.");
    }
    if(!automatic||current!=next)SetAutomatic(rt.Root,next,true);
    rt.Log("맵 스레드 자동  ·  "+current+" → "+next+"개  ·  "+note);
    return true;
  }
}
