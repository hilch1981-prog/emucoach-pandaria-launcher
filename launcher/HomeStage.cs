using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Text;
using System.Windows.Forms;

// Decode original resources once, while the service paths are being read.
// No handles, controls or GDI objects are shared with the UI until completion.
static class HallArt {
  static System.Threading.Tasks.Task<Bitmap> hall,raid;
  static readonly System.Threading.Tasks.Task<Bitmap> brand=System.Threading.Tasks.Task.Run(()=>Read("brand-ko.png",460));
  static System.Threading.Tasks.Task<Bitmap> Picture(bool second){
    if(second)return raid??(raid=System.Threading.Tasks.Task.Run(()=>Read("raid.png",0)));
    return hall??(hall=System.Threading.Tasks.Task.Run(()=>Read("dungeon.png",0)));
  }
  internal static long ReleaseIdle(){return Release(ref hall)+Release(ref raid);}
  static long Release(ref System.Threading.Tasks.Task<Bitmap> t){
    if(t==null||t.Status!=System.Threading.Tasks.TaskStatus.RanToCompletion)return 0;
    var bmp=t.Result;t=null;
    long bytes=4L*bmp.Width*bmp.Height;bmp.Dispose();return bytes;
  }
  internal static void Warm(bool showRaid){GC.KeepAlive(Picture(showRaid));GC.KeepAlive(brand);}
  internal static Bitmap Raid{get{return Picture(true).GetAwaiter().GetResult();}}
  internal static Bitmap Hall{get{return Picture(false).GetAwaiter().GetResult();}}
  internal static Bitmap Brand{get{return brand.GetAwaiter().GetResult();}}
  static Bitmap Read(string id,int target){
    using(var stream=typeof(HallArt).Assembly.GetManifestResourceStream(id))
    using(var input=Image.FromStream(stream)){
      int w=target==0?input.Width:Math.Min(target,input.Width);
      var copy=new Bitmap(w,(int)Math.Round((double)w*input.Height/input.Width),PixelFormat.Format32bppPArgb);
      using(var g=Graphics.FromImage(copy)){
        g.CompositingMode=CompositingMode.SourceCopy;
        if(input.Width==w)g.DrawImageUnscaled(input,0,0);
        else{
          g.InterpolationMode=InterpolationMode.HighQualityBicubic;
          g.PixelOffsetMode=PixelOffsetMode.HighQuality;
          g.DrawImage(input,new Rectangle(0,0,w,copy.Height));
        }
      }
      return copy;
    }
  }
}

