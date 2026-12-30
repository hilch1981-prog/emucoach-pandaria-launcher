using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

// Compact and full update lists share the same, version-bound selection.
sealed class UpdateRow:CheckBox {
  internal bool Mandatory;
  internal Present State;
  internal string From="—",To="—",Included="—",Badge="확인 중…";
  internal Color Ink=Ui.Quiet;
  bool hot,down;
  internal UpdateRow(E81Channel c){
    Text=c.Title;Name="update_"+c.Id;AccessibleName=Text;AutoSize=false;Appearance=Appearance.Button;
    BackColor=Design.Card;Cursor=Cursors.Hand;FlatStyle=FlatStyle.Flat;Checked=true;
    SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.Opaque,true);
  }
  protected override void OnMouseDown(MouseEventArgs e){down=e.Button==MouseButtons.Left;Invalidate();base.OnMouseDown(e);}
  protected override void OnMouseUp(MouseEventArgs e){down=false;Invalidate();base.OnMouseUp(e);}
  protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)down=false;Invalidate();base.OnMouseCaptureChanged(e);}
  protected override void OnMouseEnter(EventArgs e){hot=true;Invalidate();base.OnMouseEnter(e);}
  protected override void OnMouseLeave(EventArgs e){hot=false;Invalidate();base.OnMouseLeave(e);}
  protected override void OnPaint(PaintEventArgs e){
    var g=e.Graphics;
    Interior.Below(g,this);
    if(Enabled&&(hot||down||Focused&&ShowFocusCues)){
      using(var b=new SolidBrush(Color.FromArgb(down?57:23,Interior.Gold)))g.FillRectangle(b,0,0,Width,Height);
    }
    Ui.Rule(g,1,0,Width-2,0,Color.FromArgb(74,145,166,167));
    if(Mandatory)Ui.T(g,"필수",6,0,58,Height,14,Ui.Gold,true,TextFormatFlags.HorizontalCenter);
    else Interior.Tick(g,new Rectangle(24,(Height-16)/2,16,16),CheckState,Enabled,hot||Focused);
    Ui.T(g,Text,72,0,167,Height,15,Enabled||Mandatory?Ui.White:Design.Sub,true);
    var center=TextFormatFlags.HorizontalCenter;
    Interior.Badge(g,InstallState.Text(State),new Rectangle(232,0,112,Height),InstallState.Ink(State),13);
    Ui.T(g,From,345,0,81,Height,14,Design.Clear,false,center);
    Ui.T(g,To,426,0,84,Height,14,Design.Clear,false,center);
    Ui.T(g,Included,510,0,82,Height,14,Design.Sub,false,center);
    Interior.Badge(g,Badge,new Rectangle(594,0,175,Height),Ink,13);
    if(Focused&&ShowFocusCues)Design.FocusRing(g,new RectangleF(2,2,Width-5,Height-5),false);
  }
}

