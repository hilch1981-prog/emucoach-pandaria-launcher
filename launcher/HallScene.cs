using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Windows.Forms;

partial class Main {
  string MotionFile{get{return Path.Combine(root,"KO_Patch","launcher-motion.txt");}}
  bool SceneMoves,gameActive;
  DateTime nextMotionCheck;
  void LoadMotion(){
    SceneMoves=VisualMotion.Enabled;
    try{
      SafeFiles.NoLinks(root,MotionFile);
      if(!File.Exists(MotionFile)||new FileInfo(MotionFile).Length>24)return;
      string value=File.ReadAllText(MotionFile).Trim();
      if(value=="on"||value=="off")SceneMoves=value=="on";
    }catch(IOException){}catch(UnauthorizedAccessException){}
  }
  void ToggleMotion(){
    try{
      SafeFiles.NoLinks(root,MotionFile);
      SafeFiles.Atomic(MotionFile,Encoding.ASCII.GetBytes(SceneMoves?"off":"on"));
      SceneMoves=!SceneMoves;UpdateMotion();
      Say(SceneMoves?"배경 움직임을 켰습니다.":"배경 움직임을 껐습니다.");
    }catch(Exception ex){Say("배경 설정 저장 실패  "+ex.Message,true);}
  }
  void UpdateMotion(){
    if(scene==null||scene.IsDisposed||Disposing||IsDisposed)return;
    bool visible=SceneMoves&&Enabled&&Visible&&WindowState!=FormWindowState.Minimized&&
      (ActiveForm==null||ActiveForm==this)&&!hubOpen&&!prompting&&!releaseWriting&&!opening&&phase==0&&!SystemInformation.HighContrast;
    if((visible||reduce!=null&&reduce.Checked)&&DateTime.UtcNow>=nextMotionCheck){
      nextMotionCheck=DateTime.UtcNow.AddSeconds(3);
      try{gameActive=client!=null&&Language.Running(Path.GetDirectoryName(client));}catch{gameActive=true;}
    }
    scene.Interval=ActiveForm==this?40:90;
    if(reduce!=null)Conserve(ShouldConserve(reduce.Checked,opening||starting,runtime.World.Ready||runtime.World.State==ServiceState.Starting,gameActive,WindowState==FormWindowState.Minimized));
    scene.Play(visible&&!gameActive&&!light);
  }
}

