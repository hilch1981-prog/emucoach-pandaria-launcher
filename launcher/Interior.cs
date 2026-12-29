using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

// A pair of static surfaces per open window. The header and gaps look into
// the same hall as the home screen. Type sits over the softened surface.
// No frame timer, screen capture or image decoding in child paint handlers.
sealed class HallPaper : IDisposable {
  internal readonly Bitmap Hall,Frost;
  internal HallPaper(int w,int h,bool map){
    Hall=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
    var night=Color.FromArgb(12,21,24);
    using(var g=Graphics.FromImage(Hall)){
      g.Clear(night);
      if(!SystemInformation.HighContrast){
        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        g.InterpolationMode=InterpolationMode.Bilinear;
        int width=map?Math.Max(w,(int)(h*1.78f)):Math.Max((int)(w*1.4f),(int)(h*1.79f));
        int left=map?(w-width)/2:(int)(w*.689f-width*.60f);
        int top=map?0:(int)(Math.Min(64,h*.10f)-width*.181f);
        int last=(int)(width*.563f)+top;
        g.DrawImage(HallArt.Hall,new Rectangle(left,top,width,last-top));
        if(!map&&last<h){
          var end=new Rectangle(0,Math.Max(0,last-100),w,103);
          using(var fade=new LinearGradientBrush(end,Color.FromArgb(0,night),night,90f))g.FillRectangle(fade,end);
        }
        var r=new Rectangle(-1,-1,w+2,h+2);
        using(var veil=new LinearGradientBrush(r,Color.Transparent,night,90f)){
          veil.InterpolationColors=new ColorBlend{Positions=new[]{0f,.08f,.18f,.43f,.70f,.84f,1f},
            Colors=new[]{Color.FromArgb(78,night),Color.FromArgb(23,night),Color.FromArgb(146,night),
              Color.FromArgb(92,night),Color.FromArgb(140,night),Color.FromArgb(245,night),night}};
          if(map)veil.InterpolationColors=new ColorBlend{Positions=new[]{0f,.37f,.92f,1f},
            Colors=new[]{Color.FromArgb(115,night),Color.FromArgb(53,night),Color.FromArgb(32,night),Color.FromArgb(146,night)}};
          g.FillRectangle(veil,r);
        }
        if(!map){
          using(var veil=new LinearGradientBrush(r,night,Color.Transparent,0f)){
            veil.InterpolationColors=new ColorBlend{Positions=new[]{0f,.22f,.47f,.68f,.85f,1f},
              Colors=new[]{Color.FromArgb(237,night),Color.FromArgb(201,night),Color.FromArgb(87,night),
                Color.FromArgb(14,night),Color.FromArgb(102,night),Color.FromArgb(234,night)}};
            g.FillRectangle(veil,r);
          }
          // Keep the navigation and search text readable over the armour.
          var band=new Rectangle(-1,Math.Min(55,h/5),w+2,175);
          using(var veil=new LinearGradientBrush(band,Color.Transparent,night,90f)){
            veil.InterpolationColors=new ColorBlend{Positions=new[]{0f,.30f,.67f,1f},
              Colors=new[]{Color.FromArgb(0,night),Color.FromArgb(119,night),Color.FromArgb(137,night),Color.FromArgb(0,night)}};
            g.FillRectangle(veil,band);
          }
          using(var ellipse=new GraphicsPath()){
            ellipse.AddEllipse(-w*.70f,-204,w*1.4f,408);
            using(var shade=new PathGradientBrush(ellipse)){
              shade.CenterColor=night;shade.SurroundColors=new[]{Color.FromArgb(0,night)};
              shade.FocusScales=new PointF(.58f,.23f);g.FillPath(shade,ellipse);
            }
          }
        }
      }
    }
    Frost=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
    using(var reduced=new Bitmap(Math.Max(1,w/7),Math.Max(1,h/7),PixelFormat.Format32bppPArgb))
    using(var g=Graphics.FromImage(reduced))
    using(var f=Graphics.FromImage(Frost)){
      g.InterpolationMode=InterpolationMode.HighQualityBilinear;
      g.PixelOffsetMode=PixelOffsetMode.HighQuality;
      g.DrawImage(Hall,0,0,reduced.Width,reduced.Height);
      f.Clear(night);f.PixelOffsetMode=PixelOffsetMode.HighQuality;
      f.InterpolationMode=InterpolationMode.Bilinear;
      f.DrawImage(reduced,0,0,w,h);
    }
  }
  public void Dispose(){Hall.Dispose();Frost.Dispose();}
}

