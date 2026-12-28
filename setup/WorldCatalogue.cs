using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;

sealed partial class Hub {
  SettingsGrid settingsGrid;
  Label foundCount,selectedKey,editGuide,readOnlyNote;
  TextBox searchWorld,description,detailInput;
  ComboBox category,detailEnum;
  WorldSwitch detailToggle;
  CheckBox onlyChanges;
  Panel inputBand;
  Btn resetOne,undoOne;
  WorldRow selectedWorld;
  List<WorldRow> visibleWorld=new List<WorldRow>();
  bool filling,selecting;
  bool AllVisible{get{return catalogue!=null&&catalogue.Visible;}}
  void MakeCatalogue(Panel host){
    catalogue=Box(host,0,45,780,389,Design.Canvas);
    L(catalogue,"검색",0,0,40,34,14,Ui.Quiet,true);
    var shell=Box(catalogue,43,0,265,33,Design.Shade);
    searchWorld=Put(shell,new TextBox{Font=Ui.F(14),BorderStyle=BorderStyle.None,BackColor=Design.Shade,
      ForeColor=Ui.White,AccessibleName="항목명, 분류 또는 한글 설명 검색",MaxLength=96},10,6,245,23);
    Tips.SetToolTip(searchWorld,"설정 키 또는 한글 설명으로 검색합니다. 여러 단어는 공백으로 구분하세요. Ctrl+F");
    searchWorld.Enter+=(s,e)=>shell.BackColor=searchWorld.BackColor=Color.FromArgb(48,74,90);
    searchWorld.Leave+=(s,e)=>shell.BackColor=searchWorld.BackColor=Design.Shade;
    category=Drop(catalogue,318,1,211,"분류");category.DropDownWidth=276;
    onlyChanges=Put(catalogue,new CheckBox{Text="변경만",AutoSize=false,ForeColor=Ui.White,Cursor=Cursors.Hand,Font=Ui.F(14)},544,0,90,33);
    foundCount=L(catalogue,"",630,0,148,33,14,Design.Sub);foundCount.TextAlign=ContentAlignment.MiddleRight;
    settingsGrid=Put(catalogue,new SettingsGrid(),0,41,780,197);
    settingsGrid.CellValueNeeded+=WorldCell;
    settingsGrid.CellFormatting+=WorldColor;
    settingsGrid.SelectionChanged+=(s,e)=>{if(!filling)SelectWorld();};
    settingsGrid.KeyDown+=(s,e)=>{
      if(e.KeyCode==Keys.Enter||e.KeyCode==Keys.F2){e.Handled=e.SuppressKeyPress=true;FocusValue();}
      if(e.KeyCode==Keys.Space&&selectedWorld!=null&&selectedWorld.Editable&&selectedWorld.Rule.Switch){
        e.Handled=e.SuppressKeyPress=true;detailToggle.Checked=!detailToggle.Checked;
      }
    };
    settingsGrid.CellDoubleClick+=(s,e)=>{if(e.RowIndex>=0)FocusValue();};
    settingsGrid.CellToolTipTextNeeded+=(s,e)=>{
      if(e.RowIndex<0||e.RowIndex>=visibleWorld.Count)return;
      var r=visibleWorld[e.RowIndex];
      e.ToolTipText=r.Key+"\n저장 "+r.Saved+"   /   8.1 원본 "+r.DefaultText+"\n"+r.Explanation;
    };
    var detail=Box(catalogue,0,245,780,143,Design.Bar);
    selectedKey=L(detail,"",12,3,511,29,15,Ui.White,true);
    editGuide=L(detail,"",12,32,509,23,13,Ui.Accent);
    description=Put(detail,new TextBox{Font=Ui.F(13),ReadOnly=true,Multiline=true,WordWrap=true,ScrollBars=ScrollBars.Vertical,BorderStyle=BorderStyle.None,
      AccessibleName="선택한 설정의 설명과 검증 기준",BackColor=Design.Bar,ForeColor=Design.Sub},14,61,501,74);
    inputBand=Box(detail,527,8,241,39,Design.Bar);
    detailInput=ValueInput(inputBand,4,3,233,"편집값",255);
    detailToggle=Put(inputBand,new WorldSwitch("편집값"){AccessibleName="편집값",BackColor=Design.Card},4,0,233,39);
    detailEnum=Drop(inputBand,4,3,233,"서버 유형");detailEnum.Items.AddRange(WorldOptions.Field("GameType").Names);
    readOnlyNote=L(inputBand,"",5,0,231,39,14,Ui.Quiet,true);readOnlyNote.TextAlign=ContentAlignment.MiddleCenter;
    undoOne=B(detail,"편집 취소","back",3,529,55,117,38,UndoDetail,13);
    resetOne=B(detail,"원본값","check",3,650,55,116,38,()=>ResetDefaults(true),13);
    L(detail,"입력 후 ‘변경 저장’으로 확정",533,99,229,30,13,Ui.Quiet).TextAlign=ContentAlignment.MiddleCenter;
    searchWorld.TextChanged+=(s,e)=>FilterWorld();category.SelectedIndexChanged+=(s,e)=>FilterWorld();
    onlyChanges.CheckedChanged+=(s,e)=>FilterWorld();
    detailInput.TextChanged+=(s,e)=>{if(!selecting&&selectedWorld!=null)EditDetail(detailInput.Text);};
    detailEnum.SelectedIndexChanged+=(s,e)=>{
      if(!selecting&&detailEnum.SelectedIndex>=0)EditDetail(WorldOptions.Field("GameType").Values[detailEnum.SelectedIndex]);
    };
    detailToggle.CheckedChanged+=(s,e)=>{if(!selecting&&selectedWorld!=null)EditDetail(detailToggle.Checked?selectedWorld.Rule.On:selectedWorld.Rule.Off);};
    FillGroups();
  }
  void FillGroups(){
    if(category==null)return;
    filling=true;
    try{
      string keep=category.Text;category.Items.Clear();
      category.Items.AddRange(new[]{"전체 분류","활성 / 비활성","숫자 입력","보기 전용","리로드 후보","재실행 / 미확인"});
      if(document!=null)foreach(string group in document.Rows.Select(x=>x.Rule.Group).Distinct())category.Items.Add(group);
      category.SelectedIndex=Math.Max(0,category.Items.IndexOf(keep));
    }finally{filling=false;}
  }
  bool Within(WorldRow row,string[] terms){
    if(onlyChanges.Checked&&(!row.Editable||!draft.ContainsKey(row.Key)))return false;
    switch(category.SelectedIndex){
      case 1:if(!row.Rule.Switch)return false;break;
      case 2:if((!row.Rule.Int&&!row.Rule.Real)||row.Key=="GameType")return false;break;
      case 3:if(row.Editable)return false;break;
      case 4:if(!row.Editable||!WorldReload.Can(row.Key))return false;break;
      case 5:if(!row.Editable||WorldReload.Can(row.Key))return false;break;
      default:if(category.SelectedIndex>=6&&row.Rule.Group!=category.Text)return false;break;
    }
    var opt=WorldOptions.Field(row.Key);
    string text=row.Key+" "+row.Rule.Group+" "+row.Rule.Description+" "+(opt==null?"":opt.Label+" "+opt.Hint)+" "+row.Line;
    return terms.All(x=>text.IndexOf(x,StringComparison.OrdinalIgnoreCase)>=0);
  }
  void FilterWorld(){
    if(filling||settingsGrid==null)return;
    filling=true;
    try{
      var terms=searchWorld.Text.Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);
      int old=selectedWorld==null?-1:selectedWorld.Line;
      visibleWorld=document==null?new List<WorldRow>():document.Rows.Where(x=>Within(x,terms)).ToList();
      foundCount.Text=visibleWorld.Count+" / "+(document==null?"—":document.Rows.Count.ToString())+"개";
      settingsGrid.RowCount=visibleWorld.Count;
      if(visibleWorld.Count!=0){
        int i=Math.Max(0,visibleWorld.FindIndex(x=>x.Line==old));
        settingsGrid.CurrentCell=settingsGrid.Rows[i].Cells[1];
        if(!settingsGrid.Rows[i].Displayed)settingsGrid.FirstDisplayedScrollingRowIndex=i;
      }
      settingsGrid.Invalidate();
    }finally{filling=false;}
    SelectWorld();
  }
  void WorldCell(object sender,DataGridViewCellValueEventArgs e){
    if(e.RowIndex<0||e.RowIndex>=visibleWorld.Count)return;
    var r=visibleWorld[e.RowIndex];
    string proposed=Proposed(r);
    switch(e.ColumnIndex){
      case 0:e.Value=r.Line.ToString();break;
      case 1:e.Value=r.Key;break;
      case 2:e.Value=r.Hidden?"보호됨":r.Rule.Switch?r.Rule.SwitchText(r.Value):r.Value;break;
      case 3:e.Value=!r.Editable?"—":r.Rule.Switch?r.Rule.SwitchText(proposed):proposed;break;
      case 4:e.Value=r.Hidden?"—":r.Default==null?"미확인":r.Rule.Switch?r.Rule.SwitchText(r.Default):r.Default;break;
      case 5:e.Value=r.Status;break;
    }
  }
  void WorldColor(object sender,DataGridViewCellFormattingEventArgs e){
    if(e.RowIndex<0||e.RowIndex>=visibleWorld.Count)return;
    var row=visibleWorld[e.RowIndex];
    bool changed=row.Editable&&draft.ContainsKey(row.Key);
    Color fg=e.ColumnIndex==1?changed?Ui.Gold:Ui.White:Design.Sub;
    if(e.ColumnIndex==3&&row.Editable)fg=row.Rule.Valid(Proposed(row))?Ui.Gold:Ui.Red;
    if(row.Rule.Switch&&!row.Hidden&&e.ColumnIndex>=2&&e.ColumnIndex<=4){
      string v=e.ColumnIndex==2?row.Value:e.ColumnIndex==3?(row.Editable?Proposed(row):null):row.Default;
      fg=v==row.Rule.On?Ui.Teal:v==row.Rule.Off?Ui.Red:Ui.Quiet;
    }
    if(e.ColumnIndex==5)fg=!row.Editable?Ui.Quiet:WorldReload.Can(row.Key)?Ui.Accent:Ui.Gold;
    e.CellStyle.ForeColor=e.CellStyle.SelectionForeColor=fg;
    if(e.ColumnIndex==3&&row.Editable&&!row.Rule.Switch)e.CellStyle.BackColor=Color.FromArgb(55,48,42);
  }
  void FocusValue(){
    if(selectedWorld==null||!selectedWorld.Editable)return;
    if(detailToggle.Visible)detailToggle.Focus();else if(detailEnum.Visible)detailEnum.Focus();
    else{detailInput.Focus();detailInput.SelectAll();}
  }
  void EditDetail(string v){
    var row=selectedWorld;if(row==null||!row.Editable)return;
    PutWorld(row.Key,row.Rule.Text?v:v.Trim());
    undoOne.Enabled=draft.ContainsKey(row.Key);
    resetOne.Enabled=row.Resettable&&row.Default!=Proposed(row);
    if(onlyChanges.Checked&&!draft.ContainsKey(row.Key)&&!(detailInput.Focused&&detailInput.Visible))FilterWorld();
  }
  void UndoDetail(){
    var row=selectedWorld;if(row==null||!row.Editable)return;
    if(row.Key==Kanana.Flag)manualModel=false;
    PutWorld(row.Key,row.Value);
    if(onlyChanges.Checked)FilterWorld();else SelectWorld();
  }
  void SelectWorld(){
    if(selecting||settingsGrid==null)return;
    selecting=true;
    try{
      int index=settingsGrid.CurrentCell==null?-1:settingsGrid.CurrentCell.RowIndex;
      WorldRow r=selectedWorld=index>=0&&index<visibleWorld.Count?visibleWorld[index]:null;
      bool edit=r!=null&&r.Editable;
      selectedKey.Text=r==null?"검색 결과가 없습니다":r.Line+"행   "+r.Key;
      Tips.SetToolTip(selectedKey,selectedKey.Text);
      editGuide.Text=r==null?"검색어를 지우거나 분류를 변경하세요.":"저장 "+r.Saved+"     /     원본 "+r.DefaultText+"     /     "+r.Status;
      Tips.SetToolTip(editGuide,editGuide.Text);
      description.Text=r==null?"":r.Rule.Group+"   ·   "+r.Explanation;
      description.SelectionStart=0;description.ScrollToCaret();
      detailToggle.Visible=edit&&r.Rule.Switch;
      detailEnum.Visible=edit&&r.Key=="GameType";
      detailInput.Parent.Parent.Visible=edit&&!r.Rule.Switch&&r.Key!="GameType";
      readOnlyNote.Visible=!edit;
      readOnlyNote.Text=r==null?"":r.Duplicate?"중복 이름 · 보기 전용":r.Reason;
      undoOne.Enabled=edit&&draft.ContainsKey(r.Key);
      resetOne.Enabled=edit&&r.Resettable&&r.Default!=Proposed(r);
      if(!edit){detailInput.Text="";return;}
      string v=Proposed(r);
      if(r.Rule.Switch){detailToggle.Checked=v==r.Rule.On;detailToggle.AccessibleName=r.Key;}
      else if(r.Key=="GameType")detailEnum.SelectedIndex=Array.IndexOf(WorldOptions.Field("GameType").Values,v);
      else{
        detailInput.AccessibleName=r.Key+" "+r.Rule.TypeText;
        detailInput.MaxLength=r.Rule.Text?255:20;detailInput.TextAlign=r.Rule.Text?HorizontalAlignment.Left:HorizontalAlignment.Center;
        detailInput.Text=v;detailInput.SelectionStart=0;
        Tips.SetToolTip(detailInput,r.Rule.LimitInfo);
      }
    }finally{selecting=false;}
  }
  List<WorldRow> ResetScope(bool one){
    if(one)return selectedWorld==null?new List<WorldRow>():new List<WorldRow>{selectedWorld};
    if(AllVisible)return visibleWorld.ToList();
    var keys=new HashSet<string>(PrimaryKeys());
    return document.Rows.Where(x=>keys.Contains(x.Key)).ToList();
  }
  void ResetDefaults(bool one){
    if(document==null)return;
    ReadValues(false);
    var scope=ResetScope(one);
    var differences=scope.Where(x=>x.Resettable&&x.Default!=Proposed(x)).ToList();
    var summary=new StringBuilder("기준   EmuCoach Premium 8.1 원본 worldserver.conf에 실제 저장된 값\r\n");
    summary.AppendLine("범위   "+(one?"선택한 한 항목":AllVisible?"현재 검색·분류 결과":"주요 설정")+"   "+scope.Count+"개");
    summary.AppendLine("변경 예정 "+differences.Count+"개   /   동일 "+scope.Count(x=>x.Resettable&&x.Default==Proposed(x))+"개   /   기준 미확인·중복·보호 제외 "+scope.Count(x=>!x.Resettable)+"개");
    summary.AppendLine("주석의 예시나 추천치가 아닙니다. ‘변경 저장’ 전에는 파일이 바뀌지 않습니다.");
    if(differences.Any(r=>r.Key==Kanana.Flag))summary.AppendLine("AI 대화는 배포 원본에서 꺼져 있습니다. 한글 런처로 새로 설치할 때는 켜집니다.");
    foreach(var row in differences){
      summary.AppendLine().AppendLine(row.Line+"행   "+row.Key);
      summary.AppendLine("   저장 "+row.Saved+"   /   편집 "+row.Rule.View(Proposed(row))+"   →   원본 "+row.DefaultText);
    }
    using(var view=new Review("기본값 되돌리기",differences.Count>0?"다음 항목을 편집 목록에 담을까요?":"대상 범위에서 되돌릴 값이 없습니다.",summary.ToString(),differences.Count>0?"목록에 담기":null,null)){
      if(view.ShowDialog(this)!=DialogResult.OK||differences.Count==0)return;
    }
    bindingWorld=true;
    try{
      foreach(var row in differences){
        if(row.Key==Kanana.Flag)manualModel=false;
        PutWorld(row.Key,row.Default);
      }
    }finally{bindingWorld=false;}
    UpdateButtons();if(catalogue!=null)FilterWorld();
    Status(differences.Count+"개 편집   ·   아직 저장하지 않았습니다.");
  }
}
