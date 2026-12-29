using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// Keep CheckBox semantics for screen readers, keyboard activation and tab order.
// A drag previews the target. Losing capture or leaving vertically cancels it.
sealed class WorldSwitch:CheckBox {
  internal string Detail="";
  bool hover,tracking,drag,redirect,handled;
  int startX;
  float thumb;
  internal WorldSwitch(string label) {
    Text=label;AutoCheck=false;AutoSize=false;Appearance=Appearance.Button;
    FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;
    Cursor=Cursors.Hand;AccessibleRole=AccessibleRole.CheckButton;
    TabStop=true;SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);
  }
  internal bool Known=true;
  int Track{get{return Width-58;}}
  protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
  protected override void OnMouseLeave(EventArgs e){hover=false;Invalidate();base.OnMouseLeave(e);}
  protected override void OnMouseDown(MouseEventArgs e){
    base.OnMouseDown(e);if(e.Button!=MouseButtons.Left||!Enabled||!Known)return;
    Focus();tracking=true;handled=drag=false;thumb=Checked?1f:0f;startX=e.X;Capture=true;Invalidate();
  }
  protected override void OnMouseMove(MouseEventArgs e){
    if(tracking&&Capture){
      if(Math.Abs(e.X-startX)>=4)drag=true;
      if(drag){thumb=Math.Min(1f,Math.Max(0f,(Checked?1f:0f)+(e.X-startX)/22f));Invalidate();}
    }
    base.OnMouseMove(e);
  }
  protected override void OnMouseUp(MouseEventArgs e){
    bool active=tracking&&e.Button==MouseButtons.Left&&Enabled&&Known;
    bool apply=active&&e.Y>=0&&e.Y<Height&&(drag||ClientRectangle.Contains(e.Location));
    bool next=drag?thumb>=.5f:!Checked;
    tracking=drag=false;redirect=true;
    try{
      if(apply&&Checked!=next)Checked=next;
      base.OnMouseUp(e);
    }finally{redirect=false;handled=false;Invalidate();}
  }
  protected override void OnMouseCaptureChanged(EventArgs e){
    if(!Capture&&tracking){tracking=drag=false;handled=true;Invalidate();}
    base.OnMouseCaptureChanged(e);
  }
  protected override void OnClick(EventArgs e){
    if(!Known||!Enabled||handled&&!redirect)return;
    if(!redirect&&!tracking)Checked=!Checked;
    base.OnClick(e);
  }
  protected override bool IsInputKey(Keys key){
    var k=key&Keys.KeyCode;
    return k==Keys.Left||k==Keys.Right||k==Keys.Enter||base.IsInputKey(key);
  }
  protected override void OnKeyDown(KeyEventArgs e){
    if(Enabled&&Known&&!tracking&&(e.KeyCode==Keys.Left||e.KeyCode==Keys.Right||e.KeyCode==Keys.Enter||e.KeyCode==Keys.Space)){
      e.Handled=e.SuppressKeyPress=true;
      Checked=e.KeyCode==Keys.Right||e.KeyCode!=Keys.Left&&!Checked;
    }else base.OnKeyDown(e);
  }
  protected override void OnGotFocus(EventArgs e){Invalidate();base.OnGotFocus(e);}
  protected override void OnLostFocus(EventArgs e){tracking=drag=handled=false;Invalidate();base.OnLostFocus(e);}
  protected override void OnCheckedChanged(EventArgs e){base.OnCheckedChanged(e);Invalidate();}
  protected override void OnPaint(PaintEventArgs e){
    var g=e.Graphics;Interior.Below(g,this);g.SmoothingMode=SmoothingMode.AntiAlias;
    bool on=drag?thumb>=.5f:Checked;
    Color ink=!Enabled||!Known?Ui.Quiet:on?Interior.On:Interior.Off;
    int y=Height/2;
    if(hover||Focused)Design.Shape(g,new RectangleF(1,1,Width-3,Height-3),Design.Shade,Focused?Ui.Accent:Design.Line,10);
    if(Text.Length>0){
      Ui.T(g,Text,13,Detail==""?y-13:2,Width-144,26,15,Ui.White,true);
      if(Detail!="")Ui.T(g,Detail,13,25,Width-142,24,13,Design.Sub);
    }
    Ui.T(g,!Known?"미확인":on?"활성":"비활성",Track-65,y-13,56,26,14,ink,true,TextFormatFlags.Right);
    Design.Shape(g,new RectangleF(Track,y-11,44,22),Color.FromArgb(72,ink),Color.FromArgb(192,ink),22);
    float at=drag?thumb:Checked?1:0;
    using(var b=new SolidBrush(ink))g.FillEllipse(b,Track+4+22*at,y-7,14,14);
    if(Focused&&ShowFocusCues)Design.FocusRing(g,new RectangleF(1,1,Width-3,Height-3),false);
  }
}
sealed class SettingsGrid:DataGridView{
  protected override void OnHandleCreated(EventArgs e){
    base.OnHandleCreated(e);
    // Prepare the native scrollbar before a virtual grid gets its first rows.
    // Creating its handle lazily during the first scroll/paint can stall a redraw.
    foreach(Control c in Controls)
      if(c is VScrollBar&&!c.IsDisposed&&!c.IsHandleCreated&&c.Handle!=IntPtr.Zero)c.Invalidate();
  }
  internal SettingsGrid(){
    DoubleBuffered=true;VirtualMode=true;AutoGenerateColumns=false;
    ReadOnly=true;AllowUserToAddRows=false;AllowUserToDeleteRows=false;
    AllowUserToResizeColumns=false;AllowUserToResizeRows=false;
    RowHeadersVisible=false;MultiSelect=false;SelectionMode=DataGridViewSelectionMode.FullRowSelect;
    ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
    BackgroundColor=Design.Card;BorderStyle=BorderStyle.None;EnableHeadersVisualStyles=false;
    ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.None;
    CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal;GridColor=Design.Line;
    Font=Ui.F(13.5f);RowTemplate.Height=28;ColumnHeadersHeight=28;
    ScrollBars=ScrollBars.Vertical;ClipboardCopyMode=DataGridViewClipboardCopyMode.Disable;
    ColumnHeadersDefaultCellStyle=new DataGridViewCellStyle{BackColor=Design.Shade,ForeColor=Design.Sub,Font=Ui.F(13,true),Padding=new Padding(4,0,0,0)};
    DefaultCellStyle=new DataGridViewCellStyle{Padding=new Padding(4,0,0,0),BackColor=Design.Card,ForeColor=Ui.White,
      SelectionBackColor=Color.FromArgb(65,61,48),SelectionForeColor=Ui.White};
    var widths=new[]{48,270,96,96,94,153};
    string[] headers={"행","항목","저장값","편집값","8.1 원본","적용 방식"};
    for(int i=0;i<headers.Length;i++)Columns.Add(new DataGridViewTextBoxColumn{HeaderText=headers[i],Name="field"+i,
       SortMode=DataGridViewColumnSortMode.Programmatic,Width=widths[i],ReadOnly=true});
    RowPostPaint+=(s,e)=>{
      if((e.State&DataGridViewElementStates.Selected)==0)return;
      using(var line=new Pen(Interior.Gold))e.Graphics.DrawRectangle(line,0,e.RowBounds.Top,Math.Max(1,Width-2),e.RowBounds.Height-1);
    };
    foreach(Control c in Controls)if(c is VScrollBar)new TableScroll((VScrollBar)c);
    CellMouseEnter+=(s,e)=>Cursor=e.RowIndex<0&&e.ColumnIndex>=0?Cursors.Hand:Cursors.Default;
    AccessibleName="월드 설정 목록. 행을 선택하고 아래에서 편집하세요.";
  }
}
