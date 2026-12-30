using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;

// In 8.1 the interactive model picker runs before the first world tick and
// can replace the configured model. Do not answer it by simulating Y or N.
static class AiStartup {
  internal const string PromptKey=ServerRuntime.PromptKey;
  internal static bool CanUseSaved(WorldDocument doc,bool knownModel){
    WorldRow prompt,ai;
    return doc.Single.TryGetValue(PromptKey,out prompt)&&prompt.Editable&&prompt.Value=="1"&&
      doc.Single.TryGetValue(Kanana.Flag,out ai)&&ai.Editable&&
      (ai.Value=="0"||ai.Value=="1"&&knownModel);
  }
  internal const string Hint="월드 콘솔에 AI 질문이 나오면 선택해 주세요.";
  internal static bool BeforeStart(ServerRuntime rt,Func<string,DialogResult> choose){
    if(!rt.World.Off||!rt.WorldAsksAi)return true;
    var doc=WorldDocument.Open(rt.WorldConf);
    if(!CanUseSaved(doc,Kanana.Configured(rt))){
      rt.Log("AI 시작 질문 설정 유지 · 월드 콘솔에서 직접 확인");
      return true;
    }
    string current=doc.Single[Kanana.Flag].Value;
    if(rt.Get(Kanana.Flag)!=current||rt.Get(PromptKey)!="1")throw new IOException("AI 설정이 변경되었습니다. 다시 확인해 주세요.");
    var answer=choose("저장한 AI 대화 설정("+(current=="1"?"켜짐":"꺼짐")+")으로 시작할까요?\n\n"+
      "월드가 콘솔에서 AI 사용 여부를 다시 묻도록 설정되어 있습니다. 답할 때까지 월드가 시작되지 않습니다.\n\n"+
      "예    설정을 백업하고 시작 질문만 끕니다. AI와 모델은 그대로 둡니다.\n"+
      "아니요    질문을 유지하고 이번에 월드 콘솔에서 직접 선택합니다.\n"+
      "취소    서버를 켜지 않습니다.\n\n월드 설정의 ‘시작 시 AI 사용 질문’에서 바꿀 수 있습니다.");
    if(answer!=DialogResult.Yes&&answer!=DialogResult.No)return false;
    rt.Reload(true);rt.Poll();doc.EnsureSame(rt.WorldConf);
    if(!rt.World.Off||rt.Issue!=null||rt.Get(Kanana.Flag)!=current||rt.Get(PromptKey)!="1"||
       !CanUseSaved(doc,Kanana.Configured(rt)))throw new IOException("월드 실행 상태나 AI 설정이 바뀌어 시작을 중단했습니다.");
    if(answer==DialogResult.No){rt.Log("월드 시작 질문 유지 · 월드 콘솔에서 직접 선택");return true;}
    var save=new WorldSave(rt.Root,doc,new Dictionary<string,string>{{PromptKey,"0"}},false,null);
    if(!save.WasOff)throw new IOException("실행 중인 월드의 설정은 수정하지 않습니다.");
    var w=new WorkReport();save.Prepare(w);save.Commit(w);
    rt.Reload(true);rt.Poll();
    if(!save.Written||rt.WorldAsksAi||rt.Get(Kanana.Flag)!=current||!rt.World.Off||rt.Issue!=null)
      throw new IOException("AI 시작 질문의 변경 결과를 확인할 수 없습니다. 백업  "+save.Backup.Where);
    rt.Log("AI 시작 질문만 끔 · 기존 AI 설정과 모델 유지 · 백업 "+save.Backup.Where);
    return true;
  }
}
