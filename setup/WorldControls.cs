using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Keep native scrollbar hit testing, repeat, wheel, keyboard and screen-reader
// semantics. The grid can recreate the HWND when a filter changes its size.
sealed class TableScroll : NativeWindow {
  readonly VScrollBar bar;
  internal TableScroll(VScrollBar control){
    bar=control;
    bar.HandleCreated+=(s,e)=>{if(Handle==IntPtr.Zero)AssignHandle(bar.Handle);};
    bar.HandleDestroyed+=(s,e)=>{if(Handle!=IntPtr.Zero)ReleaseHandle();};
    bar.ValueChanged+=(s,e)=>bar.Invalidate();
    bar.MouseCaptureChanged+=(s,e)=>bar.Invalidate();
    if(bar.IsHandleCreated)AssignHandle(bar.Handle);
  }
  protected override void WndProc(ref Message m){
    base.WndProc(ref m);
    if(Handle==IntPtr.Zero||bar.IsDisposed||SystemInformation.HighContrast)return;
    if(m.Msg==15){using(var g=bar.CreateGraphics())Paint(g);}
    else if((m.Msg==0x317||m.Msg==0x318)&&m.WParam!=IntPtr.Zero)using(var g=Graphics.FromHdc(m.WParam))Paint(g);
  }
  void Paint(Graphics g){
    int end=SystemInformation.VerticalScrollBarArrowHeight,h=bar.Height-end*2,w=bar.Width;
    if(w<9||h<15)return;
    using(var brush=new SolidBrush(Design.Bar))g.FillRectangle(brush,bar.ClientRectangle);
    int count=Math.Max(1,bar.Maximum-bar.Minimum+1);
    int span=Math.Max(9,Math.Min(h,h*bar.LargeChange/count));
    int at=end+(bar.Value-bar.Minimum)*(h-span)/Math.Max(1,count-bar.LargeChange);
    Ui.Glyph(g,"up",(w-8)/2,4,8,Interior.Soft);
    Ui.Glyph(g,"down",(w-8)/2,bar.Height-12,8,Interior.Soft);
    Design.Shape(g,new RectangleF((w-7)/2,at,7,span),bar.Capture?Interior.Gold:Color.FromArgb(103,124,129),Color.Transparent,7);
  }
}

static class FieldTheme {
  [DllImport("uxtheme.dll",CharSet=CharSet.Unicode)]
  static extern int SetWindowTheme(IntPtr handle,string app,string id);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]
  static extern IntPtr SendMessage(IntPtr handle,int code,IntPtr option,string text);
  internal static void Hint(TextBox box,string text){
    box.HandleCreated+=(s,e)=>SendMessage(box.Handle,0x1501,new IntPtr(1),text);
  }
  internal static void Scroll(Control c){
    if(SystemInformation.HighContrast)return;
    try{SetWindowTheme(c.Handle,"DarkMode_Explorer",null);}
    catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
  }
}

// Keep the native list, input methods, narration and keyboard interaction.
// Only the closed face and list rows are styled.
sealed class FieldCombo:ComboBox {
  internal bool Warm;
  bool over;
  protected override void OnMouseEnter(EventArgs e){over=true;Invalidate();base.OnMouseEnter(e);}
  protected override void OnMouseLeave(EventArgs e){over=false;Invalidate();base.OnMouseLeave(e);}
  protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
  protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
  protected override void OnSelectedIndexChanged(EventArgs e){base.OnSelectedIndexChanged(e);Invalidate();}
  protected override void WndProc(ref Message m){
    base.WndProc(ref m);
    if(!IsHandleCreated||IsDisposed||SystemInformation.HighContrast)return;
    if(m.Msg==0xf){
      using(var g=CreateGraphics())Face(g);
    }else if((m.Msg==0x317||m.Msg==0x318)&&m.WParam!=IntPtr.Zero){
      using(var g=Graphics.FromHdc(m.WParam))Face(g);
    }
  }
  void Face(Graphics g){
    var ink=Warm&&Enabled?Interior.Gold:Enabled?Ui.White:Ui.Quiet;
    var outline=over||Focused||DroppedDown?Interior.Gold:Warm&&Enabled?Color.FromArgb(168,139,92):Color.FromArgb(74,98,104);
    var bg=Warm&&Enabled?Color.FromArgb(74,63,45):Design.Shade;
    using(var brush=new SolidBrush(bg))g.FillRectangle(brush,ClientRectangle);
    using(var p=new Pen(outline,Focused?2:1))g.DrawRectangle(p,0,0,Width-1,Height-1);
    Ui.T(g,Text,9,0,Width-35,Height,14,ink,true);
    int x=Width-16,y=Height/2;
    using(var b=new SolidBrush(ink))g.FillPolygon(b,new[]{new Point(x-5,y-2),new Point(x+5,y-2),new Point(x,y+4)});
  }
}
