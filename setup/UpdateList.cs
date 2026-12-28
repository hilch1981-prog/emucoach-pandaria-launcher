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
  internal string From="—",To="—",Badge="확인 중…";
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
    g.Clear(down&&Enabled?Design.Mix(Design.Shade,Ui.Gold,.1f):hot&&Enabled||Focused&&ShowFocusCues?Design.Shade:Design.Bar);
    Ui.Rule(g,14,Height-1,Width-14,Height-1,Color.FromArgb(36,51,51));
    if(Mandatory)Ui.T(g,"필수",7,0,58,Height,14,Ui.Gold,true,TextFormatFlags.HorizontalCenter);
    else{
      var outline=Checked&&Enabled?Ui.Gold:Enabled?Ui.Quiet:Design.Line;
      Design.Shape(g,new RectangleF(25,13,18,18),Checked&&Enabled?Ui.Gold:Design.Canvas,outline,6);
      if(Checked){
        using(var p=new Pen(Enabled?Ui.Dark:Ui.Quiet,1.9f))
          g.DrawLines(p,new[]{new Point(29,22),new Point(33,26),new Point(40,18)});
      }
    }
    Ui.T(g,Text,75,0,156,Height,16,Enabled||Mandatory?Ui.White:Design.Sub,true);
    var center=TextFormatFlags.HorizontalCenter;
    Ui.T(g,InstallState.Text(State),232,0,112,Height,14,InstallState.Ink(State),true,center);
    Ui.T(g,From,362,0,99,Height,14,Design.Clear,false,center);
    Ui.T(g,To,485,0,98,Height,14,Design.Clear,false,center);
    Ui.T(g,Badge,594,0,180,Height,14,Ink,true,center);
    if(Focused&&ShowFocusCues)Design.FocusRing(g,new RectangleF(2,2,Width-5,Height-5),false);
  }
}

sealed partial class Hub {
  readonly Dictionary<string,UpdateRow> compact=new Dictionary<string,UpdateRow>();
  readonly HashSet<string> ignored=new HashSet<string>();
  CheckBox quickRepair;
  Label koSummary,quickSummary;
  Btn easyStart;
  Button retryEasy;
  InstallState presence=new InstallState();
  bool binding,versionCheck=true;
  bool RequiredKo {get{return easy&&presence.Korean==Present.No;}}
  void MakeUpdates(Panel host){
    host.Paint+=(s,e)=>Ui.Glyph(e.Graphics,"world",2,14,24,Ui.Gold);
    L(host,"한글화 설치",39,4,107,43,19,Ui.White,true);
    koSummary=L(host,"확인 중…",148,5,140,42,15,Ui.Quiet,true);
    quickSummary=L(host,"",291,5,482,42,14,Design.Sub);
    quickSummary.TextAlign=ContentAlignment.MiddleRight;
    var head=Box(host,0,52,780,30,Design.Card);
    L(head,"선택",11,0,50,29,13,Ui.Quiet,true).TextAlign=ContentAlignment.MiddleCenter;
    L(head,"항목",77,0,144,29,13,Ui.Quiet,true);
    L(head,"설치 상태",232,0,112,29,13,Ui.Quiet,true).TextAlign=ContentAlignment.MiddleCenter;
    L(head,"설치 버전",362,0,99,29,13,Ui.Quiet,true).TextAlign=ContentAlignment.MiddleCenter;
    L(head,"최신 버전",485,0,98,29,13,Ui.Quiet,true).TextAlign=ContentAlignment.MiddleCenter;
    L(head,"업데이트",594,0,180,29,13,Ui.Quiet,true).TextAlign=ContentAlignment.MiddleCenter;
    for(int i=0;i<4;i++){
      var c=E81Channel.All[i];
      var control=Put(host,new UpdateRow(c),0,82+i*44,780,44);
      compact.Add(c.Id,control);
      control.CheckedChanged+=(s,e)=>Mark(c.Id,control.Checked);
    }
    quickRepair=Put(host,new CheckBox{Checked=true,Text="같은 버전의 애드온도 복구",ForeColor=Design.Clear,Font=Ui.F(14),Cursor=Cursors.Hand},6,259,254,39);
    quickRepair.CheckedChanged+=(s,e)=>repair.Checked=quickRepair.Checked;
    repair.CheckedChanged+=(s,e)=>quickRepair.Checked=repair.Checked;
    Tips.SetToolTip(quickRepair,"직접 바꾼 애드온 파일을 유지하려면 체크를 해제하세요. 교체 전 원본을 백업합니다.");
    L(host,"자동 갱신 켜짐",461,259,181,39,14,Ui.Teal,true).TextAlign=ContentAlignment.MiddleRight;
    retryEasy=Link(host,"다시 확인",662,262,110,RefreshReleases);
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
    if((id=="gm"||id=="chat")&&presence.Game!=Present.Yes)return false;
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
        b.To=versionCheck?"…":s==null||!s.Confirmed?"—":s.To;
        bool offline=s!=null&&s.Info!=null&&!s.Confirmed;
        b.Badge=versionCheck?"확인 중…":s==null?"확인 실패":
          (c.Id=="gm"||c.Id=="chat")&&presence.Game!=Present.Yes?"게임 연결 필요":
          s.Issue!=null&&s.Issue!="연결 대기"?s.Issue:
          offline?"보관본 "+s.To:s.Info==null?valid?"내장본 사용":"확인 실패":
          mandatory?"기본 설치":s.Newer&&s.Published.HasValue?ReleaseDates.LocalDay(s.Published.Value)+" 업데이트":s.Summary;
        if(b.State==Present.Failed&&!versionCheck&&s!=null&&s.Confirmed&&b.Badge=="최신")b.Badge="설치 확인 실패";
        b.Ink=b.Badge=="최신"&&b.State==Present.Yes?Design.Sub:versionCheck?Ui.Quiet:Ui.Gold;
        b.AccessibleDescription=InstallState.Text(b.State)+"   설치 "+b.From+"   최신 "+b.To+"   "+b.Badge;
        Tips.SetToolTip(b,b.AccessibleDescription+(s!=null&&s.FixCount>0?"   ·   월드 DB 수정 "+s.FixCount+"건 포함":""));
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
