using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

// Local coordinates in the 1672 x 941 hall. The plated arm is a three-joint
// chain. The hand and the haft have one transform, including during recoil.
// Only the moving parts and the small part of the set behind them are drawn.
sealed class Guardian : IDisposable {
  struct V {
    internal readonly float X,Y,Z;
    internal V(float x,float y,float z=0){X=x;Y=y;Z=z;}
    public static V operator +(V a,V b){return new V(a.X+b.X,a.Y+b.Y,a.Z+b.Z);}
    public static V operator *(V a,float k){return new V(a.X*k,a.Y*k,a.Z*k);}
    internal PointF Screen(){
      float z=860f/(860f-Z);
      return new PointF(955+(X-955)*z,342+(Y-342)*z);
    }
  }
  struct Bone {
    readonly V pivot,X,Y;
    internal Bone(V p,float turn,float yaw,float tilt){
      const double deg=Math.PI/180;
      float c=(float)Math.Cos(turn*deg),s=(float)Math.Sin(turn*deg),
        a=(float)Math.Cos(yaw*deg),b=(float)Math.Sin(yaw*deg),
        u=(float)Math.Cos(tilt*deg),v=(float)Math.Sin(tilt*deg);
      pivot=p;
      X=new V(a*c,a*s,-b);
      Y=new V(v*b*c-u*s,v*b*s+u*c,v*a);
    }
    internal V Point(float x,float y){return pivot+X*x+Y*y;}
    internal PointF At(float x,float y){return Point(x,y).Screen();}
  }
  struct Pose {
    internal Bone Shoulder,Elbow,Grip;
    internal Pose(float time){
      float raise=Ease(time/.76f),hold=Ease((time-.72f)/.24f),
        cut=Speed((time-.91f)/.36f),follow=Ease((time-1.27f)/.115f),
        bounce=Ease((time-1.385f)/.17f),lower=Ease((time-1.555f)/.94f);
      float rest=1-lower,swing=raise-cut;
      Shoulder=new Bone(new V(954,341),(34*raise-49*cut+4*bounce)*rest,16*swing,-22*cut*rest);
      Elbow=new Bone(Shoulder.Point(-15,25),(47*raise+7*hold-81*cut-5*follow+10*bounce)*rest,
        (9*raise+17*cut-11*bounce)*rest,(-8*raise+23*cut)*rest);
      float snap=Speed((time-.968f)/.34f);
      Grip=new Bone(Elbow.Point(-36,25),(40*raise+15*hold-132*snap-9*follow+17*bounce)*rest,
        (-18*raise+33*cut+4*follow)*rest,(8*raise-16*cut)*rest);
    }
  }
  static float Limit(float n){return Math.Max(0,Math.Min(1,n));}
  static float Ease(float n){n=Limit(n);return n*n*(3-2*n);}
  static float Speed(float n){n=Limit(n);return n*n*n*(4-3*n);}
  static GraphicsPath Profile(params float[] xy){
    var path=new GraphicsPath();
    var p=new PointF[xy.Length/2];
    for(int i=0;i<p.Length;i++)p[i]=new PointF(xy[2*i],xy[2*i+1]);
    path.AddPolygon(p);return path;
  }
  sealed class Plate : IDisposable {
    internal readonly Bitmap Map;
    readonly float x,y;
    readonly PointF[] tri=new PointF[3];
    internal Plate(Bitmap hall,GraphicsPath rim,int cx,int cy,bool joint){
      var r=Rectangle.Ceiling(rim.GetBounds());r.Inflate(3,3);
      x=r.X-cx;y=r.Y-cy;
      Map=new Bitmap(r.Width,r.Height,PixelFormat.Format32bppPArgb);
      using(var g=Graphics.FromImage(Map))
      using(var skin=new TextureBrush(hall)){
        g.TranslateTransform(-r.X,-r.Y);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        if(joint){
          using(var b=new LinearGradientBrush(new Rectangle(cx-12,cy-12,24,24),Color.FromArgb(134,106,73),Color.FromArgb(36,26,18),60f))
          using(var p=new Pen(Color.FromArgb(43,32,24),1.6f)){
            g.FillEllipse(b,cx-11,cy-11,22,22);g.DrawEllipse(p,cx-11,cy-11,22,22);
          }
        }
        g.FillPath(skin,rim);
      }
    }
    internal void Render(Graphics g,Bone b){
      tri[0]=b.At(x,y);tri[1]=b.At(x+Map.Width,y);tri[2]=b.At(x,y+Map.Height);
      // Use a local perspective scale at the pivot on the rigid face. This
      // pins the grip to the wrist while allowing the blade to turn in depth.
      PointF centre=b.At(0,0);
      float dx=centre.X-tri[0].X+(tri[1].X-tri[0].X)*x/Map.Width+(tri[2].X-tri[0].X)*y/Map.Height,
            dy=centre.Y-tri[0].Y+(tri[1].Y-tri[0].Y)*x/Map.Width+(tri[2].Y-tri[0].Y)*y/Map.Height;
      for(int i=0;i<3;i++){tri[i].X+=dx;tri[i].Y+=dy;}
      g.DrawImage(Map,tri);
    }
    public void Dispose(){Map.Dispose();}
  }
  readonly Plate upper,arm,axe;
  readonly Bitmap recess;
  const int Left=787,Top=274;
  internal Guardian(Bitmap hall){
    using(var a=Profile(927,345,935,340,942,334,950,338,959,341,967,337,971,361,962,369,959,376,
      952,380,939,385,924,369))
    using(var b=Profile(895,374,902,359,912,358,916,348,921,345,922,323,926,321,929,327,
      938,343,948,356,953,372,952,382,942,385,932,391,929,397,914,400,900,388))
    using(var c=Profile(814.5f,300,840,311,848,307,851,301,846,297,857,290,871,285,880,284,885,285,
      877,293,873,300,873,308,882,309,882,324,875,322,870,323,866,329,866,341,875,349,881,352,882,359,
      895,371,901,370,908,371,917,378,921,388,920,402,937,415,944,417,947,424,947,436,930,433,924,429,
      923,424,913,412,905,415,895,410,889,403,883,400,883,391,886,385,870,370,861,365,855,355,
      849,362,847,372,850,378,858,382,863,392,855,396,840,397,827,393,816,385,807,374,800,359,
      796,345,796,327,803,334,811,338,818,337,824,330,824,319)){
      upper=new Plate(hall,a,954,341,true);arm=new Plate(hall,b,939,366,true);axe=new Plate(hall,c,903,391,false);
      recess=Behind(hall,a,b,c);
    }
  }
  // Continue the distant colonnade, the ledge and the spillway only where
  // they become visible. Sample stone and water from this same room.
  static Bitmap Behind(Bitmap hall,params GraphicsPath[] parts){
    var scene=new Bitmap(193,175,PixelFormat.Format32bppPArgb);
    using(var g=Graphics.FromImage(scene)){
      g.TranslateTransform(-Left,-Top);g.DrawImageUnscaled(hall,0,0);
      g.InterpolationMode=InterpolationMode.HighQualityBilinear;
      // Wall, recessed plinth and floor share the neighbouring pillar's
      // proportions. All coordinates are in the original stage projection.
      g.DrawImage(hall,new Rectangle(787,279,182,93),780,216,120,65,GraphicsUnit.Pixel);
      g.DrawImage(hall,new Rectangle(813,281,89,89),718,270,63,89,GraphicsUnit.Pixel);
      g.DrawImage(hall,new Rectangle(813,270,70,48),813,224,70,48,GraphicsUnit.Pixel);
      using(var glow=new LinearGradientBrush(new Rectangle(787,267,117,108),Color.FromArgb(71,147,133,105),Color.FromArgb(28,134,112,92),100f))
        g.FillRectangle(glow,788,287,115,84);
      // Carry the coping and stacked stones across the hidden section.
      var face=new[]{new PointF(782,353),new PointF(910,374),new PointF(782,391)};
      g.DrawImage(hall,face,new RectangleF(755,354,45,35),GraphicsUnit.Pixel);
      g.DrawImage(hall,new Rectangle(795,391,103,31),811,404,80,32,GraphicsUnit.Pixel);
      g.DrawImage(hall,new Rectangle(856,382,75,39),858,410,42,37,GraphicsUnit.Pixel);
      using(var tint=new LinearGradientBrush(new Rectangle(790,355,136,76),Color.FromArgb(90,78,71,62),Color.FromArgb(10,87,94,93),90f))
        g.FillRectangle(tint,793,356,130,74);
      // The stream bends over the ledge. Draw its lip before the falling
      // water and leave the masonry in front of its left bank.
      using(var gap=Profile(890,290,968,288,971,445,900,446,897,404,895,392,887,384,876,381,878,366,885,353,887,321)){
        var old=g.Save();
        g.SetClip(gap,CombineMode.Intersect);
        g.DrawImage(hall,new Rectangle(869,282,106,106),875,191,47,96,GraphicsUnit.Pixel);
        g.DrawImage(hall,new Rectangle(871,357,106,95),1119,194,92,104,GraphicsUnit.Pixel);
        using(var shadow=new LinearGradientBrush(new Rectangle(869,283,112,163),Color.FromArgb(240,53,49,44),Color.FromArgb(56,57,62,61),90f)){
          shadow.InterpolationColors=new ColorBlend{
            Positions=new[]{0f,.29f,.47f,.63f,1f},
            Colors=new[]{Color.FromArgb(137,50,48,44),Color.FromArgb(191,50,48,44),Color.FromArgb(222,57,55,48),
              Color.FromArgb(165,51,51,43),Color.FromArgb(63,64,77,78)}};
          g.FillRectangle(shadow,871,289,104,156);
        }
        g.Restore(old);
      }
    }
    // Soften distant masonry in the same focal plane as the spillway.
    using(var soft=new Bitmap(143,130,PixelFormat.Format32bppPArgb)){
      using(var g=Graphics.FromImage(soft)){
        g.InterpolationMode=InterpolationMode.HighQualityBilinear;
        g.DrawImage(scene,0,0,soft.Width,soft.Height);
      }
      using(var g=Graphics.FromImage(scene)){
        g.InterpolationMode=InterpolationMode.HighQualityBilinear;
        g.DrawImage(soft,0,0,scene.Width,scene.Height);
      }
    }
    // Feather only the outer fringe of the occluded patch. Inside this
    // boundary the original weapon must be fully hidden, even at rest.
    using(var mask=new Bitmap(scene.Width,scene.Height,PixelFormat.Format32bppPArgb)){
      using(var g=Graphics.FromImage(mask)){
        g.TranslateTransform(-Left,-Top);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        foreach(var part in parts){
          g.FillPath(Brushes.White,part);
          for(int j=9;j>=0;j--)
            using(var edge=new Pen(Color.FromArgb(j==0?255:36,Color.White),5+2*j)){
              edge.LineJoin=LineJoin.Round;g.DrawPath(edge,part);
            }
        }
        using(var cover=Profile(884,381,898,354,911,344,920,321,930,320,943,341,966,352,967,369,955,384,
          934,391,915,392,904,411,889,390)){
          for(int i=10;i>0;i--)
            using(var p=new Pen(Color.FromArgb(56,Color.White),i*1.7f)){p.LineJoin=LineJoin.Round;g.DrawPath(p,cover);}
          g.FillPath(Brushes.White,cover);
        }
        g.CompositingMode=CompositingMode.SourceCopy;
        using(var rim=Profile(912,301,961,293,981,347,984,371,975,373,971,360,965,339,955,344,
          946,341,940,337,934,330,927,310,925,306))g.FillPath(Brushes.Transparent,rim);
        using(var leg=Profile(949,425,960,418,980,391,980,463,949,460))g.FillPath(Brushes.Transparent,leg);
      }
      var r=new Rectangle(0,0,scene.Width,scene.Height);
      var src=scene.LockBits(r,ImageLockMode.ReadWrite,scene.PixelFormat);
      var matte=mask.LockBits(r,ImageLockMode.ReadOnly,mask.PixelFormat);
      try{
        int n=src.Stride*r.Height;
        byte[] a=new byte[n],m=new byte[n];
        System.Runtime.InteropServices.Marshal.Copy(src.Scan0,a,0,n);
        System.Runtime.InteropServices.Marshal.Copy(matte.Scan0,m,0,n);
        for(int i=0;i<n;i+=4){
          int alpha=m[i+3];
          for(int j=0;j<3;j++)a[i+j]=(byte)((a[i+j]*alpha+127)/255);
          a[i+3]=(byte)alpha;
        }
        System.Runtime.InteropServices.Marshal.Copy(a,0,src.Scan0,n);
      }finally{mask.UnlockBits(matte);scene.UnlockBits(src);}
    }
    return scene;
  }
  static void Flare(Graphics g,Bitmap light,PointF p,float extent){
    if(extent>.2f)g.DrawImage(light,p.X-extent*.5f,p.Y-extent*.5f,extent,extent);
  }
  static void Trace(Graphics g,float time){
    // Sweep the actual cutting edge through the recent joint poses.
    const int n=15;
    PointF a=PointF.Empty,b=PointF.Empty;
    for(int i=n;i>=0;i--){
      float at=time-i*.0095f;
      var blade=new Pose(at).Grip;
      var x=blade.At(-104,-54);var y=blade.At(-49,4);
      int power=(int)(Limit((at-.97f)*8)*Limit((1.38f-at)*11)*(1-i/(float)n)*172);
      if(i<n&&power>0){
        using(var fill=new SolidBrush(Color.FromArgb(power/2,253,174,61)))
        using(var line=new Pen(Color.FromArgb(power,255,235,163),1.6f)){
          g.FillPolygon(fill,new[]{a,b,y,x});
          g.DrawLine(line,a,x);g.DrawLine(line,b,y);
        }
      }
      a=x;b=y;
    }
  }
  internal void Draw(Graphics g,double clock,Bitmap amber,Bitmap core){
    float time=(float)((clock+5.05)%5.6);
    // Keep the same joint cover and lighting through the idle part of a
    // loop. When animation is paused HallScene draws the untouched original.
    if(time>=2.495f)time=0;
    var state=g.Save();
    g.PixelOffsetMode=PixelOffsetMode.HighQuality;
    g.DrawImage(recess,new Rectangle(Left,Top,recess.Width,recess.Height));
    Pose pose=new Pose(time);
    upper.Render(g,pose.Shoulder);
    var cuff=pose.Elbow.At(-17,-5);
    Flare(g,amber,cuff,40+6*(float)Math.Sin(clock*12));
    arm.Render(g,pose.Elbow);
    if(time>.96f&&time<1.54f)Trace(g,time);
    axe.Render(g,pose.Grip);
    PointF fire=pose.Elbow.At(-18,-4);
    PointF tip=pose.Elbow.At(-14,-42);
    using(var pen=new Pen(Color.FromArgb(202,255,201,103),2.2f)){
      float bend=4.5f*(float)Math.Cos(clock*14);
      g.DrawBezier(pen,fire,new PointF(fire.X+2,fire.Y-17),new PointF(tip.X+9+bend,tip.Y+14),tip);
      pen.Width=1.25f;
      g.DrawBezier(pen,fire,new PointF(fire.X-14+bend,fire.Y-11),new PointF(tip.X+7,tip.Y+17),new PointF(tip.X-2+bend,tip.Y-3));
      Flare(g,amber,tip,22);Flare(g,core,fire,25);
    }
    float light=Ease((time-.37f)*2)*Limit((1.42f-time)*4);
    Flare(g,amber,pose.Grip.At(-50,-54),light*72);
    Flare(g,core,pose.Grip.At(-52,-55),light*31);
    if(time>1.265f&&time<1.96f){
      var contact=new Pose(1.32f).Grip.At(-95,-22);
      float u=(time-1.265f)/.695f;
      Flare(g,amber,contact,103*(1-u));Flare(g,core,contact,58*Limit(1-3*u));
      using(var p=new Pen(Color.FromArgb((int)(241*(1-u)),255,224,134),1.6f*(1-u))){
        for(int i=0;i<22;i++){
          float vx=(float)Math.Sin(i*7.2)*(30+i*2),vy=(float)Math.Cos(i*4.4)*50-21;
          g.DrawLine(p,contact.X+vx*u,contact.Y+vy*u+76*u*u,
            contact.X+vx*(u-.05f),contact.Y+vy*(u-.05f)+76*(u-.05f)*(u-.05f));
        }
      }
    }
    g.Restore(state);
  }
  public void Dispose(){recess.Dispose();upper.Dispose();arm.Dispose();axe.Dispose();}
}
