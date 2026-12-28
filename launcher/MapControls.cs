using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

class VList : Control {
  public List<Row> Rows=new List<Row>();
  int top,hot=-1,key=-1,grab;
  internal int H=30;
  internal bool Overview;
  bool drag;
  public event Action<Row> Pick;
  public VList(){
    SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|
      ControlStyles.ResizeRedraw|ControlStyles.Selectable,true);
    TabStop=true;AccessibleRole=AccessibleRole.List;BackColor=Interior.Deep;
  }
  int Max{get{return Math.Max(0,Rows.Count*H-Height);}}
  int Thumb{get{return Math.Min(Height,Math.Max(28,Height*Height/Math.Max(1,Rows.Count*H)));}}
  int Bar{get{return (Height-Thumb)*top/Math.Max(1,Max);}}
  bool Item(int i){return i>=0&&i<Rows.Count&&!Rows[i].Head&&Rows[i].Tag!=null;}
  public void SetRows(List<Row> rows,bool reset){
    var selected=!reset&&Item(key)?Rows[key]:null;
    Rows=rows;
    if(reset){top=0;hot=-1;}
    key=selected==null?-1:rows.FindIndex(r=>Object.Equals(r.Tag,selected.Tag)||selected.Tag is int[]&&r.A==selected.A&&r.Tag is int[]);
    top=Math.Min(top,Max);Invalidate();
  }
  protected override void OnResize(EventArgs e){base.OnResize(e);if(Rows!=null)top=Math.Min(top,Max);}
  protected override void OnMouseWheel(MouseEventArgs e){
    top=Math.Max(0,Math.Min(Max,top-e.Delta*H*3/120));hot=-1;Invalidate();
  }
  protected override void OnMouseMove(MouseEventArgs e){
    if(drag){Scroll(e.Y);return;}
    int i=(e.Y+top)/H;
    if(i!=hot){hot=i;Invalidate();}
    Cursor=Item(i)||e.X>Width-12&&Max>0?Cursors.Hand:Cursors.Default;
  }
  protected override void OnMouseLeave(EventArgs e){hot=-1;Invalidate();base.OnMouseLeave(e);}
  void Scroll(int y){
    top=Math.Max(0,Math.Min(Max,(int)((y-grab)*(double)Max/Math.Max(1,Height-Thumb))));Invalidate();
  }
  protected override void OnMouseDown(MouseEventArgs e){
    if(e.Button!=MouseButtons.Left)return;
    Focus();
    if(e.X>Width-12&&Max>0){
      drag=true;Capture=true;
      grab=e.Y>=Bar&&e.Y<Bar+Thumb?e.Y-Bar:Thumb/2;Scroll(e.Y);return;
    }
    int i=(e.Y+top)/H;
    if(Item(i)&&Pick!=null){key=i;Invalidate();Pick(Rows[i]);}
  }
  protected override void OnMouseUp(MouseEventArgs e){drag=false;Capture=false;}
  protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)drag=false;base.OnMouseCaptureChanged(e);}
  protected override void OnLostFocus(EventArgs e){Invalidate();base.OnLostFocus(e);}
  protected override void OnGotFocus(EventArgs e){Invalidate();base.OnGotFocus(e);}
  protected override bool IsInputKey(Keys k){
    return k==Keys.Down||k==Keys.Up||k==Keys.Home||k==Keys.End||k==Keys.PageDown||k==Keys.PageUp||base.IsInputKey(k);
  }
  protected override void OnKeyDown(KeyEventArgs e){
    var k=e.KeyCode;
    if(k==Keys.Space||k==Keys.Enter){
      if(Item(key)&&Pick!=null)Pick(Rows[key]);
    }else if(k==Keys.Up||k==Keys.Down||k==Keys.Home||k==Keys.End||k==Keys.PageUp||k==Keys.PageDown){
      int d=k==Keys.End||k==Keys.Up||k==Keys.PageUp?-1:1;
      int step=k==Keys.PageDown||k==Keys.PageUp?Math.Max(1,Height/H-1):1;
      int i=k==Keys.Home?0:k==Keys.End?Rows.Count-1:key<0?top/H:key+step*d;
      i=Math.Min(Rows.Count-1,Math.Max(0,i));
      while(i>=0&&i<Rows.Count&&Rows[i].Head)i+=d;
      if(Item(i)){
        key=i;top=Math.Max(0,Math.Min(Max,Math.Max((i+1)*H-Height,Math.Min(top,i*H))));
        AccessibleDescription=Rows[i].A+"  "+Rows[i].B+"  "+Rows[i].Detail;Invalidate();
      }
    }else{base.OnKeyDown(e);return;}
    e.SuppressKeyPress=e.Handled=true;
  }
  protected override void OnPaint(PaintEventArgs e){
    var g=e.Graphics;
    var window=FindForm() as MapWin;
    if(Overview&&window!=null)window.UnderRows(g,Bounds);else g.Clear(BackColor);
    g.SmoothingMode=SmoothingMode.AntiAlias;
    using(var f=Ui.F(Overview?15:14,true))
    for(int i=top/H;i<Rows.Count&&i*H-top<Height;i++){
      var r=Rows[i];int y=i*H-top;
      int right=Width-(Max>0?19:10);
      bool active=r.Sel||i==hot&&!r.Head||i==key&&Focused&&ShowFocusCues;
      if(active)Design.Shape(g,new RectangleF(.6f,y+1.5f,right+6,H-3.5f),Color.FromArgb(r.Sel?43:24,Interior.Gold),
        i==key&&Focused&&ShowFocusCues?Interior.Gold:Color.Transparent,9);
      int x=7;
      if(!r.Head){
        using(var b=new SolidBrush(Overview?Interior.Gold:r.Dot))g.FillEllipse(b,7,y+(r.Detail==null?H/2:15)-4,8,8);
        x=23;
      }
      int bw=Math.Min(Width-75,TextRenderer.MeasureText(g,r.B??"",f,Size.Empty,TextFormatFlags.NoPadding).Width+6);
      int line=r.Detail==null?H:29;
      Ui.T(g,r.A,x,y,right-bw-x-6,line,Overview?15.5f:14.5f,r.Head?Interior.Gold:Interior.Ivory,true);
      Ui.T(g,r.B,right-bw,y,bw,line,Overview?15:14,r.Detail!=null?r.Dot:r.Head?Interior.Gold:Interior.Light,
        r.Detail!=null,TextFormatFlags.Right);
      if(r.Detail!=null)Ui.T(g,r.Detail,x,y+25,right-x,H-27,13,Interior.Light);
      Ui.Rule(g,2,y+H-1,right+4,y+H-1,Color.FromArgb(56,151,168,170));
    }
    if(Max>0){
      using(var b=new SolidBrush(drag?Interior.Gold:Color.FromArgb(112,142,157,162)))
      using(var path=Pal.Round(new RectangleF(Width-7,Bar,4,Thumb),4))g.FillPath(b,path);
    }
    if(Focused&&ShowFocusCues&&!Item(key))Design.FocusRing(g,new RectangleF(1,1,Width-3,Height-3),false);
  }
}

