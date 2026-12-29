using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

// These are search shortcuts over actual config keys, never type or validity rules.
static class WorldTopics {
  internal static readonly string[] World={"전체","인던","스탯","경험치","생명력","전투","전리품","봇","서버"};
  internal static readonly string[] Bots={"전체","필드·인원","대화·AI","장비·레벨","전투","대기열","경매장"};
  internal static bool Bot(WorldRow r){return r.Key.StartsWith("PlayerBots.",StringComparison.Ordinal)||r.Key.StartsWith("AuctionHouseBot.",StringComparison.Ordinal);}
  internal static bool In(WorldRow row,string group,bool bots){
    string k=row.Key;
    if(bots&&!Bot(row))return false;
    if(group=="전체")return true;
    if(group=="경매장")return k.StartsWith("AuctionHouseBot.");
    if(bots&&!k.StartsWith("PlayerBots."))return false;
    string pattern;
    switch(group){
      case "인던":pattern=@"Instance|Dungeon|Raid|Lfg";break;
      case "스탯":pattern=@"^Stats\.|^Rate\.(Health|Mana|Rage|RunicPower|Focus|Chi|Energy|Talent|MoveSpeed)|^PlayerSave\.Stats|^MaxPlayerLevel|^StartPlayerLevel|IgnoreReqStats";break;
      case "경험치":pattern=@"\.XP\.|^MaxGroupXPDistance|GiveXPForKills|^Guild\.(XPModifier|DailyXPCap)|^Rate\.Rest\.|^RecruitAFriend\.";break;
      case "생명력":pattern=@"Health|\.HP$|HpThreshold";break;
      case "전리품":pattern=@"^Rate\.Drop|^Currency\.|^PvPToken|^BlackMarket|^Rate\.Auction";break;
      case "봇":return Bot(row);
      case "전투":pattern=@"Damage|Healing|HpThreshold|^Battleground|^Arena|^Wintergrasp|^SoloQueue|^Threat|Aggro|^Death\.|Duel|HealerChance|TankChance|WorldBoss";break;
      case "서버":pattern=@"Server|Database|^Realm|^Network|^MapUpdate|^Grid|^PlayerLimit|^GameType|^Process|^UseProcessors|^DataDir|^LogsDir|^SaveRespawn|^BindIP|^PlayerSave|^MaxCore|^UpdateUptime";break;
      case "필드·인원":pattern=@"Amount|World|City|Dynamic|Active|Login|Guild|Farming|Idle|Hunter|Alt|Mount|Path|Name|WhoList|Connection|Invite|SecurityLevel";break;
      case "대화·AI":pattern=@"\.AI\.|Chat|LLM";break;
      case "장비·레벨":pattern=@"Gear|ItemLevel|MaxLevel";break;
      case "대기열":pattern=@"Que|Lfg|Arena|BG|HealerChance|TankChance";break;
      default:return false;
    }
    return Regex.IsMatch(k,pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
  }
}

sealed partial class Hub {
  sealed class SettingTile {
    internal Panel Pane;
    internal Label Title,Key,Value;
    internal TextBox Input;
    internal WorldSwitch Switch;
    internal ComboBox List;
    internal WorldRow Row;
  }
  readonly List<SettingTile> tiles=new List<SettingTile>();
  readonly List<Btn> topics=new List<Btn>();
  bool botsOnly,tableMode,renderingCards,showCatalogue;
  string topic="전체";
  Panel detail,cardHost,pager;
  Label detailName,pageCount,emptyCards;
  Btn tableButton,backCards,nextCards;
  int cardPage,cardSize=6,cardColumns=3;
  int TotalRows{get{return document==null?0:botsOnly?document.Rows.Count(WorldTopics.Bot):document.Rows.Count;}}
  void MakeCards(){
    var names=botsOnly?WorldTopics.Bots:WorldTopics.World;
    foreach(string name in names){
      var k=name;
      var b=B(catalogue,k,"",k==topic?1:3,0,39,84,33,()=>PickTopic(k),13);
      b.TabFace=true;b.AccessibleName="분류  "+k;topics.Add(b);
    }
    tableButton=B(catalogue,"표 보기","",2,680,39,100,32,ToggleTable,13);
    pager=Box(catalogue,634,0,146,33,Design.Canvas);
    backCards=B(pager,"‹","",2,0,0,36,33,()=>FlipCards(-1),21);backCards.AccessibleName="이전 설정 쪽";
    pageCount=L(pager,"",36,0,74,33,13,Interior.Gold,true);pageCount.TextAlign=ContentAlignment.MiddleCenter;
    nextCards=B(pager,"›","",2,110,0,36,33,()=>FlipCards(1),21);nextCards.AccessibleName="다음 설정 쪽";
    cardHost=Box(catalogue,0,76,780,164,Design.Canvas);
    emptyCards=L(cardHost,"검색어 또는 분류를 바꿔 보세요.",10,0,752,140,16,Interior.Soft);
    emptyCards.TextAlign=ContentAlignment.MiddleCenter;
    cardHost.MouseWheel+=(s,e)=>{
      if(e.Delta==0)return;
      var handled=e as HandledMouseEventArgs;if(handled!=null)handled.Handled=true;
      FlipCards(e.Delta<0?1:-1);
    };
    KeyDown+=(s,e)=>{
      if(page!=3||!AllVisible||tableMode||Busy||description.Focused||detailEnum.DroppedDown||category.DroppedDown)return;
      if(e.KeyCode==Keys.PageDown||e.KeyCode==Keys.PageUp){
        e.Handled=e.SuppressKeyPress=true;FlipCards(e.KeyCode==Keys.PageDown?1:-1);
      }
    };
    Tips.SetToolTip(pager,"Page Up / Page Down으로 설정을 넘깁니다.");
    settingsGrid.Visible=false;
  }
  void PickTopic(string name){
    if(topic!=name)selectedWorld=null;
    topic=name;
    foreach(var b in topics){b.Kind=b.Text==topic?1:3;b.Invalidate();}
    FilterWorld();
  }
  void ToggleTable(){
    tableMode=!tableMode;
    tableButton.Text=tableButton.AccessibleName=tableMode?"칸 보기":"표 보기";
    settingsGrid.Visible=tableMode;cardHost.Visible=!tableMode;
    LayoutCatalogue();FilterWorld();
    if(tableMode)settingsGrid.Focus();
  }
  void FlipCards(int step){
    if(settingsGrid==null||tableMode||visibleWorld.Count==0)return;
    int first=(cardPage+step)*cardSize;
    if(first<0||first>=visibleWorld.Count)return;
    if(cardHost.ContainsFocus)searchWorld.Focus();
    settingsGrid.CurrentCell=settingsGrid.Rows[first].Cells[1];
    SelectWorld();
  }
  void LayoutCatalogue(){
    if(catalogue==null)return;
    int width=panels[3].Width,height=panels[3].Height-45;
    catalogue.Size=new Size(width,height);
    pager.Left=width-146;pager.Visible=!tableMode;
    foundCount.SetBounds(628,0,width-628-(tableMode?0:154),33);
    bool tight=foundCount.Width<124;
    if(tight){
      int end=width-(tableMode?0:154);
      foundCount.SetBounds(end-100,0,100,33);
      onlyChanges.SetBounds(end-210,0,108,33);onlyChanges.Text="변경만 보기";
      category.Left=306;category.Width=Math.Max(100,end-523);
    }else{
      onlyChanges.SetBounds(484,0,144,33);onlyChanges.Text="변경된 항목만 보기";category.Width=159;category.Left=311;
    }
    int span=(width-98)/topics.Count;
    for(int i=0;i<topics.Count;i++)topics[i].SetBounds(i*span,38,span-2,33);
    tableButton.SetBounds(width-94,38,94,33);
    detail.SetBounds(0,height-144,width,143);
    int more=width-780;
    description.Width=354+more;selectedKey.Width=359+more;
    resetOne.Left=561+more;undoOne.Left=659+more;editGuide.Left=389+more;
    storedValue.Parent.Left=389+more;stockValue.Parent.Left=506+more;inputBand.Parent.Left=623+more;
    var rect=new Rectangle(0,76,width,height-226);
    settingsGrid.Bounds=cardHost.Bounds=rect;
    settingsGrid.Columns[1].Width=270+more;
    cardColumns=width>=1060?3:2;
    cardSize=cardColumns*Math.Min(5,Math.Max(2,(rect.Height+6)/77));
    if(catalogue.Visible||tiles.Count!=0)RenderCards();
  }
  void AddTile(){
    var t=new SettingTile();
    tiles.Add(t);
    Panel p=t.Pane=Box(cardHost,0,0,375,75,Design.Card);
    t.Title=L(p,"",12,3,218,32,15,Ui.White,true);
    t.Key=L(p,"",12,40,350,26,12,Design.Sub);
    t.Input=ValueInput(p,246,7,117,"새 값",20);
    t.Switch=Put(p,new WorldSwitch(""){BackColor=Design.Card},238,3,130,40);
    t.List=Drop(p,219,7,146,"서버 유형");t.List.Items.AddRange(WorldOptions.Field("GameType").Names);
    t.Value=L(p,"",235,5,130,34,14,Interior.Soft,true);t.Value.TextAlign=ContentAlignment.MiddleRight;
    p.Paint+=(s,e)=>{
      if(t.Row!=null&&t.Row==selectedWorld)
        using(var pen=new Pen(Interior.Gold,2))e.Graphics.DrawLine(pen,2,8,2,p.Height-9);
    };
    foreach(Control c in new Control[]{p,t.Title,t.Key,t.Value}){
      c.Cursor=Cursors.Hand;
      c.Click+=(s,e)=>{if(t.Row==null)return;ChooseTile(t);if(t.Row.Editable)FocusValue();};
    }
    foreach(Control c in new Control[]{t.Input,t.Switch,t.List})c.Enter+=(s,e)=>ChooseTile(t);
    t.Input.TextChanged+=(s,e)=>TileEdited(t,t.Input.Text);
    t.Switch.CheckedChanged+=(s,e)=>{
      if(t.Row!=null)TileEdited(t,t.Switch.Checked?t.Row.Rule.On:t.Row.Rule.Off);
    };
    t.List.SelectedIndexChanged+=(s,e)=>{
      if(t.List.SelectedIndex>=0)TileEdited(t,WorldOptions.Field("GameType").Values[t.List.SelectedIndex]);
    };
  }
  void ChooseTile(SettingTile t){
    if(renderingCards||t.Row==null||t.Row==selectedWorld)return;
    var index=visibleWorld.IndexOf(t.Row);
    if(index<0)return;
    settingsGrid.CurrentCell=settingsGrid.Rows[index].Cells[1];
    SelectWorld();
  }
  void TileEdited(SettingTile t,string v){
    if(renderingCards||selecting||bindingWorld||t.Row==null||!t.Row.Editable)return;
    // Selection changes must not replace the keystroke that triggered the edit.
    var row=t.Row;
    ChooseTile(t);
    if(row!=selectedWorld)return;
    EditDetail(v);
    SelectWorld();
  }
  void RenderCards(){
    if(cardHost==null||renderingCards||tableMode||!showCatalogue)return;
    renderingCards=true;
    cardHost.SuspendLayout();
    try{
      int count=visibleWorld.Count;
      int pages=(count+cardSize-1)/cardSize;
      cardPage=Math.Max(0,visibleWorld.IndexOf(selectedWorld))/cardSize;
      pageCount.Text=(count==0?0:cardPage+1)+" / "+pages;
      backCards.Enabled=cardPage>0;nextCards.Enabled=cardPage+1<pages;
      emptyCards.Width=cardHost.Width-20;emptyCards.Visible=count==0;
      int cols=cardColumns,rows=cardSize/cols;
      int cw=(cardHost.Width+8)/cols,ch=(cardHost.Height+6)/rows;
      while(tiles.Count<cardSize)AddTile();
      for(int j=0;j<tiles.Count;j++){
        int i=cardPage*cardSize+j;
        var t=tiles[j];
        var p=t.Pane;
        if(j>=cardSize||i>=count){p.Visible=false;t.Row=null;continue;}
        var r=t.Row=visibleWorld[i];
        bool edit=r.Editable,sw=edit&&r.Rule.Switch,list=edit&&r.Key=="GameType",input=edit&&!sw&&!list;
        bool changed=edit&&draft.ContainsKey(r.Key);
        string v=edit?Proposed(r):"";
        int w=cw-8,h=ch-6;
        p.SetBounds((j%cols)*cw,(j/cols)*ch,w,h);
        int right=w-11;
        t.Title.SetBounds(13,5,right-19-(sw?130:list?146:input?117:109),33);
        t.Title.Text=r.Rule.Caption;
        t.Title.ForeColor=changed?(r.Rule.Valid(v)?Ui.Gold:Ui.Red):Ui.White;
        t.Key.SetBounds(13,h-31,w-23,25);
        t.Key.Text=(changed?"편집 중   ":r.Duplicate?"중복 "+r.Line+"행   ":"")+r.Key;
        t.Key.ForeColor=changed?Interior.Gold:Design.Sub;
        t.Value.Visible=!edit;
        t.Value.SetBounds(right-110,6,110,34);
        t.Value.Text=edit?"":r.Saved;
        t.Input.Parent.Parent.Visible=input;t.Input.Parent.Parent.Left=right-117;
        t.Switch.Visible=sw;t.Switch.Left=right-130;t.List.Visible=list;t.List.Left=right-146;
        if(input){
          t.Input.MaxLength=r.Rule.Text?255:20;
          if(t.Input.Text!=v)t.Input.Text=v;
        }
        if(sw)t.Switch.Checked=v==r.Rule.On;
        if(list)t.List.SelectedIndex=Array.IndexOf(WorldOptions.Field("GameType").Values,v);
        var active=sw?(Control)t.Switch:list?t.List:input?(Control)t.Input:t.Value;
        string tip=r.Rule.Caption+"   ·   "+r.Key+"\n저장 "+r.Saved+"   /   8.1 원본 "+r.DefaultText+"\n"+r.Explanation;
        active.AccessibleName=r.Rule.Caption+" "+r.Key;
        active.AccessibleDescription=r.Status+" "+r.Explanation;
        active.Name="card_"+r.Key;
        foreach(Control c in new Control[]{active,p,t.Title,t.Key})if(Tips.GetToolTip(c)!=tip)Tips.SetToolTip(c,tip);
        p.Visible=true;p.Invalidate();
      }
    }finally{cardHost.ResumeLayout(false);renderingCards=false;}
  }
}
