using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;

sealed partial class Hub {
  SettingsGrid settingsGrid;
  Label foundCount,selectedKey,editGuide,readOnlyNote,storedValue,stockValue;
  int sortColumn=-1;
  bool reverse;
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
    // Build the catalogue off-screen. Only realize native handles for visible
    // fields after the first filter and the final card sizes are known.
    catalogue=Put(host,new WallPane{Visible=false,BackColor=Design.Canvas},0,45,780,389);
    L(catalogue,"검색",0,0,40,34,14,Ui.Quiet,true);
    var shell=Box(catalogue,40,0,260,33,Design.Shade);
    shell.Paint+=(s,e)=>{
      Ui.Glyph(e.Graphics,"magnify",8,8,17,Interior.Soft);
      using(var pen=new Pen(searchWorld.Focused?Interior.Gold:Interior.Edge))e.Graphics.DrawRectangle(pen,0,0,259,32);
    };
    searchWorld=Put(shell,new TextBox{Font=Ui.F(14),BorderStyle=BorderStyle.None,BackColor=Design.Shade,
      ForeColor=Ui.White,AccessibleName="항목명, 분류 또는 한글 설명 검색",MaxLength=96},31,7,221,23);
    FieldTheme.Hint(searchWorld,"설정 이름 또는 설명 검색");
    shell.Click+=(s,e)=>searchWorld.Focus();
    Tips.SetToolTip(searchWorld,"설정 키 또는 한글 설명으로 검색합니다. 여러 단어는 공백으로 구분하세요. Ctrl+F");
    searchWorld.Enter+=(s,e)=>shell.Invalidate();searchWorld.Leave+=(s,e)=>shell.Invalidate();
    category=Drop(catalogue,311,1,159,"분류");category.DropDownWidth=276;
    onlyChanges=Put(catalogue,new GoldCheck{Text="변경된 항목만 보기",ForeColor=Ui.White,Font=Ui.F(14)},484,0,148,33);
    foundCount=L(catalogue,"",634,0,146,33,13,Design.Sub);foundCount.TextAlign=ContentAlignment.MiddleRight;
    settingsGrid=Put(catalogue,new SettingsGrid(),0,42,780,196);
    settingsGrid.ColumnHeaderMouseClick+=(s,e)=>{
      if(e.ColumnIndex<0||e.Button!=MouseButtons.Left)return;
      reverse=e.ColumnIndex==sortColumn&&!reverse;sortColumn=e.ColumnIndex;
      foreach(DataGridViewColumn column in settingsGrid.Columns)
        column.HeaderCell.SortGlyphDirection=column.Index==sortColumn?reverse?SortOrder.Descending:SortOrder.Ascending:SortOrder.None;
      FilterWorld();
    };
    settingsGrid.CellPainting+=StyleWorld;
    settingsGrid.CellValueNeeded+=WorldCell;
    settingsGrid.CellFormatting+=WorldColor;
    // SelectionChanged can still report the previous CurrentCell. Update
    // the editor only once the new row has become current.
    settingsGrid.CurrentCellChanged+=(s,e)=>{if(!filling)SelectWorld();};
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
    detail=Box(catalogue,0,245,780,143,Design.Bar);
    detailName=L(detail,"선택한 설정",12,3,532,29,16,Interior.Gold,true);
    resetOne=B(detail,"원본값","undo",2,561,3,93,30,()=>ResetDefaults(true),13);
    undoOne=B(detail,"편집 취소","x",2,659,3,111,30,UndoDetail,13);
    selectedKey=L(detail,"",12,34,359,26,15,Ui.White,true);
    description=Put(detail,new TextBox{Font=Ui.F(13),ReadOnly=true,Multiline=true,WordWrap=true,ScrollBars=ScrollBars.None,BorderStyle=BorderStyle.None,
      AccessibleName="선택한 설정의 설명과 검증 기준",BackColor=Design.Bar,ForeColor=Design.Sub},15,66,354,65);
    description.HandleCreated+=(s,e)=>FieldTheme.Scroll(description);
    detail.Paint+=(s,e)=>Ui.Rule(e.Graphics,detail.Width-402,43,detail.Width-402,132,Interior.Edge);
    var saved=Box(detail,389,40,110,63,Interior.Well);
    var stock=Box(detail,506,40,110,63,Interior.Well);
    var edit=Box(detail,623,40,145,63,Interior.Well);
    L(saved,"저장값",7,3,93,21,13,Design.Sub);
    L(stock,"8.1 원본",7,3,96,21,13,Design.Sub);
    L(edit,"편집값",7,3,131,21,13,Design.Sub);
    storedValue=L(saved,"",6,22,98,36,15,Ui.White,true);
    stockValue=L(stock,"",6,22,98,36,15,Ui.White,true);
    inputBand=Box(edit,4,22,137,39,Design.Canvas);
    detailInput=ValueInput(inputBand,3,3,131,"편집값",255);
    detailToggle=Put(inputBand,new WorldSwitch(""){AccessibleName="편집값",BackColor=Design.Card},1,0,135,39);
    detailEnum=Drop(inputBand,2,3,133,"서버 유형");detailEnum.Items.AddRange(WorldOptions.Field("GameType").Names);
    readOnlyNote=L(inputBand,"",2,0,133,39,13,Ui.Quiet,true);readOnlyNote.TextAlign=ContentAlignment.MiddleCenter;
    editGuide=L(detail,"",389,104,381,37,13,Interior.Gold);
    searchWorld.TextChanged+=(s,e)=>FilterWorld();category.SelectedIndexChanged+=(s,e)=>FilterWorld();
    onlyChanges.CheckedChanged+=(s,e)=>FilterWorld();
    detailInput.TextChanged+=(s,e)=>{if(!selecting&&selectedWorld!=null)EditDetail(detailInput.Text);};
    detailEnum.SelectedIndexChanged+=(s,e)=>{
      if(!selecting&&detailEnum.SelectedIndex>=0)EditDetail(WorldOptions.Field("GameType").Values[detailEnum.SelectedIndex]);
    };
    detailToggle.CheckedChanged+=(s,e)=>{if(!selecting&&selectedWorld!=null)EditDetail(detailToggle.Checked?selectedWorld.Rule.On:selectedWorld.Rule.Off);};
    MakeCards();FillGroups();
  }
  void FillGroups(){
    if(category==null)return;
    filling=true;
    try{
      string keep=category.Text;category.Items.Clear();
      category.Items.AddRange(new[]{"전체 분류","활성 / 비활성","숫자 입력","보기 전용","리로드 후보","재실행 / 미확인"});
      if(document!=null)foreach(string group in document.Rows.Where(x=>!botsOnly||WorldTopics.Bot(x)).Select(x=>x.Rule.Group).Distinct())category.Items.Add(group);
      category.SelectedIndex=Math.Max(0,category.Items.IndexOf(keep));
    }finally{filling=false;}
  }
  bool Within(WorldRow row,string[] terms){
    if(!WorldTopics.In(row,topic,botsOnly))return false;
    if(onlyChanges.Checked&&(!row.Editable||!draft.ContainsKey(row.Key)))return false;
    switch(category.SelectedIndex){
      case 1:if(!row.Rule.Switch)return false;break;
      case 2:if((!row.Rule.Int&&!row.Rule.Real)||row.Key=="GameType")return false;break;
      case 3:if(row.Editable)return false;break;
      case 4:if(!row.Editable||!WorldReload.Can(row.Key))return false;break;
      case 5:if(!row.Editable||WorldReload.Can(row.Key))return false;break;
      default:if(category.SelectedIndex>=6&&row.Rule.Group!=category.Text)return false;break;
    }
    if(terms.Length==0)return true;
    var opt=WorldOptions.Field(row.Key);
    string text=row.Key+" "+row.Rule.Caption+" "+row.Rule.Group+" "+row.Rule.Description+" "+(opt==null?"":opt.Label+" "+opt.Hint)+" "+row.Line;
    return terms.All(x=>text.IndexOf(x,StringComparison.OrdinalIgnoreCase)>=0);
  }
  void FilterWorld(){
    if(filling||settingsGrid==null)return;
    filling=true;
    try{
      var terms=searchWorld.Text.Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);
      int old=selectedWorld==null?-1:selectedWorld.Line;
      visibleWorld=document==null?new List<WorldRow>():document.Rows.Where(x=>Within(x,terms)).ToList();
      if(sortColumn>=0){
        visibleWorld=reverse?visibleWorld.OrderByDescending(SortValue,StringComparer.CurrentCultureIgnoreCase).ToList():
          visibleWorld.OrderBy(SortValue,StringComparer.CurrentCultureIgnoreCase).ToList();
      }
      foundCount.Text=visibleWorld.Count+" / "+(document==null?"—":TotalRows.ToString())+"개";
      settingsGrid.RowCount=visibleWorld.Count;
      if(visibleWorld.Count!=0){
        int i=Math.Max(0,visibleWorld.FindIndex(x=>x.Line==old));
        settingsGrid.CurrentCell=settingsGrid.Rows[i].Cells[1];
        if(tableMode&&!settingsGrid.Rows[i].Displayed)settingsGrid.FirstDisplayedScrollingRowIndex=i;
      }
      settingsGrid.Invalidate();
    }finally{filling=false;}
    SelectWorld();
  }
  string SortValue(WorldRow row){
    if(sortColumn==0)return row.Line.ToString("D8");
    if(sortColumn==1)return row.Key;
    if(sortColumn==5)return row.Status;
    if(row.Hidden)return "보호됨";
    string v=sortColumn==2?row.Value:sortColumn==3?(row.Editable?Proposed(row):null):row.Default;
    if(String.IsNullOrEmpty(v))return "";
    if(row.Rule.Switch)return row.Rule.SwitchText(v);
    decimal number;
    if(decimal.TryParse(v,System.Globalization.NumberStyles.AllowLeadingSign|System.Globalization.NumberStyles.AllowDecimalPoint,
      System.Globalization.CultureInfo.InvariantCulture,out number)&&number>=int.MinValue&&number<=uint.MaxValue)
      return (number-int.MinValue).ToString("0000000000.0000000000",System.Globalization.CultureInfo.InvariantCulture);
    return v;
  }
  void StyleWorld(object sender,DataGridViewCellPaintingEventArgs e){
    if(e.RowIndex<0||e.RowIndex>=visibleWorld.Count)return;
    var row=visibleWorld[e.RowIndex];
    if(e.ColumnIndex!=5&&(e.ColumnIndex!=2||!row.Hidden))return;
    e.Paint(e.ClipBounds,DataGridViewPaintParts.Background|DataGridViewPaintParts.SelectionBackground|DataGridViewPaintParts.Border);
    var tone=e.ColumnIndex==2?Interior.Soft:row.Hidden&&row.Status.Contains("민감")?Interior.Gold:
      row.Editable?WorldReload.Can(row.Key)?Interior.On:Ui.Accent:Color.FromArgb(153,201,200);
    Interior.Badge(e.Graphics,Convert.ToString(e.FormattedValue),e.CellBounds,tone,12);
    e.Handled=true;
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
    RenderCards();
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
      detailName.Text=r==null?"선택한 설정":r.Rule.Caption+"   ·   "+r.Rule.TypeText;
      selectedKey.Text=r==null?"검색 결과가 없습니다":r.Line+"행   "+r.Key;
      Tips.SetToolTip(selectedKey,selectedKey.Text);
      editGuide.Text=r==null?"검색어를 지우거나 분류를 변경하세요.":edit?r.Status+"   ·   ‘변경 저장’을 눌러야 파일에 반영됩니다.":
        r.Hidden?"보호됨   ·   값은 표시하거나 변경하지 않습니다.":r.Status+"   ·   보기 전용";
      storedValue.Text=r==null?"—":r.Saved;
      stockValue.Text=r==null||r.Hidden?"—":r.Default==null?"미확인":r.DefaultText;
      foreach(var label in new[]{editGuide,storedValue,stockValue})Tips.SetToolTip(label,label.Text);
      description.Text=r==null?"":r.Rule.Group+"   ·   "+r.Explanation;
      var longText=TextRenderer.MeasureText(description.Text,description.Font,new Size(description.Width-4,10000),TextFormatFlags.WordBreak).Height>description.Height;
      description.ScrollBars=longText?ScrollBars.Vertical:ScrollBars.None;
      Tips.SetToolTip(description,description.Text);
      description.SelectionStart=0;description.ScrollToCaret();
      detailToggle.Visible=edit&&r.Rule.Switch;
      detailEnum.Visible=edit&&r.Key=="GameType";
      detailInput.Parent.Parent.Visible=edit&&!r.Rule.Switch&&r.Key!="GameType";
      readOnlyNote.Visible=!edit;
      readOnlyNote.Text=r==null?"—":r.Duplicate?"중복 · 보기 전용":r.Hidden?"보호됨":"보기 전용";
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
    }finally{selecting=false;RenderCards();}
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
    Status("원본값을 편집 화면에 반영했습니다. 파일 변경 없음");
  }
}
