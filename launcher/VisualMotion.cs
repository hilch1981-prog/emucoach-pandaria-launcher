using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Windows.Forms;

// Keep the normal modal loop, close checks and keyboard navigation. No blocking
// animation or sleep. The application also works when motion is disabled.
static class VisualMotion {
  [DllImport("user32.dll",EntryPoint="SystemParametersInfoW")]static extern bool Preference(uint action,uint size,out int value,uint flags);
  [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr h,int attribute,ref int value,int size);
  internal static bool Enabled {
    get{
      int value;
      return !SystemInformation.HighContrast&&!SystemInformation.TerminalServerSession&&
             Preference(0x1042,0,out value,0)&&value!=0;
    }
  }
  internal static void Caption(Form form) {
    if(SystemInformation.HighContrast)return;
    try{
      int on=1;
      if(DwmSetWindowAttribute(form.Handle,20,ref on,4)!=0)DwmSetWindowAttribute(form.Handle,19,ref on,4);
      int rgb=ColorTranslator.ToWin32(Ui.Dark);
      DwmSetWindowAttribute(form.Handle,35,ref rgb,4);
    }catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
  }
  internal static void Spinner(Graphics g,int x,int y,int size,Color c){
    g.SmoothingMode=SmoothingMode.AntiAlias;
    float a=Enabled?(float)((Stopwatch.GetTimestamp()*360.0/Stopwatch.Frequency)%360):-65;
    using(var pen=new Pen(c,2.2f){StartCap=LineCap.Round,EndCap=LineCap.Round})
      g.DrawArc(pen,x+2,y+2,size-4,size-4,a,250);
  }
}
class LauncherWindow : Form {
  Timer transition;
  bool reveal,dismissing;
  protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);if(TopLevel)VisualMotion.Caption(this);}
  protected override void OnLoad(EventArgs e){
    if(TopLevel&&ShowInTaskbar&&Opacity==1&&!DesignMode&&VisualMotion.Enabled&&WindowState!=FormWindowState.Minimized){
      reveal=true;Opacity=.82;
    }
    base.OnLoad(e);
  }
  protected override void OnShown(EventArgs e){
    if(reveal&&!IsDisposed&&!dismissing)Fade(false);
    base.OnShown(e);
  }
  // Dismiss from the dialog's own close button only. System close, owner
  // shutdown, form validation and modal DialogResult keep their native path.
  protected void Dismiss(){
    if(dismissing)return;
    if(!reveal||!Visible||Opacity!=1||!VisualMotion.Enabled){Close();return;}
    dismissing=true;Enabled=false;Fade(true);
  }
  void Fade(bool exit){
    StopTransition();
    var w=Stopwatch.StartNew();
    transition=new Timer{Interval=15};
    transition.Tick+=(s,e)=>{
      if(IsDisposed||Disposing||!Visible){StopTransition();return;}
      double t=Math.Min(1.0,w.Elapsed.TotalMilliseconds/(exit?68:112));
      Opacity=exit?1-.48*t*t:1-.18*(1-t)*(1-t);
      if(t<1)return;
      StopTransition();
      if(exit){Close();if(!IsDisposed&&Visible){Opacity=1;Enabled=true;dismissing=false;}}
    };
    transition.Start();
  }
  void StopTransition(){if(transition!=null){transition.Stop();transition.Dispose();transition=null;}}
  protected override void Dispose(bool disposing){if(disposing)StopTransition();base.Dispose(disposing);}
}
