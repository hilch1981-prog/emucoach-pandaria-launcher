using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

// A new installation can opt into a single map worker. Existing configurations
// change only after an explicit choice, through the usual backed-up world editor.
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
  internal static void Remember(string root,string choice){
    try{
      SafeFiles.Atomic(Record(root),Encoding.UTF8.GetBytes("8.1-map-workers-v1 "+choice+"\r\n"));
    }catch(IOException){}catch(UnauthorizedAccessException){}
  }
  internal static bool Reviewed(string root){
    var p=Record(root);
    return File.Exists(p)&&new FileInfo(p).Length<=100&&
      File.ReadAllText(p).StartsWith("8.1-map-workers-v1 ",StringComparison.Ordinal);
  }
  internal static bool BeforeStart(ServerRuntime rt,Func<string,DialogResult> choose){
    if(!rt.World.Off||!Candidate(rt.Get(Key),rt.Get(Bots))||Reviewed(rt.Root))return true;
    var doc=WorldDocument.Open(rt.WorldConf);
    WorldRow item,bots;
    if(!doc.Single.TryGetValue(Key,out item)||!item.Editable||!doc.Single.TryGetValue(Bots,out bots)||
       !Candidate(item.Value,bots.Value)||item.Value!=rt.Get(Key))return true;
    var answer=choose("봇을 사용할 때 맵 처리 스레드를 1개로 설정할까요?\n\n"+
      "맵을 여러 스레드로 처리할 때 봇 길찾기 중 월드가 멈추는 현상이 확인됐습니다.\n"+
      "1개로 줄이면 병렬 처리량이 달라질 수 있습니다. 봇 수와 AI 설정은 그대로입니다.\n\n"+
      "worldserver.conf    "+Key+"    "+item.Value+"개 → 1개\n"+
      "예    원본을 백업하고 변경한 뒤 시작\n아니요    현재 값으로 시작하고 다시 묻지 않음\n취소    서버 켜기 취소\n\n"+
      "나중에 월드 설정 → 맵 스레드에서 변경할 수 있습니다.");
    if(answer==DialogResult.Cancel)return false;
    if(answer!=DialogResult.Yes&&answer!=DialogResult.No)return false;
    rt.Reload(true);rt.Poll();
    doc.EnsureSame(rt.WorldConf);
    if(!rt.World.Off||rt.Issue!=null)throw new IOException("서버 상태가 변경되었습니다. 다시 확인하세요.");
    if(answer==DialogResult.Yes){
      var save=new WorldSave(rt.Root,doc,new Dictionary<string,string>{{Key,"1"}},false,null);
      if(!save.WasOff)throw new IOException("월드가 이미 실행 중입니다. 설정을 유지합니다.");
      var w=new WorkReport();save.Prepare(w);save.Commit(w);
      rt.Reload(true);rt.Poll();
      if(!save.Written||rt.Get(Key)!="1"||!rt.World.Off||rt.Issue!=null)
        throw new IOException("맵 처리 설정 저장 결과를 확인하지 못해 시작을 중단했습니다.");
      rt.Log("맵 처리 스레드  "+item.Value+" → 1  ·  사용자가 변경 승인  ·  원본 백업 및 저장 확인");
    }
    Remember(rt.Root,answer==DialogResult.Yes?"single":"keep");
    return true;
  }
}
