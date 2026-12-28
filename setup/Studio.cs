using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Diagnostics;
using System.Reflection;
using System.Collections.Generic;
using System.Threading.Tasks;

static class Design {
  internal static readonly Color Canvas=Color.FromArgb(15,23,25),Nav=Color.FromArgb(14,23,26),
    Bar=Color.FromArgb(19,31,33),Card=Color.FromArgb(24,37,39),Shade=Color.FromArgb(33,50,53),
    Line=Color.FromArgb(52,69,69),Sub=Color.FromArgb(190,203,201),Clear=Color.FromArgb(232,237,233);
  internal static Color Mix(Color a,Color b,float weight) {
    float t=Math.Min(1f,Math.Max(0f,weight));
    return Color.FromArgb((int)(a.A+(b.A-a.A)*t),(int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));
  }
  internal static void Plaque(Graphics g,RectangleF r,bool hot){
    g.SmoothingMode=SmoothingMode.AntiAlias;
    using(var path=Pal.Round(r,20)){
      using(var fill=new SolidBrush(hot?Color.FromArgb(247,28,44,58):Color.FromArgb(230,18,28,39)))g.FillPath(fill,path);
      using(var line=new Pen(hot?Ui.Accent:Color.FromArgb(55,174,202,224)))g.DrawPath(line,path);
    }
  }
  internal static void FocusRing(Graphics g,RectangleF r,bool dark){
    g.SmoothingMode=SmoothingMode.AntiAlias;
    using(var path=Pal.Round(r,12))
    using(var line=new Pen(dark?Color.FromArgb(65,49,23):Ui.Accent,1.7f))g.DrawPath(line,path);
  }
  internal static void ButtonFace(Graphics g,int w,int h,int kind,bool enabled,float heat,bool pressed,bool focus){
    bool primary=kind==0&&enabled,nav=kind==4||kind==5,subtle=kind==3;
    float t=enabled?heat:0;
    if(nav||subtle){
      if(pressed||t>.005f){
        int alpha=pressed?44:(int)(t*(subtle?23:19));
        var box=new RectangleF(1,1,w-2,h-2);
        using(var path=Pal.Round(box,9))
        using(var brush=new SolidBrush(Color.FromArgb(alpha,Ui.Gold)))g.FillPath(brush,path);
        if(nav){
          int half=(int)(Math.Min(w*.32f,70)*(pressed?1:t));
          using(var line=new Pen(Ui.Gold,1.6f))g.DrawLine(line,w/2-half,h-2,w/2+half,h-2);
        }
      }
      if(focus&&enabled)FocusRing(g,new RectangleF(2,2,w-5,h-5),false);
      return;
    }
    var r=new RectangleF(1,pressed?2:1,w-2.5f,h-(pressed?4:3));
    Color bg=primary?Mix(Color.FromArgb(238,188,107),Color.FromArgb(251,214,149),t):
      !enabled?Color.FromArgb(29,41,41):Mix(kind==1?Color.FromArgb(38,60,60):Color.FromArgb(34,50,51),Color.FromArgb(51,74,72),t);
    if(pressed)bg=Mix(bg,Color.Black,.15f);
    using(var path=Pal.Round(r,h>=50?11:9)){
      if(primary){
        using(var fill=new LinearGradientBrush(r,Mix(bg,Color.White,.17f),Mix(bg,Color.FromArgb(181,115,45),.25f),90f))g.FillPath(fill,path);
        using(var edge=new Pen(Mix(bg,Color.White,.34f)))g.DrawPath(edge,path);
        using(var shine=new Pen(Color.FromArgb(125,255,246,199)))g.DrawLine(shine,r.Left+6,r.Top+1,r.Right-6,r.Top+1);
      }else{
        using(var brush=new SolidBrush(bg))g.FillPath(brush,path);
        if(enabled&&kind==1)using(var edge=new Pen(Mix(Color.FromArgb(77,104,99),Ui.Gold,t)))g.DrawPath(edge,path);
      }
    }
    if(focus&&enabled)FocusRing(g,new RectangleF(4,4,w-9,h-10),primary);
  }
  // One compact header shared by the installation, settings and update views.
  // Decode the full artwork once, not on every hover or expose event.
  static Bitmap panorama;
  internal static Bitmap Banner{
    get{
      if(panorama!=null)return panorama;
      var result=new Bitmap(844,103);
      using(var g=Graphics.FromImage(result)){
        g.Clear(Canvas);
        {
          var picture=HallArt.Hall;
          g.InterpolationMode=InterpolationMode.HighQualityBicubic;
          g.DrawImage(picture,new RectangleF(225,-61,620,349));
        }
        var r=new Rectangle(-1,-1,846,105);
        using(var b=new LinearGradientBrush(r,Color.FromArgb(0,Canvas),Canvas,90f))g.FillRectangle(b,r);
        using(var b=new LinearGradientBrush(r,Canvas,Color.FromArgb(0,Canvas),0f)){
          b.InterpolationColors=new ColorBlend{Positions=new[]{0f,.48f,.73f,.82f,1f},
            Colors=new[]{Canvas,Canvas,Color.FromArgb(75,Canvas),Color.FromArgb(138,Canvas),Color.FromArgb(216,Canvas)}};
          g.FillRectangle(b,r);
        }
        using(var b=new LinearGradientBrush(new Rectangle(-1,43,846,42),Color.FromArgb(0,Canvas),Canvas,90f))
          g.FillRectangle(b,0,44,844,40);
        using(var b=new SolidBrush(Canvas))g.FillRectangle(b,0,84,844,19);
      }
      panorama=result;return result;
    }
  }
  internal static void Shape(Graphics g,RectangleF r,Color bg,Color border,float radius=14) {
    g.SmoothingMode=SmoothingMode.AntiAlias;
    using(var outline=Pal.Round(r,radius))using(var brush=new SolidBrush(bg))using(var pen=new Pen(border)){
      g.FillPath(brush,outline);g.DrawPath(pen,outline);
    }
  }
  internal static void Border(Graphics g,int w,int h,Color bg,Color edge) {Shape(g,new RectangleF(.5f,.5f,w-2,h-2),bg,edge);}
}
class Choice : CheckBox {
  internal string Detail;
  internal bool Toggle=true;
  bool hot;
  internal Choice(string heading,string desc,bool on){
    Cursor=Cursors.Hand;Appearance=Appearance.Button;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;
    AutoSize=false;Text=heading;Detail=desc;Checked=on;AccessibleDescription=desc;BackColor=Design.Canvas;
    SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
    CheckedChanged+=(s,e)=>Invalidate();
  }
  protected override void OnMouseEnter(EventArgs e){hot=true;Invalidate();base.OnMouseEnter(e);}
  protected override void OnMouseLeave(EventArgs e){hot=false;Invalidate();base.OnMouseLeave(e);}
  protected override void OnPaint(PaintEventArgs e) {
    Graphics g=e.Graphics;
    g.Clear(BackColor);
    g.Clear(Enabled&&(hot||Focused)?Design.Shade:Parent==null?Design.Card:Parent.BackColor);
    if(Focused&&ShowFocusCues)Design.FocusRing(g,new RectangleF(1,1,Width-3,Height-3),false);
    int h=Height/2, y=Detail==""?h-15:8;
    Ui.T(g,Text,16,y,Width-73,28,16,Enabled?Ui.White:Ui.Quiet,true);
    if(Detail!="")Ui.T(g,Detail,16,y+27,Width-31,24,13,Design.Sub);
    if(Toggle){
      int x=Width-52,j=Detail==""?h-10:14;
      var track=Checked?Ui.Teal:Color.FromArgb(83,98,115);
      Design.Shape(g,new RectangleF(x,j,34,18),track,track,18);
      using(var b=new SolidBrush(Checked?Design.Canvas:Ui.White))g.FillEllipse(b,x+(Checked?19:3),j+3,12,12);
    }else Ui.Glyph(g,"ok",Width-38,12,20,Ui.Teal);
  }
}
partial class Studio : LauncherWindow {
  internal readonly ToolTip Tips=new ToolTip{InitialDelay=350,ReshowDelay=100,AutoPopDelay=14000};
  protected bool Busy;
  protected WorkReport Worker;
  protected Label MessageLine;
  protected ProgressBar Meter;
  protected ActivityView Activity;
  protected Btn CloseButton;
  protected readonly List<string> Messages=new List<string>();
  internal Studio(string name,int w,int h){
    Text=name;ClientSize=new Size(w,h);FormBorderStyle=FormBorderStyle.FixedSingle;
    AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.CenterParent;MaximizeBox=false;
    BackColor=Design.Canvas;ForeColor=Design.Clear;Font=Ui.F(15);DoubleBuffered=true;KeyPreview=true;
    try{Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);}catch{}
    KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape){e.Handled=true;e.SuppressKeyPress=true;if(!Busy)Close();}};
    FormClosing+=(s,e)=>{if(Busy && e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Status("진행 중인 작업이 끝날 때까지 기다리세요.",-1);}};
    Disposed+=(s,e)=>Tips.Dispose();
  }
  protected T Put<T>(Control p,T control,int x,int y,int w,int h) where T:Control {
    control.Bounds=new Rectangle(x,y,w,h);p.Controls.Add(control);return control;
  }
  protected Label L(Control p,string text,int x,int y,int w,int h,int fs,Color color,bool bold=false) {
    return Put(p,new Label{Text=text,Font=Ui.F(fs,bold),ForeColor=color,BackColor=p.BackColor,TextAlign=ContentAlignment.MiddleLeft,
      UseMnemonic=false,AutoSize=false,AutoEllipsis=true},x,y,w,h);
  }
  protected Btn B(Control p,string text,string glyph,int kind,int x,int y,int width,int height,Action act,int fs=15) {
    var button=new Btn(text,glyph,kind,new Rectangle(x,y,width,height),fs,(s,e)=>{
      try{act();}catch(Exception ex){Error(ex);}
    });
    button.BackColor=p.BackColor;button.Name="btn_"+text;button.AccessibleName=text;p.Controls.Add(button);return button;
  }
  protected Choice C(Control p,string text,string desc,bool on,int x,int y,int w,int h=70){
    return Put(p,new Choice(text,desc,on){BackColor=p.BackColor,Name="opt_"+text},x,y,w,h);
  }
  protected Panel Box(Control p,int x,int y,int w,int h,Color background) {return Put(p,new Panel{BackColor=background},x,y,w,h);}
  protected Label PathLabel(Control p,string path,string empty,int x,int y,int w,int h) {
    var l=L(p,"",x,y,w,h,14,Ui.White);
    SetPath(l,path,empty);return l;
  }
  protected void SetPath(Label l,string path,string empty){
    l.ForeColor=string.IsNullOrWhiteSpace(path)?Ui.Quiet:Design.Clear;
    var v=string.IsNullOrWhiteSpace(path)?empty:path;
    string show=v;
    if(v.Length>24 && TextRenderer.MeasureText(v,l.Font).Width>l.Width-3){
      int low=0,high=v.Length-4;
      while(low<high){
        int n=(low+high+1)/2;
        var candidate=v.Substring(0,3)+"…\\"+v.Substring(v.Length-n).TrimStart('\\');
        if(TextRenderer.MeasureText(candidate,l.Font).Width<l.Width-3)low=n;else high=n-1;
      }
      show=v.Substring(0,3)+"…\\"+v.Substring(v.Length-low).TrimStart('\\');
      int slash=show.IndexOf('\\',6);
      if(slash>0 && slash<20 && show.Length-slash>22)show=v.Substring(0,3)+"…"+show.Substring(slash);
    }
    l.Text=show;l.AccessibleDescription=v;Tips.SetToolTip(l,v);
  }
  protected Button Link(Control p,string title,int x,int y,int width,Action click) {
    var btn=Put(p,new Button{Text=title,FlatStyle=FlatStyle.Flat,ForeColor=Ui.Gold,BackColor=p.BackColor,
      Font=Ui.F(14,true),Cursor=Cursors.Hand,UseMnemonic=false},x,y,width,32);
    btn.FlatAppearance.BorderSize=0;btn.FlatAppearance.MouseOverBackColor=Design.Shade;
    btn.Click+=(s,e)=>{try{click();}catch(Exception ex){Error(ex);}};return btn;
  }
  protected static void Browse(string path) {
    if(string.IsNullOrEmpty(path))throw new FileNotFoundException("대상을 선택하세요.");
    using(var p=Process.Start(new ProcessStartInfo(path){UseShellExecute=true})){}
  }
  protected static void ViewText(string file){
    if(!File.Exists(file))throw new FileNotFoundException("아직 기록이 없습니다.");
    using(var p=Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"notepad.exe"),"\""+file+"\""){UseShellExecute=false})){}
  }
  protected string Folder(string hint,string initial) {
    using(var dialog=new FolderBrowserDialog{Description=hint,ShowNewFolderButton=true}){
      if(Directory.Exists(initial))dialog.SelectedPath=initial;
      return dialog.ShowDialog(this)==DialogResult.OK?dialog.SelectedPath:null;
    }
  }
  protected string FilePick(string title,string filter,string initial) {
    using(var d=new OpenFileDialog{Title=title,Filter=filter,CheckFileExists=true,Multiselect=false,RestoreDirectory=true}){
      if(File.Exists(initial))initial=Path.GetDirectoryName(initial);
      if(Directory.Exists(initial))d.InitialDirectory=initial;
      return d.ShowDialog(this)==DialogResult.OK?d.FileName:null;
    }
  }
  protected bool Confirm(string s) {
    return MessageBox.Show(this,s,"판다리아  ·  적용 전 확인",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
  }
  protected void Info(string s) {MessageBox.Show(this,s,"판다리아  ·  안내",MessageBoxButtons.OK,MessageBoxIcon.Information);}
  protected void Error(Exception ex) {
    var text=ex is OperationCanceledException?"작업을 취소했습니다.":ex.Message;
    if(MessageLine!=null){Status(ex is OperationCanceledException?text:"작업 중단  ·  "+text.Split('\n')[0],0);MessageLine.ForeColor=Ui.Red;}
    if(!(ex is OperationCanceledException))MessageBox.Show(this,text,"판다리아  ·  확인이 필요합니다",MessageBoxButtons.OK,MessageBoxIcon.Warning);
  }
  protected void Footer(int x,int y,int w) {
    MessageLine=L(this,"",x,y,w,28,14,Design.Sub);
    Meter=Put(this,new ProgressBar{Visible=false,Style=ProgressBarStyle.Continuous,Minimum=0,Maximum=100},x,y+31,w,5);
  }
  protected void Status(string text,int percent=0) {
    if(IsDisposed||Disposing)return;
    if(InvokeRequired){if(IsHandleCreated)BeginInvoke(new Action(()=>Status(text,percent)));return;}
    MessageLine.Text=text;MessageLine.ForeColor=percent==100?Ui.Teal:percent<0?Ui.Gold:Design.Sub;
    if(Activity!=null && Busy && Activity.Visible)Activity.UpdateStep(text,percent);
    if(Meter!=null) {
      Meter.Visible=Busy;
      Meter.Style=percent<0?ProgressBarStyle.Marquee:ProgressBarStyle.Continuous;
      if(percent>=0)Meter.Value=Math.Max(0,Math.Min(100,percent));
    }
  }
  protected void BeginWork(WorkReport w,bool canCancel) {
    Worker=w;Busy=true;Meter.Visible=true;w.Progress=Status;
    CloseButton.Enabled=canCancel;CloseButton.Text=canCancel?"취소":"대기";
  }
  protected void NoCancel() {CloseButton.Enabled=false;CloseButton.Text="대기";}
  protected void EndWork(){
    Busy=false;Worker=null;Meter.Visible=false;CloseButton.Enabled=true;CloseButton.Text="닫기";
  }
  protected void StopOrClose(){
    if(!Busy){Dismiss();return;}
    if(Worker!=null){Worker.Cancel=true;CloseButton.Enabled=false;Status("안전하게 중단하는 중입니다.",-1);}
  }
  protected string PickList(string[] list,string caption){
    if(list.Length==0){Info("대상을 찾지 못했습니다. 압축을 푼 상위 폴더나 실행 파일을 직접 선택하세요.");return null;}
    if(list.Length==1)return list[0];
    using(var dlg=new Studio(caption,870,390)){
      dlg.L(dlg,caption,26,18,804,32,21,Ui.White,true);
      dlg.L(dlg,"여러 설치 위치를 찾았습니다. 사용할 폴더를 하나 선택하세요.",26,56,804,25,15,Ui.Quiet);
      var options=dlg.Put(dlg,new ListBox{BackColor=Design.Card,ForeColor=Ui.White,HorizontalScrollbar=true,IntegralHeight=false,BorderStyle=BorderStyle.None,
        Font=Ui.F(15)},28,94,814,205);
      options.Items.AddRange(list);options.SelectedIndex=0;
      var yes=dlg.B(dlg,"선택","ok",0,700,319,140,45,()=>dlg.DialogResult=DialogResult.OK);
      dlg.B(dlg,"취소","stop",3,566,319,122,45,()=>dlg.DialogResult=DialogResult.Cancel);
      dlg.AcceptButton=yes;options.DoubleClick+=(s,e)=>dlg.DialogResult=DialogResult.OK;
      return dlg.ShowDialog(this)==DialogResult.OK?options.SelectedItem as string:null;
    }
  }
}