sealed partial class Hub {
  readonly Dictionary<string,UpdateRow> compact=new Dictionary<string,UpdateRow>();
  readonly HashSet<string> ignored=new HashSet<string>();
  CheckBox quickRepair;
  Label koSummary,quickSummary,pairTip;
  Btn easyStart;
  Button retryEasy;
  InstallState presence=new InstallState();
  bool binding,versionCheck=true;
  bool RequiredKo {get{return easy&&presence.Korean==Present.No;}}
  void MakeUpdates(Panel host){
    host.Paint+=(s,e)=>{
      Ui.Glyph(e.Graphics,"world",13,12,24,Interior.Gold);
      Ui.Glyph(e.Graphics,"refresh",548,271,16,Interior.Gold);
    };
    L(host,"한글화 설치",44,4,113,43,19,Ui.White,true);
    koSummary=Badge(host,155,5,130,42,13);
    var modelBand=Box(host,386,5,391,39,Interior.Well);
    quickSummary=L(modelBand,"",6,0,375,39,14,Design.Sub);
    quickSummary.TextAlign=ContentAlignment.MiddleRight;
    var head=Box(host,0,50,780,208,Design.Card);
    L(head,"선택",11,0,50,29,13,Ui.Quiet,true).TextAlign=ContentAlignment.MiddleCenter;
    L(head,"항목",72,0,144,29,13,Ui.Quiet,true);
    L(head,"설치 상태",232,0,112,29,13,Ui.Quiet,true).TextAlign=ContentAlignment.MiddleCenter;
    L(head,"설치 버전",345,0,81,29,13,Ui.Quiet,true).TextAlign=ContentAlignment.MiddleCenter;
    L(head,"받을 버전",426,0,84,29,13,Ui.Quiet,true).TextAlign=ContentAlignment.MiddleCenter;
    L(head,"내장 버전",510,0,82,29,13,Ui.Quiet,true).TextAlign=ContentAlignment.MiddleCenter;
    L(head,"업데이트",594,0,180,29,13,Ui.Quiet,true).TextAlign=ContentAlignment.MiddleCenter;
    for(int i=0;i<E81Channel.All.Length;i++){
      var c=E81Channel.All[i];
      var control=Put(head,new UpdateRow(c),2,30+i*35,776,35);
      compact.Add(c.Id,control);
      control.CheckedChanged+=(s,e)=>Mark(c.Id,control.Checked);
    }
    quickRepair=Put(host,new GoldCheck{Checked=true,Text="같은 버전의 애드온도 복구",ForeColor=Design.Clear,Font=Ui.F(14),Cursor=Cursors.Hand},6,259,254,39);
    quickRepair.CheckedChanged+=(s,e)=>repair.Checked=quickRepair.Checked;
    repair.CheckedChanged+=(s,e)=>quickRepair.Checked=repair.Checked;
    Tips.SetToolTip(quickRepair,"직접 바꾼 애드온 파일을 유지하려면 체크를 해제하세요. 교체 전 원본을 백업합니다.");
    pairTip=L(host,"",260,259,282,39,12,Design.Sub);
    pairTip.TextAlign=ContentAlignment.MiddleCenter;
    L(host,"자동 갱신 켜짐",566,259,91,39,14,Interior.Gold,true).TextAlign=ContentAlignment.MiddleRight;
    var again=B(host,"다시 확인","refresh",2,657,261,121,36,RefreshReleases,14);
    again.Bare=true;retryEasy=again;
  }
  void Mark(string id,bool selected){
    if(binding||!joined||Busy)return;
    if(selected)ignored.Remove(id);else ignored.Add(id);
    BindChoices();UpdateButtons();
  }
  bool CanApply(ReleaseStatus s){
    if(s==null)return false;
    string id=s.Channel.Id;
    if(id=="launcher")return s.Newer&&s.Confirmed&&(s.Available||s.Issue=="자동 교체 보류 · 다시 시도 가능");
    if(s.Channel.IsAddon&&presence.Game!=Present.Yes)return false;
    if(s.Bundled)return s.Available;
    if(s.Info==null&&s.Issue=="연결 대기"&&easy&&s.Installed==null)return true; // packaged fallback on first install
    return s.Available;
  }
  string[] SelectionIds(){
    if(states==null)return new string[0];
    return states.Where(s=>CanApply(s)&&(!ignored.Contains(s.Channel.Id)||s.Channel.Id=="ko"&&RequiredKo))
      .Select(s=>s.Channel.Id).ToArray();
  }
  void BindChoices(){
    binding=true;
    try{
      if(pairTip!=null){
        pairTip.Text=versionCheck?"봇 애드온 설치 상태 확인 중":BotPair.Guide(states);
        Tips.SetToolTip(pairTip,BotPair.Detail(E81Channel.For("chat"),states));
      }
      foreach(var c in E81Channel.All){
        var s=states==null?null:states.FirstOrDefault(x=>x.Channel==c);
        bool mandatory=RequiredKo&&c.Id=="ko";
        bool valid=CanApply(s),on=mandatory||!ignored.Contains(c.Id);
        var a=releaseChoices[c.Id];var b=compact[c.Id];
        b.Mandatory=mandatory;
        a.Enabled=valid&&!versionCheck;b.Enabled=a.Enabled&&!mandatory;
        a.Checked=b.Checked=on&&(valid||versionCheck||mandatory);
        b.State=presence.StateOf(s,versionCheck);
        b.From=s==null||s.Installed==null?"—":s.From;
        var embedded=Core.BundledVersion(c);
        b.Included=embedded==null?"—":embedded.ToString();
        b.To=versionCheck?"…":s==null||s.Target==null||!s.Available&&!s.Confirmed?"—":s.To;
        bool offline=s!=null&&s.Info!=null&&!s.Confirmed;
        b.Badge=versionCheck?"확인 중…":s==null?"확인 실패":
          c.IsAddon&&presence.Game!=Present.Yes?"게임 연결 필요":
          s.Issue!=null&&s.Issue!="연결 대기"?s.Issue:
          s.Bundled?s.Summary:offline?"보관본 "+s.To:s.Info==null?valid?"내장본 사용":"확인 실패":
          s.Deferred?"보류 · 선택 적용 필요":mandatory?"기본 설치":s.Newer&&s.Published.HasValue?ReleaseDates.LocalDay(s.Published.Value)+" 업데이트":s.Summary;
        if(b.State==Present.Failed&&!versionCheck&&s!=null&&s.Confirmed&&b.Badge=="최신")b.Badge="설치 확인 실패";
        b.Ink=b.Badge=="최신"&&b.State==Present.Yes?Design.Sub:versionCheck?Ui.Quiet:Ui.Gold;
        b.AccessibleDescription=InstallState.Text(b.State)+"   설치 "+b.From+"   받을 버전 "+b.To+
          (BotPair.Has(c)?"   내장 "+b.Included:"")+"   "+b.Badge;
        Tips.SetToolTip(b,b.AccessibleDescription+(s!=null&&s.FixCount>0?"   ·   월드 DB 수정 "+s.FixCount+"건 포함":"")+
          (BotPair.Has(c)?"\n"+BotPair.Detail(c,states):""));
        a.Invalidate();b.Invalidate();
      }
    }finally{binding=false;}
  }
  bool Waiting(string[] ids){
    if(RequiredKo||presence.Korean==Present.Failed)return true;
    if(states==null)return false;
    return states.Any(s=>ids.Contains(s.Channel.Id)&&(s.Newer||s.Missing||s.Installed==null))||
           ids.Contains("ko")&&Kanana.DefaultOn(rt)&&!presence.Ai;
  }
}