// Positions use a 1344 x 756 design surface. Child HWNDs and native text are
// placed in real pixels so the face, focus rectangle and hit area stay aligned.
partial class Main {
  static readonly Color Sand=Color.FromArgb(239,215,170),Ivory=Color.FromArgb(245,241,225),
    Dim=Color.FromArgb(191,197,196),Slate=Color.FromArgb(19,27,33),Mist=Color.FromArgb(89,152,163,166);
  const TextFormatFlags Center=TextFormatFlags.HorizontalCenter,End=TextFormatFlags.Right;
  Btn bMin,bMax,bExit,bHome;
  float factor=1f;
  int originX,originY;
  bool placing,creatingFrame;
  protected override void CreateHandle(){
    // The top-level HWND reports two transient client rectangles before its
    // final size. Neither rectangle will ever be painted.
    creatingFrame=true;
    try{base.CreateHandle();}
    finally{creatingFrame=false;}
    if(scene!=null&&Back!=null&&ClientSize!=Back.Size)ArrangeHome();
  }
  HallScene scene;
  bool raidVisit;
  int S(float size){return (int)Math.Round(size*factor);}
  int X(int x){return originX+S(x);}
  int Y(int y){return originY+S(y);}
  Rectangle BoxAt(int x,int y,int w,int h){return Rectangle.FromLTRB(X(x),Y(y),X(x+w),Y(y+h));}
  static Size HomeSize(Rectangle available){
    int w=Math.Max(800,Math.Min(1344,Math.Min(available.Width-8,(int)((available.Height-12)*16d/9))));
    w=(w/16)*16;
    return new Size(w,w*9/16);
  }
  void LabelAt(Graphics g,string text,int x,int y,int w,int h,float size,Color c,bool bold=false,
               TextFormatFlags align=TextFormatFlags.Left,string face=null){
    var r=BoxAt(x,y,w,h);
    Ui.T(g,text,r.Left,r.Top,r.Width,r.Height,Math.Max(10.5f,size*factor),c,bold,align,face);
  }
  void LineAt(Graphics g,int l,int y,int r,Color ink){Ui.Rule(g,X(l),Y(y),X(r),Y(y),ink);}
  void PanelAt(Graphics g,int x,int y,int w,int h,Color body,Color line,int radius=14){
    var r=BoxAt(x,y,w,h);
    Design.Shape(g,new RectangleF(r.Left+.5f,r.Top+.5f,r.Width-1f,r.Height-1f),body,line,S(radius));
  }
  void RefreshHome(){
    if(InTab&&!Navigate())return;
    if(phase!=0||opening||hubOpen||prompting||releaseWriting||inTick)return;
    nextClientRead=DateTime.MinValue;
    runtime.Reload(false);RefreshStatus();
  }
  Btn CaptionKey(string name,string icon,Action click){
    var b=Add(name,icon,6,0,0,34,40,14,name,click);
    b.AccessibleName=name;b.TabStop=false;
    return b;
  }
  void BuildHome(){
    bMin=CaptionKey("최소화","min",()=>{scene.Play(false);WindowState=FormWindowState.Minimized;});
    bMax=CaptionKey("최대화","max",ToggleSize);
    bExit=CaptionKey("닫기","close",Close);
    bHome.AccessibleName="홈 · 현재 상태 다시 확인";
    bGame.TabIndex=0;bServer.TabIndex=1;bStop.TabIndex=2;
    BuildPerformance();
    bRealm.TabIndex=3;bTuning.TabIndex=4;reduce.TabIndex=5;
    int order=6;
    foreach(var b in new Control[]{bCommunity,bHome,bHub,bAccount,bMap,bCheck,bUpdates,bGuide,links[2],healthCard,links[3],links[4],links[5]})b.TabIndex=order++;
    scene=new HallScene();Controls.Add(scene);
    scene.Enabled=false;
    LoadMotion();
    ArrangeHome();
    Resize+=(s,e)=>{
      if(WindowState==FormWindowState.Minimized)scene.Play(false);
      else ArrangeHome();
    };
    Shown+=(s,e)=>{SceneCycle.Shown(root,raidVisit,LauncherUpdate.Restarted,Landscape);UpdateMotion();};
    VisibleChanged+=(s,e)=>UpdateMotion();
    Activated+=(s,e)=>UpdateMotion();
    Deactivate+=(s,e)=>UpdateMotion();
    tick.Tick+=(s,e)=>UpdateMotion();
    KeyDown+=(s,e)=>{if(!InTab&&e.KeyCode==Keys.Escape&&WindowState==FormWindowState.Maximized){ToggleSize();e.Handled=true;}};
  }
  void ToggleSize(){
    if(WindowState==FormWindowState.Maximized)WindowState=FormWindowState.Normal;
    else{
      var a=Screen.FromControl(this).WorkingArea;
      MaximumSize=Size.Empty;
      MaximizedBounds=a;
      WindowState=FormWindowState.Maximized;
    }
  }
  protected override void WndProc(ref Message msg){
    const int Hit=0x84,Client=1,Caption=2,DoubleCaption=0xA3;
    if(msg.Msg==DoubleCaption&&msg.WParam==(IntPtr)Caption){ToggleSize();msg.Result=IntPtr.Zero;return;}
    base.WndProc(ref msg);
    if(msg.Msg!=Hit||msg.Result!=(IntPtr)Client||bExit==null||IsDisposed)return;
    int bits=unchecked((int)(long)msg.LParam);
    var p=PointToClient(new Point(unchecked((short)bits),unchecked((short)(bits>>16))));
    if(p.Y<Y(111)&&GetChildAtPoint(p)==null)msg.Result=(IntPtr)Caption;
  }
  void PlacePower(bool both){
    bServer.Bounds=BoxAt(79,504,both?130:268,44);
    bStop.Bounds=both?BoxAt(217,504,130,44):BoxAt(79,504,268,44);
  }
  void ArrangeHome(){
    if(placing||creatingFrame||IsDisposed||Disposing||WindowState==FormWindowState.Minimized||ClientSize.Width<200||ClientSize.Height<200)return;
    if(Back!=null&&ClientSize==Back.Size){UpdateMotion();return;}
    placing=true;SuspendLayout();
    try{
      factor=Math.Min(ClientSize.Width/1344f,ClientSize.Height/756f);
      originX=(ClientSize.Width-S(1344))/2;originY=(ClientSize.Height-S(756))/2;
      MakeBack();
      bMax.AccessibleName=bMax.Text=WindowState==FormWindowState.Maximized?"이전 크기로":"최대화";
      tips.SetToolTip(bMax,bMax.Text);
      int cw=Math.Max(25,S(34));
      for(int n=0;n<3;n++)new[]{bMin,bMax,bExit}[n].Bounds=new Rectangle(ClientSize.Width-cw*(3-n),0,cw,Math.Max(32,S(45)));
      bGame.Bounds=BoxAt(77,431,272,62);
      PlacePower(bServer.Visible&&bStop.Visible);
      bRealm.Bounds=BoxAt(79,553,268,40);
      bTuning.Bounds=BoxAt(79,600,268,40);reduce.Bounds=BoxAt(79,643,268,38);
      bCommunity.Bounds=BoxAt(321,23,100,88);
      bHome.Bounds=BoxAt(423,23,83,88);
      bHub.Bounds=BoxAt(508,23,100,88);
      bAccount.Bounds=BoxAt(609,23,100,88);
      bMap.Bounds=BoxAt(711,23,109,88);
      bCheck.Bounds=BoxAt(823,23,112,88);
      bUpdates.Bounds=BoxAt(947,8,202,35);
      bGuide.Bounds=BoxAt(1156,8,78,35);
      int dx=Math.Max(0,bGuide.Right+3-bMin.Left);
      if(dx>0){bGuide.Left-=dx;bUpdates.Width-=dx;}
      links[2].Bounds=BoxAt(244,287,126,39);
      links[3].Bounds=BoxAt(1026,589,256,35);
      links[4].Bounds=BoxAt(1026,628,256,35);
      links[5].Bounds=BoxAt(1026,667,256,35);
      healthCard.Bounds=BoxAt(1018,344,272,201);
      scene.Bounds=BoxAt(369,112,641,610);
    }finally{ResumeLayout(false);placing=false;}
    FitPage();UpdateMotion();Invalidate(true);
  }
  void MakeBack(){
    if(ClientSize.Width<=0||ClientSize.Height<=0)return;
    var bmp=new Bitmap(ClientSize.Width,ClientSize.Height,PixelFormat.Format32bppPArgb);
    bool original=Landscape;
    using(var g=Graphics.FromImage(bmp)){
      g.Clear(Ui.Dark);
      g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
      g.SmoothingMode=SmoothingMode.AntiAlias;
      if(!original)try{
        using(var art=Image.FromFile(bgFile)){
          float z=Math.Max((float)ClientSize.Width/art.Width,(float)ClientSize.Height/art.Height);
          g.DrawImage(art,(ClientSize.Width-art.Width*z)/2,(ClientSize.Height-art.Height*z)/2,art.Width*z,art.Height*z);
        }
      }catch{original=true;}
      if(original&&raidVisit){
        var r=SceneCycle.Stage;
        g.DrawImage(HallArt.Raid,BoxAt(r.X,r.Y,r.Width,r.Height));
        Fade(g,BoxAt(150,104,220,621),Ui.Dark,Color.FromArgb(0,Ui.Dark),0);
        Fade(g,BoxAt(1010,104,249,621),Color.FromArgb(0,Ui.Dark),Ui.Dark,0);
      }else if(original)g.DrawImage(HallArt.Hall,BoxAt(0,0,1344,756));
      int w=bmp.Width,h=bmp.Height;
      var night=Color.FromArgb(7,15,21);
      Fade(g,new Rectangle(-1,-1,X(393)+2,h+2),Color.FromArgb(237,night),Color.FromArgb(0,night),0);
      Fade(g,new Rectangle(-1,-1,X(335)+2,h+2),Color.FromArgb(149,night),Color.FromArgb(0,night),0);
      Fade(g,new Rectangle(X(956),-1,w-X(956)+2,h+2),Color.FromArgb(0,night),Color.FromArgb(240,night),0);
      // Set the type on a shadow at the archway, leaving the board clear.
      using(var shade=new GraphicsPath()){
        shade.AddEllipse(BoxAt(-155,131,540,292));
        using(var brush=new PathGradientBrush(shade)){
          brush.CenterColor=Color.FromArgb(192,night);
          brush.FocusScales=new PointF(.61f,.17f);
          brush.SurroundColors=new[]{Color.FromArgb(0,night)};
          g.FillPath(brush,shade);
        }
      }
      Fade(g,BoxAt(0,593,1344,164),Color.FromArgb(0,night),Color.FromArgb(113,night),90);
      Fade(g,new Rectangle(-1,-1,w+2,Y(111)+1),Color.FromArgb(242,15,24,30),Color.FromArgb(222,27,37,42),0);
      Fade(g,new Rectangle(-1,-1,w+2,Y(111)+1),Color.FromArgb(59,8,13,19),Color.FromArgb(0,8,13,19),90);
      Ui.Rule(g,0,Y(110),w,Y(110),Color.FromArgb(88,147,160,167));
      if(originY>0)Fill(g,new Rectangle(0,0,w,originY),Slate);
      {
        var image=HallArt.Brand;
        float z=Math.Min(177*factor/image.Width,80*factor/image.Height);
        g.DrawImage(image,X(27)+(S(180)-image.Width*z)/2,Y(15),image.Width*z,image.Height*z);
      }
      using(var b=new SolidBrush(Color.FromArgb(194,29,39,44)))
        g.FillPolygon(b,new[]{new Point(X(0),Y(111)),new Point(X(361),Y(111)),new Point(X(342),Y(138)),new Point(X(0),Y(138))});
      string edition=(factor<.9f?"EmuCoach 8.1  ·  런처 ":"EMUCOACH PREMIUM 8.1   ·   런처 ")+LauncherUpdate.Label+"  ·  5.4.8 (18414)";
      LabelAt(g,edition,factor<.79f?14:31,111,factor<.79f?323:311,26,12,Dim);
      LabelAt(g,"판다리아의 안개",56,236,335,59,40,Color.FromArgb(11,15,16),true);
      LabelAt(g,"판다리아의 안개",55,234,335,59,40,Sand,true);
      Pane(g,56,334,313,379,true);
      LineAt(g,79,596,347,Mist);
      Pane(g,1010,127,288,204,false);
      Pane(g,1010,337,288,215,false);
      Pane(g,1010,559,288,154,false);
      LabelAt(g,"서버 현황",1026,133,81,31,16,Ivory,true);
      LabelAt(g,"부가 설정",1026,563,208,25,15,Ivory,true);
      for(int i=0;i<3;i++)PanelAt(g,1025,167+37*i,258,32,Color.FromArgb(23,210,214,207),Color.FromArgb(40,201,205,195),12);
      LineAt(g,1026,282,1281,Mist);
      LabelAt(g,ServerFiles.World,1026,287,169,33,13,Dim,false,TextFormatFlags.Left,"Segoe UI");
      Fill(g,new Rectangle(0,Y(725),w,h-Y(725)),Color.FromArgb(240,17,26,32));
      Ui.Rule(g,0,Y(725),w,Y(725),Color.FromArgb(93,116,142,149));
      LabelAt(g,"※ 상업적 이용은 금지합니다. 개인 학습·연구 및 로컬 테스트 용도로만 사용해 주세요.",27,726,1290,29,12.5f,Dim,false,Center);
    }
    var old=Back;Back=bmp;
    if(scene!=null)scene.Reset(bmp,BoxAt(369,112,641,610),factor,X(0),Y(0),original,original&&raidVisit);
    if(old!=null)old.Dispose();
  }
  void Pane(Graphics g,int x,int y,int w,int h,bool warm){
    PanelAt(g,x-2,y+4,w+4,h+3,Color.FromArgb(60,0,0,0),Color.Transparent,27);
    var r=BoxAt(x,y,w,h);
    using(var p=Pal.Round(new RectangleF(r.X+.5f,r.Y+.5f,r.Width-1,r.Height-1),S(23)))
    using(var b=new LinearGradientBrush(r,Color.FromArgb(240,24,32,39),Color.FromArgb(219,27,35,39),50f))
    using(var line=new Pen(warm?Color.FromArgb(131,208,183,137):Color.FromArgb(78,160,176,181),Math.Max(1,factor))){
      g.FillPath(b,p);g.DrawPath(line,p);
    }
  }
}