static class Interior {
  internal static readonly Color Gold=Color.FromArgb(230,207,159),Ivory=Color.FromArgb(243,240,229),
    Light=Color.FromArgb(193,203,204),Edge=Color.FromArgb(112,142,161,164),Deep=Color.FromArgb(16,26,30),
    Bronze=Color.FromArgb(53,46,35),Well=Color.FromArgb(16,27,31),On=Color.FromArgb(129,225,181),
    Off=Color.FromArgb(247,157,133),Soft=Color.FromArgb(169,182,183);
  static bool Pane(Color c){return c==Design.Bar||c==Design.Card||c==Bronze||c==Well;}
  static void Layer(Graphics g,Control c,Point p,HallPaper room,bool capture=false){
    var panel=c as WallPane;
    if(panel==null||panel.Parent==null){
      g.DrawImageUnscaled(room.Hall,-p.X,-p.Y);
      return;
    }
    var color=panel.BackColor;
    if(color!=Design.Canvas&&!Pane(color)){g.Clear(color);return;}
    if(!capture&&Pane(color)&&panel.Width>1&&panel.Height>1){
      var atWindow=Offset(c);
      if(panel.Image==null||panel.Origin!=atWindow||panel.Image.Size!=panel.Size||panel.Ink!=color){
        panel.ResetImage();
        panel.Image=new Bitmap(c.Width,c.Height,PixelFormat.Format32bppPArgb);
        panel.Origin=atWindow;panel.Ink=color;
        using(var temp=Graphics.FromImage(panel.Image))Layer(temp,c,Point.Empty,room,true);
      }
      g.DrawImageUnscaled(panel.Image,-p.X,-p.Y);
      return;
    }
    var at=new Point(p.X+c.Left,p.Y+c.Top);
    Layer(g,c.Parent,at,room);
    if(color==Design.Canvas||c.Width<4||c.Height<4)return;
    var state=g.Save();
    g.TranslateTransform(-p.X,-p.Y);
    var bounds=new RectangleF(.65f,.65f,c.Width-1.35f,c.Height-1.35f);
    g.SmoothingMode=SmoothingMode.AntiAlias;
    bool gold=color==Bronze,well=color==Well;
    using(var path=Pal.Round(bounds,Math.Min(Math.Min(c.Width-1,c.Height-1),well?10:c.Height>66?16:11))){
      if(!well){
        Point a=Offset(c);
        var clipped=g.Save();g.SetClip(path,CombineMode.Intersect);
        g.DrawImageUnscaled(room.Frost,-a.X,-a.Y);
        g.Restore(clipped);
      }
      Color top=well?Color.FromArgb(153,10,20,23):gold?Color.FromArgb(188,57,49,35):
        color==Design.Bar?Color.FromArgb(193,26,37,41):Color.FromArgb(181,30,42,46);
      Color bottom=well?Color.FromArgb(90,14,23,27):gold?Color.FromArgb(196,40,37,30):Color.FromArgb(202,19,30,34);
      using(var b=new LinearGradientBrush(bounds,top,bottom,70))g.FillPath(b,path);
      using(var p1=new Pen(gold?Color.FromArgb(148,Gold):well?Color.FromArgb(98,144,162,165):Edge))g.DrawPath(p1,path);
    }
    g.Restore(state);
  }
  static Point Offset(Control c){
    var p=new Point();
    for(;c!=null&&!(c is Form);c=c.Parent)p.Offset(c.Left,c.Top);
    return p;
  }
  internal static void Below(Graphics g,Control c){
    var f=c.FindForm() as Studio;
    if(f==null||c.Parent==null){g.Clear(Design.Canvas);return;}
    // Paint only the part underneath this HWND.
    var state=g.Save();g.SetClip(c.ClientRectangle,CombineMode.Intersect);
    Layer(g,c.Parent,c.Location,f.Room);g.Restore(state);
  }
  internal static void Surface(Graphics g,WallPane panel){
    var f=panel.FindForm() as Studio;
    if(f==null){g.Clear(panel.BackColor);return;}
    Layer(g,panel,Point.Empty,f.Room);
  }
  internal static void Badge(Graphics g,string text,Rectangle r,Color color,int fs,bool left=false){
    if(String.IsNullOrEmpty(text)||r.Width<4)return;
    int w;
    using(var f=Ui.F(fs,true))w=Math.Min(r.Width-2,TextRenderer.MeasureText(g,text,f,Size.Empty,TextFormatFlags.NoPadding).Width+19);
    int x=left?r.X+1:r.X+(r.Width-w)/2,h=Math.Min(fs+10,r.Height-2),y=r.Y+(r.Height-h)/2;
    Design.Shape(g,new RectangleF(x+.5f,y+.5f,w-1,h-1),Color.FromArgb(29,color),Color.FromArgb(102,color),h-2);
    Ui.T(g,text,x+2,y,w-4,h,fs,color,true,TextFormatFlags.HorizontalCenter);
  }
  internal static void Switch(Graphics g,Rectangle r,bool check,bool enabled,bool hot){
    var ink=!enabled?Soft:check?On:Off;
    Design.Shape(g,r,Color.FromArgb(hot?112:65,ink),Color.FromArgb(hot?245:177,ink),r.Height);
    using(var b=new SolidBrush(ink))g.FillEllipse(b,check?r.Right-r.Height+4:r.Left+4,r.Top+4,r.Height-8,r.Height-8);
  }
  internal static void Tick(Graphics g,Rectangle r,CheckState check,bool enabled,bool hot){
    bool mark=check!=CheckState.Unchecked;
    var edge=enabled?hot?Color.FromArgb(255,234,191):Gold:Color.FromArgb(103,122,126);
    var bg=mark?edge:Color.FromArgb(hot?56:19,Gold);
    Design.Shape(g,r,bg,edge,5);
    if(mark){
      if(check==CheckState.Indeterminate)Ui.Rule(g,r.Left+4,r.Top+r.Height/2,r.Right-4,r.Top+r.Height/2,Deep);
      else Ui.Glyph(g,"tick",r.Left,r.Top,r.Height,Deep);
    }
  }
  internal static void Brass(Graphics g,RectangleF r,float heat,bool down){
    var top=Design.Mix(Color.FromArgb(238,214,168),Color.FromArgb(255,235,202),heat);
    var mid=Design.Mix(Color.FromArgb(226,196,143),Color.FromArgb(250,219,165),heat);
    var bottom=Design.Mix(Color.FromArgb(189,152,98),Color.FromArgb(231,185,123),heat);
    using(var shape=Pal.Round(r,Math.Min(15,r.Height/2)))
    using(var fill=new LinearGradientBrush(r,top,bottom,90f)){
      fill.InterpolationColors=new ColorBlend{Positions=new[]{0f,.08f,.49f,.94f,1f},
        Colors=new[]{Color.FromArgb(253,237,195),top,mid,bottom,top}};
      using(var glow=new Pen(Color.FromArgb((int)(36+28*heat),Gold),4.5f))g.DrawPath(glow,shape);
      g.FillPath(fill,shape);
      using(var light=new LinearGradientBrush(r,Color.Transparent,Color.Transparent,0f)){
        light.InterpolationColors=new ColorBlend{Positions=new[]{0f,.39f,.59f,1f},
          Colors=new[]{Color.FromArgb(69,69,47,23),Color.FromArgb(39,255,238,193),Color.FromArgb(47,255,228,158),Color.FromArgb(56,89,55,17)}};
        g.FillPath(light,shape);
      }
      var state=g.Save();g.SetClip(shape,CombineMode.Intersect);
      using(var hair=new Pen(Color.FromArgb(11,255,239,203))){
        for(float j=r.Y+3;j<r.Bottom;j+=2)g.DrawLine(hair,r.Left,j,r.Right,j);
      }
      if(down)using(var shade=new SolidBrush(Color.FromArgb(51,51,35,16)))g.FillPath(shade,shape);
      g.Restore(state);
      using(var outline=new Pen(Color.FromArgb(255,226,174),1.15f))g.DrawPath(outline,shape);
      r.Inflate(-2.8f,-2.8f);
      using(var inset=Pal.Round(r,10))
      using(var line=new Pen(Color.FromArgb(143,132,94,47)))g.DrawPath(line,inset);
    }
  }
  internal static void Button(Graphics g,Btn b,string glyph,float heat,bool down,bool focus,bool working){
    Below(g,b);
    g.SmoothingMode=SmoothingMode.AntiAlias;
    int w=b.Width,h=b.Height,kind=b.Kind;
    bool active=b.Enabled,main=kind==0&&active,sel=b.TabFace&&kind==1;
    if(!active){heat=0;down=false;}
    int y=down?1:0;
    var rect=new RectangleF(1.5f,1.5f+y,w-3.5f,h-3.5f-y);
    if(main)Brass(g,rect,heat,down);
    else if(b.TabFace){
      if(sel||heat>.01f||down){
        using(var outline=Pal.Round(rect,10))
        using(var fill=new LinearGradientBrush(rect,Color.FromArgb(sel?15:3,Gold),
          Color.FromArgb(sel?70:down?58:(int)(heat*39),Gold),90f)){
          g.FillPath(fill,outline);
          if(sel)using(var pen=new Pen(Color.FromArgb(90,Gold)))g.DrawPath(pen,outline);
        }
        Ui.Rule(g,2,h-2,w-2,h-2,sel?Gold:Color.FromArgb((int)(heat*146),Gold));
      }
    }else if(b.Bare){
      if(heat>.01f||down)Design.Shape(g,rect,Color.FromArgb(down?50:(int)(26*heat),Gold),Color.Transparent,10);
    }else{
      Color face=!active?Color.FromArgb(110,31,42,45):Design.Mix(Color.FromArgb(220,42,54,58),Color.FromArgb(240,69,77,77),heat);
      if(down)face=Design.Mix(face,Deep,.72f);
      if(!active&&kind==0)face=Color.FromArgb(161,73,64,49);
      using(var path=Pal.Round(rect,11))
      using(var fill=new LinearGradientBrush(rect,face,Design.Mix(face,Color.FromArgb(179,12,21,25),.46f),67f))
      using(var edge=new Pen(!active?Color.FromArgb(68,Light):Design.Mix(Edge,Gold,heat))){
        g.FillPath(fill,path);g.DrawPath(edge,path);
      }
    }
    if(focus&&active)Design.FocusRing(g,new RectangleF(4,4,w-9,h-9),main);
    Color ink=main?Color.FromArgb(54,36,13):!active?working?Gold:Color.FromArgb(149,162,162):
      Design.Mix(sel||b.Bare?Gold:b.TabFace?Light:Ivory,Color.FromArgb(255,225,172),heat);
    string text=b.Text;
    int badge=0;
    if(b.TabFace){
      int n=text.LastIndexOf(' ');
      if(n>=0&&int.TryParse(text.Substring(n+1),out badge)&&badge>=0){
        text=text.Substring(0,n).TrimEnd();
      }else badge=-1;
    }else badge=-1;
    var flags=TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis;
    int tw=TextRenderer.MeasureText(g,text,b.Font,Size.Empty,TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix).Width;
    int bw=badge<0?0:badge>=100?36:badge>=10?30:23;
    int icon=String.IsNullOrEmpty(glyph)&&!working?0:Math.Min(h-8,main?20:h<32?14:17);
    int gap=icon==0||tw==0?0:h<32?4:7;
    if(w<tw+icon+gap+bw+9&&icon>0&&tw>0){icon=Math.Max(12,w-tw-bw-11);gap=3;}
    int left=Math.Max(3,(w-tw-icon-gap-bw)/2);
    if(working)VisualMotion.Spinner(g,left,(h-icon)/2,icon,Gold);
    else Ui.Glyph(g,glyph,left,(h-icon)/2+y,icon,main||sel||!active?ink:Design.Mix(b.Bare?Gold:Light,Gold,heat));
    int x=left+icon+gap;
    if(tw>0)TextRenderer.DrawText(g,text,b.Font,new Rectangle(x,y,Math.Max(1,w-x-bw-3),h),ink,flags);
    if(badge>=0){
      int start=Math.Min(w-bw-2,x+tw+4);
      Design.Shape(g,new RectangleF(start,(h-19)/2+y,bw-5,19),Color.FromArgb(sel?178:51,Gold),Color.Transparent,8);
      Ui.T(g,badge.ToString(),start,(h-19)/2+y,bw-5,19,12,sel?Deep:Gold,true,TextFormatFlags.HorizontalCenter);
    }
  }
}
sealed class WallPane:Panel {
  internal WallPane(){DoubleBuffered=true;SetStyle(ControlStyles.ResizeRedraw,true);}
  internal Bitmap Image;
  internal Point Origin;
  internal Color Ink;
  internal void ResetImage(){if(Image!=null)Image.Dispose();Image=null;}
  protected override void Dispose(bool disposing){if(disposing)ResetImage();base.Dispose(disposing);}
  protected override void OnPaintBackground(PaintEventArgs e){Interior.Surface(e.Graphics,this);}
}
class InkLabel:Label {
  internal InkLabel(){BackColor=Color.Transparent;DoubleBuffered=true;}
  protected override void OnPaint(PaintEventArgs e){
    if(Enabled){base.OnPaint(e);return;}
    TextRenderer.DrawText(e.Graphics,Text,Font,ClientRectangle,Interior.Soft,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
  }
  protected override void OnPaintBackground(PaintEventArgs e){Interior.Below(e.Graphics,this);}
}
sealed class BadgeLabel:InkLabel {
  protected override void OnPaint(PaintEventArgs e){Interior.Badge(e.Graphics,Text,ClientRectangle,ForeColor,(int)Font.Size,TextAlign!=ContentAlignment.MiddleCenter);}
}
class GoldCheck:CheckBox {
  bool hot;
  internal string Mark;
  internal GoldCheck(){
    FlatStyle=FlatStyle.Flat;AutoSize=false;Cursor=Cursors.Hand;UseMnemonic=false;
    SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.Opaque,true);
  }
  protected override void OnMouseEnter(EventArgs e){hot=true;Invalidate();base.OnMouseEnter(e);}
  protected override void OnMouseLeave(EventArgs e){hot=false;Invalidate();base.OnMouseLeave(e);}
  protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
  protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
  protected override void OnPaint(PaintEventArgs e){
    var g=e.Graphics;
    // A flat CheckBox is opaque. WinForms skips OnPaintBackground and can reuse a dirty buffer.
    Interior.Below(g,this);
    int d=Font.Size>16?19:15;
    Interior.Tick(g,new Rectangle(3,(Height-d)/2,d,d),CheckState,Enabled,hot||Focused);
    int x=d+11;
    if(!String.IsNullOrEmpty(Mark)){Ui.Glyph(g,Mark,x,(Height-21)/2,21,Interior.Gold);x+=27;}
    Ui.T(g,Text,x,0,Width-x-2,Height,Font.Size,Enabled?ForeColor:Interior.Soft,Font.Bold||Font.Size>15);
    if(Focused&&ShowFocusCues)Design.FocusRing(g,new RectangleF(1,1,Width-3,Height-3),false);
  }
}

