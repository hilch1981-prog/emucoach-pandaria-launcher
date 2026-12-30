using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

// Choosing a layout requests a read-only preview; it never accepts the write.
sealed class BotLayoutPicker : Studio {
  internal BotLayout Requested;
  internal BotLayoutPicker(string configured,bool current=false):base("판다리아  ·  봇 지역 배치",708,444){
    L(this,"봇 지역 배치",26,18,644,44,26,Ui.White,true);
    L(this,"접속 중인 봇이 많을 때 74개 지역에 배치할 인원을 줄일 수 있습니다.",27,67,650,27,15,Ui.White);
    L(this,"봇 구동값 "+configured+"과 결투·도시 설정은 유지합니다. 실제 총원은 배치에 따라 달라집니다.",27,94,650,26,14,Design.Sub);
    int y=140;
    foreach(var item in BotLayout.Choices){
      var row=Box(this,26,y,656,60,Design.Card);
      var option=item;
      L(row,option.Name,14,5,127,48,16,Ui.White,true);
      L(row,option.Range,145,6,326,25,15,Design.Clear);
      L(row,"지역별 최대 인원 합계 "+option.Sum+"명",145,31,326,22,13,Design.Sub);
      var choose=B(row,"미리보기","check",1,511,10,132,40,()=>{Requested=option;DialogResult=DialogResult.OK;},14);
      choose.AccessibleName=option.Name+" 미리보기";
      choose.AccessibleDescription=option.Summary;
      choose.Name="previewZones"+option.Sum;
      y+=66;
    }
    L(this,current?"지금 조회한 필드·결투·대도시 인원으로 미리 봅니다.":"미리보기는 이 서버의 DB만 잠시 켜서 읽고 종료합니다.",27,353,502,27,14,Ui.Gold,true);
    L(this,"변경 내용을 확인하고 저장 또는 예약을 눌러야 반영됩니다.",27,380,502,25,14,Design.Sub);
    var close=B(this,"취소","back",3,553,357,129,45,()=>DialogResult=DialogResult.Cancel);
    CancelButton=close;
    Shown+=(s,e)=>close.Focus();
  }
}

sealed partial class Hub {
  void ChooseBotLayout(){ApplyBotLayout(null);}
  async void ApplyBotLayout(BotLayout preset){
    if(Busy||page!=3)return;
    Core writer=null;
    try{
      WorldRow row;
      if(!Lookup(MapWorkers.Bots,out row)||!row.Editable||!row.Rule.Valid(row.Value))
        throw new IOException("저장된 봇 설정값을 확인할 수 없습니다. 월드 설정을 다시 읽어 주세요.");
      ReadValues(false);
      if(draft.ContainsKey(MapWorkers.Bots)||draft.Keys.Any(k=>k=="PlayerBots.DynamicManagement"||k=="PlayerBots.ForceActive"||k=="PlayerBots.PlayerbotEnableWorld")){
        Info("편집 중인 봇 인원·동적 관리 설정은 아직 저장되지 않았습니다. 먼저 ‘변경 저장’을 누르거나 편집을 취소하세요.");return;
      }
      var state=new ServerRuntime(root);state.Poll();
      if(state.Issue!=null)throw new IOException(state.Issue);
      if(PendingBots.Stamp(root)!=null||DirtyCounts){Info("봇 설정 → 인원 설정에서 기존 예약이나 편집 중인 인원을 먼저 확인하세요.");return;}
      bool useCounts=botsOnly&&readZones!=null&&readZones.Population!=null;
      if(state.Busy&&!(useCounts&&state.World.Ready&&state.Sql.Ready)){
        Info("실행 중에는 메인 → 봇 설정 → 인원 설정에서 다음 시작에 적용할 배치를 예약하세요.");return;
      }
      BotLayout chosen=preset;
      if(chosen==null)using(var dialog=new BotLayoutPicker(row.Value,useCounts)){
        if(dialog.ShowDialog(this)!=DialogResult.OK||dialog.Requested==null)return;
        chosen=dialog.Requested;
      }
      var doc=document;
      if(chosen.Dynamic&&!BotLayout.ReadyForDynamic(doc)){Info("봇 설정 → 세부 설정 → 필드·인원에서 필드 봇과 필드 봇 동적 관리를 켜고 봇 강제 활성화를 끈 뒤 저장해 주세요.");return;}
      if(useCounts){
        ResetCounts();PickPeople(true);
        ChooseLocation(chosen.Dynamic);
        botNumbers[0].Text=(chosen.Dynamic?chosen.Target:chosen.Sum).ToString();
        PulseFields();
        if(saveCounts.Enabled)SaveCounts();
        else Status(DirtyCounts?"합계와 배치 조건을 확인하세요.":"이미 같은 배치입니다.");
        return;
      }
      var work=new WorkReport();
      SetBusy(work);Status("현재 봇 배치를 확인합니다.",-1);
      var current=await Task.Run(()=>new Core(work){Root=root}.BotZones(doc,null,null));
      work.Check();
      if(current==chosen){
        Status("현재 배치와 같습니다. 변경 사항이 없습니다.",100);
        Info(current.Summary+"\n\n이미 같은 배치입니다. DB 변경 없이 확인을 마쳤습니다.");return;
      }
      using(var review=new Review("봇 지역 배치 미리보기","서버를 다음에 켤 때 반영됩니다. 월드 설정의 다른 편집값은 저장하지 않습니다.",
        BotLayout.Explain(current,chosen,row.Value),"배치 저장",null)){
        if(review.ShowDialog(this)!=DialogResult.OK){
          Status("배치 저장을 취소했습니다. 변경 사항이 없습니다.");return;
        }
      }
      work.Check();NoCancel();
      writer=new Core(work){Root=root};
      var result=await Task.Run(()=>writer.BotZones(doc,current,chosen));
      if(!writer.ZoneVerified||result!=chosen)throw new IOException("배치 저장 결과를 확인할 수 없습니다.");
      home.ActiveLayout=result.Name;
      readZones=writer.VerifiedFields;fieldsRefresh=DateTime.MinValue;fieldFailure=null;
      densityPicked=false;SyncFieldPreset();
      BindCounts();
      Status("배치 저장 확인  ·  다음 서버 실행 시 적용",100);
      using(var done=new Review("다음 서버 재실행 시 적용됩니다","지역별 인원 저장을 확인했습니다. 점검용 DB는 종료했습니다.",
        "저장한 배치    "+result.Summary+"\r\n이전 배치    "+current.Summary+
        "\r\n\r\n메인 화면에서 ‘서버 켜기’를 누른 뒤 부가 설정 옆의 접속 봇 수를 확인하세요."+
        "\r\n레벨·진영 제한과 봇 설정값, AI 대화는 그대로 유지했습니다."+
        "\r\n\r\n원복하려면 ‘봇 설정 → 인원 설정’에서 변경 전 방식과 필드 인원을 입력하세요.",null,writer.Backup.Where))
        done.ShowDialog(this);
    }catch(Exception ex){
      if(writer!=null&&writer.Backup!=null&&writer.Backup.Used){
        string stage=writer.ZoneVerified?"DB 저장은 확인했습니다. 서버 상태를 확인하세요.":
          writer.ZoneCommitRequested?"DB 저장 여부를 확인할 수 없습니다. 미리보기에서 다시 확인하세요.":"저장 전 작업을 중단했습니다.";
        Error(new IOException(stage+"\n"+ex.Message+"\n백업 폴더    "+writer.Backup.Where));
      }else Error(ex);
    }finally{if(Busy)Unlock();if(!IsDisposed&&!Disposing&&botsOnly)PulseFields();}
  }
}
