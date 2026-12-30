using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using System.Threading.Tasks;

sealed partial class Hub {
  Panel favorites,catalogue;
  Btn favoriteTab,allTab,resetWorld,openChanges,reloadWorld;
  Label worldHint;
  WorldDocument document;
  bool bindingWorld;
  readonly Dictionary<string,string> extra=new Dictionary<string,string>(StringComparer.Ordinal);
  static readonly Color InputBg=Color.FromArgb(74,63,45),InputFocus=Color.FromArgb(105,84,54);
  TextBox ValueInput(Control parent,int x,int y,int width,string label,int digits){
    var border=Box(parent,x,y,width,33,Color.FromArgb(168,139,92));
    var surface=Box(border,1,1,width-2,31,InputBg);
    var tb=Put(surface,new TextBox{Font=Ui.F(16,true),TextAlign=digits>30?HorizontalAlignment.Left:HorizontalAlignment.Center,
      MaxLength=digits,AccessibleName=label,BorderStyle=BorderStyle.None,BackColor=InputBg,ForeColor=Color.FromArgb(255,227,174)},5,5,width-12,22);
    tb.Enter+=(s,e)=>{border.BackColor=Ui.Gold;tb.ForeColor=Color.FromArgb(255,246,217);surface.BackColor=tb.BackColor=InputFocus;};
    tb.Leave+=(s,e)=>{border.BackColor=Color.FromArgb(168,139,92);tb.ForeColor=Color.FromArgb(255,227,174);surface.BackColor=tb.BackColor=InputBg;};
    tb.EnabledChanged+=(s,e)=>{border.BackColor=tb.Enabled?Color.FromArgb(168,139,92):Design.Line;surface.BackColor=tb.BackColor=tb.Enabled?InputBg:Design.Shade;};
    surface.Click+=(s,e)=>tb.Focus();
    return tb;
  }
  ComboBox Drop(Control p,int x,int y,int w,string name){
    var c=Put(p,new FieldCombo{Warm=name!="분류",DropDownStyle=ComboBoxStyle.DropDownList,DrawMode=DrawMode.OwnerDrawFixed,
      FlatStyle=FlatStyle.Flat,BackColor=Design.Shade,ForeColor=Ui.White,ItemHeight=24,IntegralHeight=true,MaxDropDownItems=13,
      AccessibleName=name,Font=Ui.F(14,true)},x,y,w,32);
    c.DrawItem+=(s,e)=>{
      if(e.Index<0)return;
      using(var b=new SolidBrush((e.State&DrawItemState.Selected)!=0?Color.FromArgb(105,84,54):Design.Shade))e.Graphics.FillRectangle(b,e.Bounds);
      TextRenderer.DrawText(e.Graphics,c.Items[e.Index].ToString(),c.Font,e.Bounds,Ui.White,TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
      if((e.State&DrawItemState.Focus)!=0)e.DrawFocusRectangle();
    };
    return c;
  }
  void World(Panel p){
    favoriteTab=B(p,"주요 설정","conf",1,0,0,132,37,()=>{if(botsOnly)PickPeople(true);else WorldTab(false);},14);
    allTab=B(p,"전체 설정","log",3,137,0,164,37,()=>WorldTab(true),14);
    openChanges=B(p,"변경 0","check",3,306,0,119,37,()=>{WorldTab(true);PickTopic("전체");searchWorld.Clear();category.SelectedIndex=0;onlyChanges.Checked=true;FilterWorld();},14);
    reloadWorld=B(p,"다시 읽기","refresh",3,443,0,135,37,Reread,14);
    resetWorld=B(p,"기본값 되돌리기","back",3,589,0,191,37,()=>ResetDefaults(false),14);
    foreach(var tab in new[]{favoriteTab,allTab,openChanges,resetWorld,reloadWorld})tab.TabFace=true;
    p.Paint+=(s,e)=>Ui.Rule(e.Graphics,0,36,p.Width,36,Interior.Edge);
    favorites=Box(p,0,45,780,389,Design.Canvas);
    int n=0;
    foreach(var f in WorldOptions.Fields){
      var row=Box(favorites,(n%2)*395,(n/2)*51,385,47,Design.Card);
      var title=L(row,f.Label,12,0,218,23,15,Ui.White,true);
      var desc=L(row,f.Key=="PlayerBots.PlayerbotAmount"?"0으로 끄기":f.Hint,12,23,228,23,12,Design.Sub);
      var key=f.Key;
      Control field;
      if(f.Key=="AllowTwoSide.Interaction.Group"){
        var toggle=Put(row,new WorldSwitch(""){BackColor=Design.Card},250,4,126,39);
        toggle.CheckedChanged+=(s,e)=>MainEdited(key);field=toggle;
      }else if(f.Values!=null){
        var combo=Drop(row,226,8,148,f.Label);
        // Transparent labels have their own windows and also intercept clicks.
        title.Width=combo.Left-title.Left-10;
        desc.Width=combo.Left-desc.Left-10;
        combo.Items.AddRange(f.Names);
        combo.SelectedIndexChanged+=(s,e)=>MainEdited(key);field=combo;
      }else{
        var input=ValueInput(row,258,7,116,f.Label,13);
        if(key=="PlayerBots.PlayerbotAmount"){
          title.Width=desc.Width=132;
          var layout=B(row,"인원 설정","",1,146,6,101,35,()=>home.OpenBotCounts(),14);
          layout.AccessibleDescription="필드봇, 결투봇과 대도시봇 인원을 조정합니다. 월드가 실행 중이면 다음 시작에 예약할 수 있습니다.";
          Tips.SetToolTip(layout,layout.AccessibleDescription);
          input.Width-=21;
          var rule=f;
          Action<int> step=delta=>{
            int count;
            if(!input.Enabled||!int.TryParse(input.Text,NumberStyles.None,CultureInfo.InvariantCulture,out count))return;
            decimal next=(decimal)count+delta;
            if(!rule.Valid(input.Text)||next<rule.Min||next>rule.Max)return;
            input.Text=next.ToString(CultureInfo.InvariantCulture);input.Focus();input.SelectAll();
          };
          var up=B(input.Parent,"","up",2,90,0,23,15,()=>step(1));
          var dn=B(input.Parent,"","down",2,90,15,23,16,()=>step(-1));
          up.Bare=dn.Bare=true;up.TabStop=dn.TabStop=false;
          up.AccessibleName="봇 구동값 1 늘리기";dn.AccessibleName="봇 구동값 1 줄이기";
          input.EnabledChanged+=(s,e)=>up.Enabled=dn.Enabled=input.Enabled;
          input.KeyDown+=(s,e)=>{
            if(e.KeyCode==Keys.Down||e.KeyCode==Keys.Up){
              e.Handled=e.SuppressKeyPress=true;step(e.KeyCode==Keys.Up?1:-1);
            }
          };
        }
        input.TextChanged+=(s,e)=>MainEdited(key);field=input;
      }
      editors[key]=field;field.Name=key;field.AccessibleName=f.Label;
      foreach(var control in new[]{(Control)title,desc,row})Tips.SetToolTip(control,key+"   "+f.Hint);
      field.Enter+=(s,e)=>DescribeKey(key);
      n++;
    }
    var aiRow=Box(favorites,0,255,780,52,Design.Card);
    aiEnabled=Put(aiRow,new WorldSwitch("AI 대화"){BackColor=Design.Card,Name=Kanana.Flag,AccessibleName="AI 대화"},2,1,586,50);
    aiEnabled.CheckedChanged+=(s,e)=>{ModelDescription();MainEdited(Kanana.Flag);};
    aiEnabled.Enter+=(s,e)=>DescribeKey(Kanana.Flag);
    B(aiRow,"모델 파일 선택","folder",2,596,7,172,38,ModelFile,14);
    B(favorites,"배율 1배","world",3,0,316,113,38,()=>Preset("Rate.","1"),14);
    B(favorites,"경험치 3배","play",3,119,316,127,38,()=>Preset("Rate.XP.","3"),14);
    var hundred=B(favorites,"구동값 100","gm",3,252,316,119,38,()=>PutWorld("PlayerBots.PlayerbotAmount","100"),14);
    Tips.SetToolTip(hundred,"봇 구동값만 100으로 편집합니다. 실제 총원은 메인 → 봇 설정에서 조정합니다.");
    var workers=B(favorites,"맵 스레드","conf",3,377,316,124,38,()=>{
      WorldTab(true);PickTopic("전체");onlyChanges.Checked=false;category.SelectedIndex=0;
      searchWorld.Text=MapWorkers.Key;FilterWorld();
      Status("직접 변경하면 자동 조절이 꺼집니다. 다음 월드 실행부터 반영합니다.");
    },14);
    Tips.SetToolTip(workers,"직접 편집하거나 PC 진단 · 추천 설정에서 맵 자동 조절을 선택하세요.");
    Link(favorites,"설정 파일 위치",513,318,148,()=>Browse(rt.Repack));
    Link(favorites,"백업 폴더",667,318,113,OpenBackup);
    worldHint=L(favorites,"",1,359,778,29,13,Ui.Quiet);
    LoadValues();
  }
  void WorldTab(bool all){
    showCatalogue=all;
    if(botsOnly)ShowFields(!all);
    if(all&&catalogue==null)MakeCatalogue(panels[3]);
    favorites.Visible=!all&&!botsOnly;
    if(!all&&catalogue!=null)catalogue.Visible=false;
    favoriteTab.Kind=all||botsOnly&&!countView?3:1;allTab.Kind=all?1:3;
    favoriteTab.Invalidate();allTab.Invalidate();
    if(!TopLevel)ArrangeInside();else LayoutCatalogue();
    if(all){FilterWorld();catalogue.Visible=true;searchWorld.Focus();}
    WorldButtons();
  }
  void Reread(){
    if((draft.Count!=0||manualModel)&&!Confirm("저장하지 않은 편집을 버리고 현재 파일을 다시 읽을까요?"))return;
    LoadValues();
    if(document!=null)Status("파일을 다시 읽었습니다. "+TotalRows+"개 설정");
  }
  bool EnableModel {get{return aiEnabled!=null&&aiEnabled.Enabled&&aiEnabled.Checked&&
    (manualModel||originals.ContainsKey(Kanana.Flag)&&originals[Kanana.Flag]!="1");}}
  IEnumerable<string> PrimaryKeys(){return WorldOptions.Fields.Select(f=>f.Key).Concat(new[]{Kanana.Flag});}
  bool Lookup(string k,out WorldRow row){row=null;return document!=null&&document.Single.TryGetValue(k,out row);}
  void DescribeKey(string key){
    WorldRow row;if(!Lookup(key,out row)){Status("중복되거나 찾을 수 없는 항목입니다.");return;}
    string note="저장 "+row.Saved+"    /    8.1 원본 "+row.DefaultText+"    /    "+row.Status;
    worldHint.Text=key+"      "+note;Tips.SetToolTip(worldHint,row.Explanation);
    Status(row.Status+"   "+row.Rule.LimitInfo);
  }
  void LoadValues(){
    if(aiEnabled==null)return;
    bool old=joined;joined=false;bindingWorld=true;
    try{
      rt.Reload(false);
      SafeFiles.NoLinks(root,rt.WorldConf);
      var doc=WorldDocument.ReadCurrent(rt.WorldConf,document);
      if(doc.Rows.Count==0)throw new IOException("월드 설정 항목을 찾을 수 없습니다.");
      document=doc;draft.Clear();originals.Clear();extra.Clear();manualModel=false;
      foreach(var key in PrimaryKeys()){
        WorldRow row;bool found=Lookup(key,out row);
        var c=key==Kanana.Flag?(Control)aiEnabled:editors[key];
        bool ok=found&&row.Editable;
        c.Enabled=ok;
        if(found)originals[key]=row.Value;
        var toggle=c as WorldSwitch;
        if(toggle!=null)toggle.Known=ok;
        if(c is ComboBox){
          var cb=(ComboBox)c;var f=WorldOptions.Field(key);
          cb.Items.Clear();cb.Items.AddRange(f.Names);
          if(!ok||!f.Values.Contains(row.Value))cb.Items.Add(ok?"유지 ("+row.Value+")":"확인 불가");
        }
        SetEditor(key,ok?row.Value:"");
        string detail=found?key+"\n저장값 "+row.Saved+"    8.1 배포 원본 "+row.DefaultText+"\n"+row.Explanation:
          "이름이 중복되거나 원본에 없는 항목입니다.";
        c.AccessibleDescription=detail;Tips.SetToolTip(c,detail);
      }
      WorldRow modelRow;
      if(Lookup("PlayerBots.AI.Model",out modelRow))originals["PlayerBots.AI.Model"]=rt.Get("PlayerBots.AI.Model");
      allTab.Text=botsOnly?"세부 설정":"전체 설정 "+TotalRows;allTab.AccessibleName=allTab.Text;
      int duplicate=doc.Rows.Count(x=>x.Duplicate);
      worldHint.Text="봇 구동값은 접속 상한이 아닙니다. 메인 → 봇 설정에서 필드·결투·대도시 인원을 조정하세요.";
      if(doc.Other>0)worldHint.Text="별도 형식 "+doc.Other+"줄은 원본에 보존합니다. 전체 설정에서 읽은 항목을 확인하세요.";
      Tips.SetToolTip(allTab,"활성 설정 "+doc.Rows.Count+"줄 · 중복 또는 대소문자 충돌 "+duplicate+"줄 · 주석과 예시는 제외");
      ModelDescription();
    }catch(Exception e){
      document=null;draft.Clear();extra.Clear();originals.Clear();
      foreach(var c in editors.Values)c.Enabled=false;
      aiEnabled.Enabled=false;aiEnabled.Known=false;aiEnabled.Invalidate();
      worldHint.ForeColor=Ui.Red;worldHint.Text="확인 실패  ·  "+e.Message;Status(worldHint.Text);
    }finally{
      bindingWorld=false;joined=old;
      if(catalogue!=null){FillGroups();FilterWorld();}
      UpdateButtons();
    }
  }
  void SetEditor(string key,string v){
    var c=key==Kanana.Flag?(Control)aiEnabled:editors[key];
    if(c is WorldSwitch)((WorldSwitch)c).Checked=v=="1";
    else if(c is ComboBox){
      int i=Array.IndexOf(WorldOptions.Field(key).Values,v);
      ((ComboBox)c).SelectedIndex=i<0?((ComboBox)c).Items.Count-1:i;
    }else c.Text=v;
  }
  string EditorValue(string key){
    var c=key==Kanana.Flag?(Control)aiEnabled:editors[key];
    if(c is WorldSwitch)return ((WorldSwitch)c).Checked?"1":"0";
    if(c is ComboBox){
      int i=((ComboBox)c).SelectedIndex;var f=WorldOptions.Field(key);
      return i<0||i>=f.Values.Length?originals[key]:f.Values[i];
    }
    return c.Text.Trim();
  }
  string Proposed(WorldRow row){
    string v;return row.Editable&&draft.TryGetValue(row.Key,out v)?v:row.Value;
  }
  void MainEdited(string key){
    if(!joined||bindingWorld||page!=3)return;
    UpdateButtons();DescribeKey(key);
  }
  void PutWorld(string key,string v){
    WorldRow row;
    if(!Lookup(key,out row)||!row.Editable)return;
    bool old=bindingWorld;bindingWorld=true;
    try{
      if(key==Kanana.Flag||editors.ContainsKey(key))SetEditor(key,v);
      else if(v==row.Value)extra.Remove(key);
      else extra[key]=v;
    }finally{bindingWorld=old;}
    if(!bindingWorld){UpdateButtons();if(settingsGrid!=null)settingsGrid.Invalidate();}
  }
  void Preset(string prefix,string v){
    foreach(var key in editors.Keys.Where(k=>k.StartsWith(prefix,StringComparison.Ordinal)))PutWorld(key,v);
  }
  void ReadValues(bool validate){
    draft.Clear();
    if(document==null){if(validate)throw new InvalidDataException("월드 설정을 읽을 수 없습니다.");return;}
    foreach(var key in PrimaryKeys()){
      WorldRow row;
      if(!Lookup(key,out row)||!row.Editable)continue;
      string v=EditorValue(key);
      if(v!=row.Value)draft[key]=v;
    }
    foreach(var change in extra)draft[change.Key]=change.Value;
    if(validate){
      document.EnsureSame(rt.WorldConf);
      foreach(var entry in draft){
        var rule=document.Single[entry.Key].Rule;
        if(!rule.Valid(entry.Value))throw new InvalidDataException(entry.Key+" 입력값을 확인하세요. "+rule.LimitInfo);
      }
    }
  }
  void WorldButtons(){
    if(favorites==null||bindingWorld)return;
    ReadValues(false);
    bool valid=document!=null;
    int count=draft.Count+(EnableModel&&!draft.ContainsKey(Kanana.Flag)?1:0);
    var invalid=draft.FirstOrDefault(p=>!document.Single[p.Key].Rule.Valid(p.Value));
    bool trouble=invalid.Key!=null;
    openChanges.Text="변경 "+count;openChanges.AccessibleName=openChanges.Text;openChanges.Enabled=draft.Count>0;
    resetWorld.Enabled=valid&&(!botsOnly||showCatalogue);
    apply.Text="변경 저장";apply.Enabled=valid&&count>0&&!trouble;
    preview.Text="미리보기";preview.Enabled=apply.Enabled;
    selectionInfo.ForeColor=trouble?Ui.Red:count>0?Ui.Gold:Design.Sub;
    selectionInfo.Text=!valid?"월드 설정 확인 실패. 파일을 변경하지 않았습니다.":trouble?invalid.Key+"   입력 확인 필요   "+document.Single[invalid.Key].Rule.LimitInfo:
      count>0?count+"개 변경 예정    저장 전에 적용 방식과 변경값을 확인합니다.":
      "8.1 원본은 배포 파일 기준입니다.  중복·보호 항목은 보기 전용입니다.";
    if(botsOnly&&!showCatalogue)FieldFooter();
    if(botsOnly&&!TopLevel){bool edits=showCatalogue||count>0;footerOptions.Visible=apply.Visible=preview.Visible=edits;}
    if(settingsGrid!=null)settingsGrid.Invalidate();
  }
  async Task SaveWorld(bool execute){
    if(Busy)return;
    WorldSave plan=null;
    try{
      ReadValues(true);
      var copy=new Dictionary<string,string>(draft,StringComparer.Ordinal);
      bool modelChange=EnableModel;
      if(modelChange){
        foreach(string k in new[]{"PlayerBots.Chat.Enable","PlayerBots.Chat.WhisperResponse"}){
          WorldRow x;
          if(!Lookup(k,out x)||!x.Editable)throw new IOException("AI 대화에 필요한 설정을 확인할 수 없습니다. "+k);
          if(!copy.ContainsKey(k)&&x.Value!="1")copy[k]="1";
        }
      }
      if(!modelChange&&copy.Count==0)return;
      var w=new WorkReport();var snapshot=document;var sourceFile=model;
      SetBusy(w);Status("설정 파일과 실제 월드 상태를 대조합니다.",-1);
      plan=await Task.Run(()=>new WorldSave(root,snapshot,copy,modelChange,sourceFile));
      w.Check();
      string confirm=execute?"변경 저장":null;
      bool yes;
      using(var review=new Review(execute?"월드 설정 저장":"월드 설정 미리보기",plan.Title,plan.Summary(),confirm,null))
        yes=review.ShowDialog(this)==DialogResult.OK;
      if(!execute||!yes){Status(execute?"저장을 취소했습니다. 편집값은 유지됩니다.":"미리보기 완료   파일 변경 없음");return;}
      await Task.Run(()=>plan.Prepare(w));w.Check();NoCancel();
      await Task.Run(()=>{plan.Commit(w);MapWorkers.ManualChange(plan);});
      if(modelChange)model=null;
      home.ResetView();LoadValues();
      string headline=plan.Verified?"현재 월드에 적용했습니다":plan.Reload?plan.Outcome:"다음 서버 재실행 시 적용됩니다";
      string detail=plan.Verified?"저장값과 실행 중인 서버 설정값이 일치합니다.":plan.Reload?"파일은 저장했습니다. 현재 반영되지 않은 설정이 있습니다.":plan.Reason;
      Status(plan.Verified?"저장 및 적용 확인":plan.Reload?"저장됨 · 적용 미확인":"저장됨 · 다음 서버 재실행 시 적용",plan.Verified?100:0);
      using(var result=new Review(headline,detail,plan.Report(),null,plan.Backup.Used?plan.Backup.Where:null))result.ShowDialog(this);
    }catch(Exception e){
      if(plan!=null&&plan.Written){home.ResetView();LoadValues();}
      if(plan!=null&&plan.Backup.Used&&!(e is OperationCanceledException))Error(new IOException(e.Message+"\n원본 백업   "+plan.Backup.Where));
      else Error(e);
    }finally{if(Busy)Unlock();}
  }
}