partial class Studio {
  // The fixed-size hub is reopened frequently. The reusable artwork is
  // immutable, scoped to one UI thread, and contains no user text or data.
  [ThreadStatic] static HallPaper hubPaper;
  HallPaper room;
  void ReleaseRoom(){
    if(room!=null&&room!=hubPaper)room.Dispose();
    room=null;
  }
  internal HallPaper Room{
    get{
      if(room==null||room.Hall.Size!=ClientSize){
        ReleaseRoom();
        if(ClientSize.Width==844&&ClientSize.Height==667&&!SystemInformation.HighContrast){
          if(hubPaper==null)hubPaper=new HallPaper(844,667,false);
          room=hubPaper;
        }else room=new HallPaper(Math.Max(1,ClientSize.Width),Math.Max(1,ClientSize.Height),false);
      }
      return room;
    }
  }
  protected override void OnPaintBackground(PaintEventArgs e){e.Graphics.DrawImageUnscaled(Room.Hall,0,0);}
  protected override void Dispose(bool disposing){
    if(disposing)ReleaseRoom();base.Dispose(disposing);
  }
  protected Label Badge(Control p,int x,int y,int w,int h,int size=13){
    return Put(p,new BadgeLabel{Font=Ui.F(size,true),ForeColor=Interior.On,UseMnemonic=false,AutoSize=false},x,y,w,h);
  }
}
