using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed partial class Hub {
  Panel regions;
  SettingsGrid fieldsGrid;
  Label fieldState,fieldPolicy,fieldReview,zoneNote,fieldActive;
  ComboBox continent,interval,density,ratio;
  Btn readFields,fieldApply,fieldOptions,gearSettings;
  GoldCheck occupied;
  bool readingFields,densityPicked;
  FieldReport readZones;
  List<string[]> fieldRows=new List<string[]>();
  readonly int[] continents={-1,870,0,1,530,571};
  DateTime fieldsRefresh;
  string fieldFailure;
  internal void BotWorkspace(bool placement){
    botsOnly=true;
    favoriteTab.Text=favoriteTab.AccessibleName="인원 설정";favoriteTab.glyph="gm";favoriteTab.Width=113;
    areaTab=B(panels[3],"지역 현황","map",3,117,0,113,37,()=>PickPeople(false),14);
    areaTab.TabFace=true;
    allTab.Text=allTab.AccessibleName="세부 설정";allTab.SetBounds(234,0,113,37);
    Tips.SetToolTip(allTab,"봇 전용 설정 "+TotalRows+"개를 검색하고 편집합니다.");
    openChanges.SetBounds(351,0,88,37);
    BotHead();
    topic="필드·인원";
    PickPeople(!placement);
    Shown+=(s,e)=>{if(!showCatalogue){WorldButtons();PulseFields();}};
  }
  Btn areaTab;
  void PickPeople(bool countsFirst){
    countView=countsFirst;
    WorldTab(false);
  }
  void BotHead(){
    heading.Text="봇 설정";
    subhead.Text=showCatalogue?"금색 칸이나 스위치를 편집하고 미리보기에서 적용 방식을 확인하세요.":
      countView?"세 종류의 배치 인원을 조정하세요. 실제 접속 수는 월드에서 따로 확인합니다.":"유저 위치와 진영별 접속 봇을 확인하세요. 지역당 인원은 ‘인원 설정’에서 지정합니다.";
  }
  void ShowFields(bool open){
    BotHead();
    if(open&&regions==null)MakeFields();
    if(regions!=null)regions.Visible=open&&!countView;
    if(countPane!=null)countPane.Visible=open&&countView;
    areaTab.Kind=open&&!countView?1:3;areaTab.Invalidate();
    if(open){CheckCountReservation();PulseFields();}
  }
  void MakeFields(){
    regions=Box(panels[3],0,45,780,389,Design.Canvas);
    fieldState=L(regions,"서버 확인 중",2,0,560,32,15,Ui.White,true);
    readFields=B(regions,"배치 조회","refresh",2,635,0,145,32,()=>LoadFieldReport(true),13);
    continent=Drop(regions,0,38,146,"대륙");
    continent.Items.AddRange(continents.Select(id=>id<0?"전체 지도":Names.MapName(id)).ToArray());continent.SelectedIndex=0;
    occupied=Put(regions,new GoldCheck{Text="유저 지역만",ForeColor=Ui.White,Font=Ui.F(14)},159,38,120,32);
    interval=Drop(regions,282,38,137,"분포 비교 주기");
    interval.Items.AddRange(new[]{"20분마다 비교","30분마다 비교"});interval.SelectedIndex=home.FieldMonitor.Minutes==30?1:0;
    fieldReview=L(regions,"",430,38,340,32,13,Design.Sub);
    Tips.SetToolTip(interval,"실시간 목록은 계속 갱신됩니다. 선택한 주기에는 유저 분포만 비교합니다. 봇을 강제 이동하거나 서버를 다시 켜지 않습니다.");
    interval.SelectedIndexChanged+=(s,e)=>{home.FieldMonitor.Minutes=interval.SelectedIndex==1?30:20;home.FieldMonitor.Observe(home.FieldSample,DateTime.UtcNow,true);PulseFields();};
    fieldsGrid=Put(regions,new SettingsGrid(),0,76,780,155);
    fieldsGrid.Columns.Clear();fieldsGrid.AccessibleName="유저 위치와 진영별 봇 실측, 지역 설정 및 계획";
    int[] weights={113,171,128,69,65,68,94,101,99,75};
    var headers=new[]{"지도","지역 · 레벨","유저 · 레벨","얼라 봇","호드 봇","미확인","허용 진영","DB 배치","균형 예시","필드봇"};
    for(int i=0;i<headers.Length;i++){
      var col=new DataGridViewTextBoxColumn{HeaderText=headers[i],ReadOnly=true,SortMode=DataGridViewColumnSortMode.NotSortable,
        AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill,MinimumWidth=40,FillWeight=weights[i]};
      fieldsGrid.Columns.Add(col);
    }
    fieldsGrid.Columns[9].DisplayIndex=3;
    fieldsGrid.ScrollBars=ScrollBars.Both;
    fieldsGrid.CellValueNeeded+=(s,e)=>{if(e.RowIndex>=0&&e.RowIndex<fieldRows.Count&&e.ColumnIndex>=0)e.Value=fieldRows[e.RowIndex][e.ColumnIndex];};
    fieldsGrid.CellToolTipTextNeeded+=(s,e)=>{
      if(e.RowIndex<0||e.RowIndex>=fieldRows.Count||e.ColumnIndex<0)return;
      e.ToolTipText=headers[e.ColumnIndex]+"   "+fieldRows[e.RowIndex][e.ColumnIndex]+(e.ColumnIndex==8?"\n활성 필드당 상한을 기준으로 계산한 얼라이언스 / 호드 비교값입니다. 실제 인원은 월드가 결정합니다.":e.ColumnIndex==9?"\n현재 위치와 역할이 확인된 필드봇입니다. 진영별 열은 모든 봇을 포함합니다.":"");
    };
    fieldsGrid.CellFormatting+=(s,e)=>{
      if(e.ColumnIndex==3||e.ColumnIndex==4||e.ColumnIndex==8)
        e.CellStyle.ForeColor=e.CellStyle.SelectionForeColor=e.ColumnIndex==3?Color.FromArgb(136,194,246):e.ColumnIndex==4?Color.FromArgb(255,159,142):Interior.Gold;
    };
    fieldsGrid.Paint+=(s,e)=>{
      if(fieldRows.Count>0)return;
      var area=new Rectangle(16,fieldsGrid.ColumnHeadersHeight+3,fieldsGrid.Width-32,fieldsGrid.Height-fieldsGrid.ColumnHeadersHeight-8);
      using(var font=Ui.F(15))TextRenderer.DrawText(e.Graphics,fieldsGrid.AccessibleDescription,font,area,Design.Sub,
        TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.WordBreak);
    };
    fieldActive=L(regions,"",1,235,780,26,13,Design.Sub);
    density=Drop(regions,0,267,232,"동적 배치 규모");
    density.Items.AddRange(BotLayout.DynamicChoices.Select(d=>d.Name.Replace("유저 지역 · ","")+"   "+d.Range).ToArray());
    density.SelectedIndex=1;
    density.SelectionChangeCommitted+=(s,e)=>densityPicked=true;
    ratio=Drop(regions,243,267,177,"진영별 인원 비교");
    ratio.Items.AddRange(new[]{"예시  얼라 50 : 호드 50","예시  얼라 60 : 호드 40","예시  얼라 40 : 호드 60"});ratio.SelectedIndex=0;
    fieldApply=B(regions,"동적 배치 미리보기","check",1,430,266,188,36,()=>{if(density.SelectedIndex>=0&&density.SelectedIndex<BotLayout.DynamicChoices.Length)ApplyBotLayout(BotLayout.DynamicChoices[density.SelectedIndex]);},14);
    fieldOptions=B(regions,"분산 배치 3종","world",2,630,266,150,36,ChooseBotLayout,14);
    gearSettings=B(regions,"장비·레벨 설정","conf",2,626,339,154,38,()=>{
      WorldTab(true);onlyChanges.Checked=false;searchWorld.Clear();category.SelectedIndex=0;PickTopic("장비·레벨");
    },14);
    Tips.SetToolTip(gearSettings,"봇의 전체 장비 배율과 레벨 구간별 배율을 확인합니다. 버튼을 눌러도 파일은 바뀌지 않습니다.");
    fieldPolicy=L(regions,"",1,308,780,26,13,Interior.Gold);
    zoneNote=L(regions,"",1,335,780,50,13,Design.Sub);
    foreach(var c in new[]{density,ratio,continent})c.SelectedIndexChanged+=(s,e)=>PulseFields();
    occupied.CheckedChanged+=(s,e)=>PulseFields();
    Tips.SetToolTip(fieldOptions,"기존 지역당 1명, 절반 배치, 패치 기본으로 복구하거나 변경합니다.");
    Tips.SetToolTip(fieldApply,"필드 74곳의 상시 배치를 풀고 선택한 지역별 최소·최대 인원만 정합니다. 실제 생성·회수는 서버의 동적 관리가 담당합니다.");
    Tips.SetToolTip(ratio,"진영 비율은 행별 비교용입니다. DB에는 진영 제한이 유지되고 비율은 저장하지 않습니다.");
    MakeCounts();
    SizeFields();
  }
  void SizeFields(){
    if(regions==null)return;
    int w=panels[3].Width,h=panels[3].Height-45;
    FitCounts(w,h);
    regions.Size=new Size(w,h);readFields.Left=w-145;fieldState.Width=w-159;
    fieldReview.Width=w-433;fieldsGrid.Size=new Size(w,h-234);
    fieldActive.SetBounds(1,h-155,w-3,26);
    density.Top=ratio.Top=h-122;fieldApply.Top=fieldOptions.Top=h-123;
    fieldOptions.Left=w-150;fieldApply.Left=w-348;
    fieldPolicy.SetBounds(1,h-81,w-3,26);
    zoneNote.SetBounds(1,h-54,w-168,52);
    gearSettings.SetBounds(w-154,h-47,154,38);
    if(w<970){
      int[] sizes={107,158,122,69,66,65,92,93,98,74};
      for(int i=0;i<fieldsGrid.Columns.Count;i++)fieldsGrid.Columns[i].MinimumWidth=sizes[i];
    }else foreach(DataGridViewColumn col in fieldsGrid.Columns)col.MinimumWidth=40;
  }
  void FieldFooter(){
    selectionInfo.Text=draft.Count>0?"봇 설정에 편집 중인 값이 있습니다. 배치와 별도로 저장해야 합니다.":"‘균형 예시’는 얼라이언스 / 호드 순입니다. 지역별 레벨과 진영 제한은 유지합니다.";
    selectionInfo.ForeColor=draft.Count>0?Interior.Gold:Design.Sub;
  }
  void SyncFieldPreset(){
    if(density==null||readZones==null)return;
    int pick=Array.IndexOf(BotLayout.DynamicChoices,readZones.Profile);
    if(readZones.Standard&&!densityPicked){
      if(density.Items.Count>BotLayout.DynamicChoices.Length)density.Items.RemoveAt(BotLayout.DynamicChoices.Length);
      if(readZones.Profile!=null&&readZones.Profile.Dynamic&&pick<0){
        pick=density.Items.Add("현재 · 필드당 "+readZones.Profile.Target+"명");
      }
      density.SelectedIndex=pick<0?1:pick;
    }
  }
  async void LoadFieldReport(bool manual){
    if(readingFields||Busy||!botsOnly||page!=3||showCatalogue||IsDisposed)return;
    bool offline=!rt.Sql.Ready;
    if(offline&&!manual)return;
    if(offline&&(rt.Busy||rt.Issue!=null)){Status("서버를 확인한 뒤 배치를 다시 조회하세요.");return;}
    if(offline&&!Confirm("현재 배치 조회를 위해 이 설치의 DB만 잠시 켰다가 종료할까요?\n월드와 게임은 실행하지 않습니다."))return;
    var w=new WorkReport();
    readingFields=true;fieldFailure=null;
    try{
      if(offline)SetBusy(w);
      else {readFields.Enabled=false;refreshCounts.Enabled=false;}
      readZones=offline||!rt.World.Ready?await Task.Run(()=>new Core(w){Root=root}.QueryFields(offline)):await home.OnlineZones(manual);
      if(!IsDisposed&&!Disposing){
        home.ActiveLayout=readZones.Standard&&readZones.Profile!=null?readZones.Profile.Name:null;
        SyncFieldPreset();
        BindCounts();CheckCountReservation();
      }
      if(!IsDisposed&&!Disposing&&page==3&&(manual||!DirtyCounts))Status(readZones.Population==null?"배치 원본 확인이 필요합니다.":"저장된 배치를 읽었습니다.   ·   "+readZones.ReadAt.ToString("HH:mm:ss"));
      fieldsRefresh=DateTime.UtcNow.AddMinutes(2);
    }catch(Exception x){
      readZones=null;
      home.ActiveLayout=null;
      fieldFailure="배치 조회 실패";
      fieldsRefresh=DateTime.UtcNow.AddMinutes(1);
      if(!IsDisposed&&!Disposing&&page==3){Status(fieldFailure);if(manual)Error(x);}
    }finally{
      readingFields=false;
      if(!IsDisposed&&!Disposing){
        if(offline&&Busy)Unlock();
        readFields.Enabled=true;refreshCounts.Enabled=true;PulseFields();
      }
    }
  }
  internal void PulseFields(){
    if(page!=3||Busy||regions==null||showCatalogue||IsDisposed||Disposing||!(countView?countPane.Visible:regions.Visible))return;
    var now=DateTime.UtcNow;
    if(rt.World.Ready&&rt.Sql.Ready&&!readingFields&&now>=fieldsRefresh)LoadFieldReport(false);
    var s=home.FieldSample;
    if(countView){PulseCounts(s);return;}
    bool live=FieldReport.Fresh(s,now);
    int pending=live?s.All.Count(x=>!x.InWorld||x.Zone<=0||x.Map<0):0;
    fieldState.Text=live?Roster.Heading(s)+"    ·    "+FieldReport.Factions(s,now,false)+(pending>0?"    ·    위치 미확인 "+pending:""):FieldReport.State(s,now)+"   ·   실시간 인원은 확인된 경우에만 표시합니다.";
    var watch=home.FieldMonitor;
    fieldReview.Text=!live?"실시간 집계 대기":watch.Summary+(watch.At==default(DateTime)?"":"   ·   "+watch.At.ToLocalTime().ToString("HH:mm")+" 기준");
    var active=readZones;
    var mode=active==null?null:active.Profile;
    var picked=density.SelectedIndex>=0&&density.SelectedIndex<BotLayout.DynamicChoices.Length?BotLayout.DynamicChoices[density.SelectedIndex]:mode;
    int percent=ratio.SelectedIndex==1?60:ratio.SelectedIndex==2?40:50;
    var rows=FieldReport.Rows(active,s,now,continents[continent.SelectedIndex],occupied.Checked,picked==null?0:picked.Target,percent);
    bool changed=rows.Count!=fieldRows.Count||!rows.Zip(fieldRows,(a,b)=>a.SequenceEqual(b)).All(l=>l);
    if(changed){
      fieldRows=rows;
      if(fieldsGrid.RowCount!=rows.Count)fieldsGrid.RowCount=rows.Count;
      fieldsGrid.Invalidate();
    }
    string who=active==null?(readingFields?"배치 확인 중":fieldFailure??"‘배치 조회’에서 74개 필드의 저장값을 확인하세요."):
      active.ReadAt.ToString("HH:mm:ss")+" 조회   ·   "+(mode==null||!active.Standard?"기준과 다른 배치 · 저장 제한":mode.Summary);
    string empty=rows.Count!=0?"":readingFields?"필드의 배치 설정을 읽고 있습니다.":fieldFailure!=null?"배치를 확인하지 못했습니다. 배치 조회로 다시 시도하세요.":
      occupied.Checked?(!live?"접속자 위치를 확인할 수 없습니다.":s.Players==0?"접속한 유저가 없습니다.":"이 범위에서 위치가 확인된 유저가 없습니다."):
      active==null?"‘배치 조회’를 누르면 월드를 켜지 않고 저장된 지역 설정을 볼 수 있습니다.":"이 지도에 표시할 필드가 없습니다.";
    if(fieldsGrid.AccessibleDescription!=empty){fieldsGrid.AccessibleDescription=empty;fieldsGrid.Invalidate();}
    fieldActive.Text=who+(rows.Count==0?"":"     ·     "+rows.Count+"개 지역 표시");
    fieldActive.ForeColor=fieldFailure!=null?Ui.Red:Design.Sub;
    bool managed=BotLayout.ReadyForDynamic(document);
    fieldPolicy.Text=!managed?"동적 배치 조건   ·   필드 봇 켜기, 동적 관리 켜기, 봇 강제 활성화 끄기":"동적 배치   ·   필드 상시 배치를 해제합니다. 유저 위치·대기열에 따른 생성과 회수 시점은 월드가 정합니다.";
    zoneNote.Text="필드봇은 현재 역할 기준이며 진영별 열은 모든 봇을 포함합니다. 20·30분은 분포 비교 주기입니다.\r\n레벨 구간별 장비 배율을 조정할 수 있습니다. 개인 장비는 조회하지 않습니다.";
    fieldOptions.Enabled=!readingFields&&!DirtyCounts&&!HasCountReservation&&rt.Issue==null&&fieldFailure==null&&
      (!rt.Busy||rt.World.Ready&&rt.Sql.Ready&&active!=null&&active.Population!=null)&&
      (active==null||(active.Profile!=null&&active.Standard));
    fieldApply.Enabled=fieldOptions.Enabled&&managed&&density.SelectedIndex>=0&&density.SelectedIndex<BotLayout.DynamicChoices.Length;
    if(rt.World.Ready)fieldPolicy.Text="서버 가동 중   ·   배치 변경은 다음 월드 시작 전에 반영됩니다. 유저가 있는 필드의 생성·회수는 월드가 관리합니다.";
    if(DirtyCounts||HasCountReservation)fieldPolicy.Text=DirtyCounts?"‘인원 설정’에 편집 중인 배치가 있습니다. 먼저 저장하거나 입력을 되돌리세요.":"‘인원 설정’에 예약이 있습니다. 적용하거나 예약을 취소한 뒤 다시 변경하세요.";
    if(live&&s.Players==0&&occupied.Checked)fieldActive.Text="유저가 있는 지역이 없습니다.   ·   "+who;
  }
}