class Chip : Control {
  bool on;
  public bool On{
    get{return on;}
    set{if(on==value)return;on=value;AccessibleDescription=value?"선택됨":"해제됨";Invalidate();}
  }
  public Color Mark=Color.Empty;
  bool hot,down;
  public Chip(string title,Rectangle rect,EventHandler click){
    Text=title;AccessibleName=title;AccessibleRole=AccessibleRole.CheckButton;
    Bounds=rect;Font=Ui.F(14,true);Cursor=Cursors.Hand;Click+=click;
    SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|
      ControlStyles.Selectable|ControlStyles.ResizeRedraw,true);
    BackColor=Interior.Deep;TabStop=true;
  }
  protected override void OnMouseEnter(EventArgs e){hot=true;Invalidate();base.OnMouseEnter(e);}
  protected override void OnMouseLeave(EventArgs e){hot=down=false;Invalidate();base.OnMouseLeave(e);}
  protected override void OnMouseDown(MouseEventArgs e){down=e.Button==MouseButtons.Left;Invalidate();base.OnMouseDown(e);}
  protected override void OnMouseUp(MouseEventArgs e){down=false;Invalidate();base.OnMouseUp(e);}
  protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)down=false;Invalidate();base.OnMouseCaptureChanged(e);}
  protected override void OnTextChanged(EventArgs e){Invalidate();base.OnTextChanged(e);}
  protected override void OnGotFocus(EventArgs e){Invalidate();base.OnGotFocus(e);}
  protected override void OnLostFocus(EventArgs e){down=false;Invalidate();base.OnLostFocus(e);}
  protected override void OnKeyDown(KeyEventArgs e){
    if(e.KeyCode==Keys.Enter||e.KeyCode==Keys.Space){down=e.Handled=e.SuppressKeyPress=true;Invalidate();}
    else base.OnKeyDown(e);
  }
  protected override void OnKeyUp(KeyEventArgs e){
    if(down&&(e.KeyCode==Keys.Enter||e.KeyCode==Keys.Space)){down=false;Invalidate();OnClick(EventArgs.Empty);e.Handled=true;}
    else base.OnKeyUp(e);
  }
  protected override void OnPaint(PaintEventArgs e){
    var g=e.Graphics;
    g.Clear(BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
    int y=down?1:0;
    bool filter=!Mark.IsEmpty,gold=On&&!filter;
    var face=new RectangleF(1.5f,1.5f+y,Width-3.5f,Height-3.5f-y);
    if(gold){
      using(var path=Pal.Round(face,11))
      using(var brush=new LinearGradientBrush(face,Color.FromArgb(175,145,93),Color.FromArgb(242,217,165),21f))
      using(var edge=new Pen(Interior.Gold,1.15f)){
        brush.InterpolationColors=new ColorBlend{Positions=new[]{0f,.55f,1f},Colors=new[]{
          Color.FromArgb(182,152,102),hot?Color.FromArgb(255,232,186):Color.FromArgb(235,210,160),Color.FromArgb(184,154,103)}};
        g.FillPath(brush,path);g.DrawPath(edge,path);
        if(down)using(var shade=new SolidBrush(Color.FromArgb(50,71,50,22)))g.FillPath(shade,path);
      }
    }else{
      Color color=filter?Mark:Interior.Gold;
      var bottom=filter?Color.FromArgb(On?hot?68:38:hot?20:4,color):hot?Color.FromArgb(54,65,66):Color.FromArgb(32,45,50);
      Design.Shape(g,face,down?Color.FromArgb(96,color):bottom,hot?color:filter&&On?Color.FromArgb(132,Mark):Interior.Edge,filter?Height-5:11);
    }
    int left=0;
    if(filter){
      left=15;
      if(On)using(var dot=new SolidBrush(Mark))g.FillEllipse(dot,10,Height/2-3.5f+y,7,7);
      else using(var edge=new Pen(Interior.Soft))g.DrawEllipse(edge,10,Height/2-3.5f+y,7,7);
    }
    Ui.T(g,Text,left,y,Width-left,Height,filter?14:14.5f,gold?Color.FromArgb(37,29,16):filter?On?Design.Mix(Mark,Color.White,.28f):Interior.Soft:
      hot?Interior.Gold:Interior.Ivory,true,TextFormatFlags.HorizontalCenter);
    if(Focused&&ShowFocusCues)Design.FocusRing(g,new RectangleF(4,4,Width-9,Height-9),gold);
  }
}