// This surface contains only the diorama. Its timer invalidates the centre
// of the hall, never the form, text, side panels, charts, server or network.
sealed partial class HallScene:Control {
  readonly Timer pulse=new Timer{Interval=40};
  readonly Stopwatch clock=new Stopwatch();
  Bitmap ground;
  Guardian guardian;
  float zoom,ox,oy;
  bool animated;
  static readonly Color Flame=Color.FromArgb(255,168,63),Light=Color.FromArgb(255,231,175),
    Arc=Color.FromArgb(111,223,255),Water=Color.FromArgb(203,238,248);
  readonly Bitmap amber=Bloom(Color.FromArgb(125,255,146,20)),
    core=Bloom(Color.FromArgb(231,255,232,159)),blue=Bloom(Color.FromArgb(199,97,211,255)),
    spray=Bloom(Color.FromArgb(73,208,241,249)),dust=Bloom(Color.FromArgb(216,255,242,205));
  internal bool Running{get{return pulse.Enabled;}}
  internal int Interval{set{if(pulse.Interval!=value)pulse.Interval=value;}}
  internal HallScene(){
    TabStop=false;AccessibleRole=AccessibleRole.Graphic;AccessibleName="고대 전당 배경";
    SetStyle(ControlStyles.UserPaint|ControlStyles.Opaque|ControlStyles.AllPaintingInWmPaint|
      ControlStyles.OptimizedDoubleBuffer,true);
    SetStyle(ControlStyles.Selectable,false);
    pulse.Tick+=(s,e)=>{if(!Visible||IsDisposed||Disposing)Play(false);else Invalidate();};
  }
  internal void Reset(Bitmap image,Rectangle area,float scale,int x,int y,bool live,bool second=false){
    var backdrop=image.Clone(area,PixelFormat.Format32bppPArgb);
    if(ground!=null)ground.Dispose();
    ground=backdrop;zoom=scale*1344f/1672f;ox=x-area.X;oy=y-area.Y;animated=live;
    raid=second&&live;
    if(raid){
      var r=SceneCycle.Stage;
      zoom=scale*r.Width/1600f;ox+=scale*r.X;oy+=scale*r.Y;
      if(guardian!=null){guardian.Dispose();guardian=null;}
    }
    AccessibleName=!live?"사용자 배경":raid?"공성전 배경":"고대 전당 배경";
    if(!live)Play(false);
    Invalidate();
  }
  internal void Play(bool play){
    play=play&&animated&&ground!=null;
    if(play==pulse.Enabled)return;
    if(play){clock.Start();pulse.Start();}else{pulse.Stop();clock.Stop();}
    Invalidate();
  }
  protected override void Dispose(bool disposing){
    if(disposing){
      pulse.Dispose();clock.Stop();if(guardian!=null)guardian.Dispose();guardian=null;if(ground!=null)ground.Dispose();ground=null;
      violet.Dispose();rose.Dispose();amber.Dispose();core.Dispose();blue.Dispose();spray.Dispose();dust.Dispose();
    }
    base.Dispose(disposing);
  }
  static Bitmap Bloom(Color center){
    var image=new Bitmap(80,80,PixelFormat.Format32bppPArgb);
    using(var g=Graphics.FromImage(image))
    using(var path=new GraphicsPath()){
      path.AddEllipse(0,0,80,80);
      using(var b=new PathGradientBrush(path)){
        b.CenterColor=center;b.SurroundColors=new[]{Color.FromArgb(0,center)};
        b.FocusScales=new PointF(.04f,.04f);g.FillEllipse(b,0,0,80,80);
      }
    }
    return image;
  }
  static float Wave(double rad){return (float)Math.Sin(rad);}
  static float Frac(double value){return (float)(value-Math.Floor(value));}
  static void Glow(Graphics g,Bitmap source,float x,float y,float w,float h){
    if(w>.1f&&h>.1f)g.DrawImage(source,new RectangleF(x-w*.5f,y-h*.5f,w,h));
  }
  static void Speck(Graphics g,Color ink,float alpha,float x,float y,float d){
    if(d<.1f||alpha<1)return;
    using(var b=new SolidBrush(Color.FromArgb(Math.Min(255,(int)alpha),ink)))g.FillEllipse(b,x-d*.5f,y-d*.5f,d,d);
  }
  void Fire(Graphics g,double t,float x,float y,float size){
    float lean=Wave(t*7+x)*1.8f+Wave(t*15+y);
    float beat=1+.16f*Wave(t*7+x)+.09f*Wave(t*15+y)+.055f*Wave(t*29+x);
    float h=size*(1.16f+beat),w=size*.65f;
    Glow(g,amber,x,y-h*.3f,(61+35*beat)*size/10,(76+39*beat)*size/10);
    Glow(g,core,x,y-h*.38f,w*beat*2.5f,h*1.8f);
    using(var p=new GraphicsPath()){
      p.AddBezier(x-w*.66f,y,x-w*1.1f,y-h*.48f,x+lean*2,y-h*.43f,x+lean,y-h*beat);
      p.AddBezier(x+lean,y-h*beat,x+lean*1.8f,y-h*.62f,x+w,y-h*.31f,x+w*.42f,y);
      using(var b=new LinearGradientBrush(new RectangleF(x-w,y-h*1.4f,2*w,h*1.45f),
        Color.FromArgb(145,255,135,12),Color.FromArgb(243,255,251,184),90f))g.FillPath(b,p);
    }
    for(int j=0;j<5;j++){
      float u=Frac(t*(.48+.082*j)+j*.226+x*.38);
      float drift=Wave(u*5+x+j*18)*7*u;
      Speck(g,Light,244*(1-u),x+lean+drift+(j-2)*2,y-h*.4f-(42+j*5)*u,(1-u)*2.15f+.45f);
    }
  }
  void Cascade(Graphics g,double t,float left,float start,float width,float height,float drift,int count){
    // Accelerating vertical droplets, parted around the foreground gauntlet.
    for(int i=0;i<count;i++){
      float u=Frac(t*(.83+Frac(i*.7549)*.42)+i*.618+left*.77);
      float v=.18f*u+.82f*u*u;
      float x=left+width*Frac(i*.41421)+drift*(float)Math.Sqrt(v)+1.1f*Wave(i+t*2.3);
      float y=start+v*height;
      if(left>1150&&(x<1164&&y>328||x<1189&&y>418))continue;
      float d=(3+v*17)*Math.Min(1f,height/126);
      using(var p=new Pen(Color.FromArgb((int)((29+51*Frac(i*.317))*Wave(u*Math.PI)),Water),.65f+1.5f*Frac(i*.199)))
        g.DrawLine(p,x,y,x+drift*d*.35f/height,y+d);
    }
    for(int i=0;i<11;i++){
      float u=Frac(i*.421+t*(.61+.03*i));
      float x=left+drift+width*Frac(i*.732)+u*3.8f*Wave(i);
      float y=start+height+1-u*7+1.7f*Wave(i+t*1.17);
      float p=Wave(u*Math.PI);
      Glow(g,spray,x,y,(10+16*u)*p,(5+16*u)*p);
      Speck(g,Water,124*p,x,y-5*p,1.7f);
    }
  }
  void Spell(Graphics g,double t,float x,float y,float endX,float endY,bool gold){
    float dx=endX-x,dy=endY-y;
    float s=1+.17f*Wave(t*6+x)+.062f*Wave(t*13);
    Glow(g,gold?core:amber,endX,endY,56*s,46*s);
    Glow(g,core,endX,endY,23*s,23*s);
    for(int i=0;i<16;i++){
      float u=Frac(t*(.77+.07*(i%5))+i*.382),p=Wave(Math.PI*u),scatter=3+(i%4)*1.59f;
      float px=x+dx*u+scatter*p*Wave(t*6+i*7.73);
      float py=y+dy*u+scatter*p*Wave(t*8+i*6.61);
      Speck(g,gold?Light:Flame,236*p,px,py,1.4f+p*2.3f);
    }
    float f=Frac(t*.93+x);
    Glow(g,core,x+dx*f,y+dy*f,28*Wave(f*Math.PI),24*Wave(f*Math.PI));
    for(int i=0;i<6;i++){
      float u=Frac(t*.81+i*.221);
      Speck(g,Light,245*(1-u),endX+Wave(i*8+u*1.3)*17*u,endY-u*(19+4*i),2.1f);
    }
  }
  // A short volley travels from the two visible spell tips to the guardian.
  // Flight and impact are on a shared clock, never throttled by UI events.
  void Volley(Graphics g,double t,bool right){
    double time=(t+(right?1.9:0))%4.1;
    if(time>1.45)return;
    float u=(float)time/.88f;
    float sx=right?1084:794,sy=right?572:498,tx=right?1046:967,ty=right?460:375;
    float bend=right?31:-9;
    for(int i=11;i>=0;i--){
      float a=u-i*.015f;
      if(a<=0||a>=1)continue;
      float strength=(1-i/12f)*Math.Min(1,Math.Min(a*8,(1-a)*20));
      float x=sx+(tx-sx)*a+bend*4*a*(1-a);
      float y=sy+(ty-sy)*a-83*a*(1-a);
      float d=strength*14;
      Glow(g,amber,x,y,d*2.3f,d*2.3f);
      Speck(g,Flame,229*strength,x,y,d*.95f);
      Speck(g,Light,246*strength,x,y,d*.56f);
      if(i<3)Glow(g,core,x,y,d*1.5f,d*1.5f);
      if(i%2==0)Speck(g,Light,230*strength,x+5*Wave(16*a+i),y+5*Wave(9*a-i),2.4f);
    }
    if(u<1)return;
    float v=(u-1)*1.55f;
    if(v>1)return;
    Glow(g,core,tx,ty,80*(1-v),70*(1-v));
    for(int k=0;k<13;k++){
      float spread=v*(21+13*Frac(k*.382));
      float a=k*.4833f;
      Speck(g,Light,220*(1-v),tx+Wave(a)*spread,ty+Wave(a+1.57)*spread+13*v*v,3*(1-v));
    }
  }
  void Healing(Graphics g,double t){
    float beat=1+.29f*Wave(t*3.41);
    Glow(g,blue,638,609,50*beat,55*beat);
    Glow(g,blue,925,624,41*beat,43*beat);
    Glow(g,blue,828,689,25*beat,22*beat);
    for(int i=0;i<3;i++){
      float u=Frac(t*.48+i/3f),w=12+44*u;
      using(var p=new Pen(Color.FromArgb((int)(174*Wave(u*Math.PI)),Water),1.65f)){
        g.DrawEllipse(p,638-w,642-w*.39f,2*w,w*.78f);
      }
    }
    for(int i=0;i<20;i++){
      float u=Frac(t*(.38+.055*(i%4))+i*.51);
      double a=t*.63+i*2.39;
      float z=Wave(u*Math.PI);
      Speck(g,Water,200*z,638+(39-17*u)*(float)Math.Cos(a),640+15*Wave(a)-59*u,1.3f+z*1.9f);
    }
    for(int i=0;i<5;i++){
      float u=Frac(t*.7+i*.218);
      float a=-1.26f+2.5f*u;
      Speck(g,Water,193*Wave(u*Math.PI),674+60*(float)Math.Cos(a),718+52*Wave(a),1.8f);
    }
  }
  internal void DrawFrame(Graphics g,double t,bool moving){
    if(ground==null)return;
    g.DrawImageUnscaled(ground,0,0);
    if(!animated||!moving)return;
    var state=g.Save();
    g.TranslateTransform(ox,oy);
    g.ScaleTransform(zoom,zoom);
    g.SmoothingMode=SmoothingMode.AntiAlias;
    g.InterpolationMode=InterpolationMode.Bilinear;
    if(raid){RaidFrame(g,t);g.Restore(state);return;}
    // Narrow shafts of dust under the vault, spaced deterministically.
    for(int i=0;i<55;i++){
      float u=Frac(i*.17831+t*(.035+.003*(i%6))),a=Wave(u*Math.PI);
      float x=776+268*Frac(i*.7571)-u*64+9*Wave(t*.61+i),y=144+u*266;
      Speck(g,Light,(91+58*Wave(t*2.44+i))*a,x,y,.96f+(i%5)*.43f);
      if(i%6==0)Glow(g,dust,x,y,5*a,5*a);
    }
    Cascade(g,t,1154,213,58,198,-14,69);
    Cascade(g,t,764,401,42,63,11,24);
    Cascade(g,t,1148,434,24,60,-6,14);
    Fire(g,t,586,294,10);Fire(g,t,695,308,10);Fire(g,t,1250,329,11);
    Fire(g,t,966,761,12);Fire(g,t,1086,651,7);
    Spell(g,t,719,517,794,498,false);Spell(g,t,1144,606,1083,572,false);
    Spell(g,t,822,557,902,467,true);
    Volley(g,t,false);Volley(g,t,true);
    Healing(g,t);
    if(guardian==null)guardian=new Guardian(HallArt.Hall);
    guardian.Draw(g,t,amber,core);
    Glow(g,core,1006,370,39+11*Wave(t*2.31),23+9*Wave(t*2.31));
    for(int i=0;i<8;i++){
      float u=Frac(t*.58+i*.141);
      Speck(g,Light,200*(1-u),1150+27*u+6*Wave(u*13+i),393-93*u,1.8f);
    }
    g.Restore(state);
  }
  protected override void OnPaint(PaintEventArgs e){DrawFrame(e.Graphics,clock.Elapsed.TotalSeconds,Running);}
}
