using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class MapWin {
  HallPaper landscape;
  Bitmap atlas,sea,oceanView,coastline;
  double coastScale;
  int coastId;
  int rowsHigh;
  static readonly Color DirectoryInk=Color.FromArgb(23,34,38);
  void FreePaper(){
    if(oceanView!=null){oceanView.Dispose();oceanView=null;}
    if(coastline!=null){coastline.Dispose();coastline=null;}
    if(sea!=null){sea.Dispose();sea=null;}
    if(landscape!=null){landscape.Dispose();landscape=null;}
    if(atlas!=null){atlas.Dispose();atlas=null;}
  }
  void FitList(){
    int h=Math.Max(45,Math.Min(Math.Max(45,ClientSize.Height-188),Math.Max(1,groupList.Rows.Count)*groupList.H+1));
    if(groupList.Height!=h)groupList.Height=h;
  }
  Bitmap OverviewArt(){
    var v=View;
    if(landscape==null||landscape.Hall.Width!=v.Width||landscape.Hall.Height!=v.Height){
      FreePaper();
      landscape=new HallPaper(v.Width,v.Height,true);
    }
    if(atlas!=null&&rowsHigh==groupList.Height)return atlas;
    if(atlas!=null)atlas.Dispose();
    atlas=new Bitmap(v.Width,v.Height,PixelFormat.Format32bppPArgb);
    rowsHigh=groupList.Height;
    using(var g=Graphics.FromImage(atlas)){
      g.DrawImageUnscaled(landscape.Hall,0,0);g.SmoothingMode=SmoothingMode.AntiAlias;
      var r=new RectangleF(13.5f,13.5f,v.Width-27,groupList.Bottom-v.Y-2);
      using(var path=Pal.Round(r,21))
      using(var frost=new TextureBrush(landscape.Frost))
      using(var fill=new LinearGradientBrush(r,Color.FromArgb(195,17,27,31),Color.FromArgb(164,26,36,39),36f))
      using(var pen=new Pen(Color.FromArgb(165,Interior.Gold),1.2f)){
        g.FillPath(frost,path);g.FillPath(fill,path);g.DrawPath(pen,path);
      }
    }
    return atlas;
  }
  internal void UnderRows(Graphics g,Rectangle bounds){
    g.DrawImageUnscaled(OverviewArt(),-bounds.X,Top_-bounds.Y);
  }
  void OverviewPaint(Graphics g){
    g.Clear(Interior.Deep);
    g.DrawImageUnscaled(OverviewArt(),0,Top_);
    int w=View.Width-65;
    Ui.T(g,overview==1?"전체 지역 접속 현황":"다른 지도  ·  던전과 전장 등",30,79,w,35,22,Interior.Gold,true);
    Ui.T(g,overview==1?"지도를 선택하면 해당 지역으로 이동합니다. 오른쪽에서 이름과 진영을 확인하세요.":
      "같은 맵의 인스턴스를 합산합니다. 위치가 확인된 유저와 봇만 셉니다.",31,113,w,23,14,Interior.Light);
    string scope=snap.Ok?"전체 인원 기준  ·  검색과 필터는 오른쪽 목록에 적용됩니다.":
      snap.Unverified?"월드가 응답하면 새로 읽은 인원과 위치를 표시합니다.":snap.State;
    Ui.T(g,scope,31,137,w,22,13,snap.Ok?Interior.Light:Ui.Gold);
    DrawSidebar(g);
  }
  void DrawSidebar(Graphics g){
    g.SmoothingMode=SmoothingMode.AntiAlias;
    int x=ClientSize.Width-Side,h=ClientSize.Height;
    using(var b=new SolidBrush(Interior.Deep))g.FillRectangle(b,0,0,ClientSize.Width,Top_);
    Ui.Rule(g,0,Top_-1,x,Top_-1,Interior.Edge);
    Ui.Rule(g,x,0,x,h,Interior.Edge);
    var panel=new RectangleF(x+10.5f,11.5f,Side-22,h-23);
    if(panel.Height<40)return;
    using(var path=Pal.Round(panel,21))
    using(var fill=new SolidBrush(DirectoryInk))
    using(var edge=new Pen(Color.FromArgb(126,Interior.Gold))){
      g.FillPath(fill,path);g.DrawPath(edge,path);
    }
    var scope=overview==1?"전체 지도":overview==2?"다른 지도":Names.MapName(map);
    Ui.T(g,Roster.Heading(snap),x+26,25,Side-47,33,21,snap.Ok?Interior.Ivory:Interior.Gold,true);
    string note=snap.Ok?"서버 전체 인원  ·  아래 목록은 "+scope+" 기준":snap.Off?"서버가 켜지면 자동으로 다시 확인합니다.":
      snap.Unverified?"홈에서 F5 → 월드 지연 조회를 눌러 주세요.":snap.Checking?"실시간 접속 정보를 확인하고 있습니다.":"접속 정보를 읽지 못했습니다. 다시 확인 중입니다.";
    Ui.T(g,note,x+26,57,Side-47,23,13,Interior.Light);
    Ui.Rule(g,x+26,129,x+Side-26,129,Color.FromArgb(80,Interior.Soft));
    var search=new RectangleF(x+25,142,Side-50,33);
    Design.Shape(g,search,Interior.Well,find.Focused?Interior.Gold:Interior.Edge,12);
    Ui.Glyph(g,"magnify",x+34,150,17,Interior.Soft);
    Ui.Rule(g,x+24,224,x+Side-24,224,Color.FromArgb(78,Interior.Soft));
  }
  // The deep sea colour is a constant in the server map decoder. Remove it
  // on the tile worker only after the original geographic cache was saved.
  // Shallows transition into the chart paper without modifying saved tiles.
  internal static Bitmap Coloured(Bitmap input){
    int w=input.Width,h=input.Height;
    var chart=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
    using(var g=Graphics.FromImage(chart))g.DrawImageUnscaled(input,0,0);
    var data=chart.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadWrite,chart.PixelFormat);
    try{
      byte[] row=new byte[data.Stride];
      for(int j=0;j<h;j++){
        IntPtr at=IntPtr.Add(data.Scan0,j*data.Stride);
        Marshal.Copy(at,row,0,row.Length);
        for(int pos=0;pos<row.Length;pos+=4){
          int b=row[pos],g=row[pos+1],r=row[pos+2];
          if(b>g+4&&g>r+7&&r<69){
            int alpha=Math.Min(255,Math.Max(0,(g-34)*9));
            row[pos+3]=(byte)alpha;
            row[pos]=(byte)(Math.Min(233,b+32)*alpha/255);
            row[pos+1]=(byte)(Math.Min(222,g+42)*alpha/255);
            row[pos+2]=(byte)(Math.Min(160,r+23)*alpha/255);
          }else{
            row[pos]=(byte)Math.Min(255,b+2);
            row[pos+1]=(byte)Math.Min(255,(g*275>>8)+4);
            row[pos+2]=(byte)Math.Min(255,(r*277>>8)+7);
          }
        }
        Marshal.Copy(row,0,at,row.Length);
      }
    }finally{chart.UnlockBits(data);}
    return chart;
  }
  static float Grain(int x,int y){
    uint n=unchecked((uint)(x*747796405+y*2891336453L));
    n=(n^(n>>15))*2246822519u;n=(n^(n>>13))*3266489917u;
    return ((n^(n>>16))&65535)/65535f;
  }
  static float Mist(float x,float y){
    int l=(int)x,t=(int)y;float a=x-l,b=y-t;
    a=a*a*(3-2*a);b=b*b*(3-2*b);
    return ((1-a)*Grain(l,t)+a*Grain(l+1,t))*(1-b)+((1-a)*Grain(l,t+1)+a*Grain(l+1,t+1))*b;
  }
  static Bitmap Tide(){
    const int w=512,h=384;
    var image=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
    var data=image.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,image.PixelFormat);
    try{
      byte[] row=new byte[data.Stride];
      for(int j=0;j<h;j++){
        float y=j/(float)h,v=2*y-1;
        for(int i=0;i<w;i++){
          float x=i/(float)w,u=2*x-1;
          float edge=u*u+v*v;
          float noise=.49f*Mist(x*6+29,y*5)+.26f*Mist(x*12,y*10)+.14f*Mist(x*24,y*20)+
            .08f*Mist(x*48,y*40)+.04f*Mist(x*96,y*80)+.05f*Grain(i,j);
          int cloud=(int)(Math.Max(0,edge-.57f)*Math.Max(0,noise-.31f)*147);
          int wave=(int)(11*Mist(x*100,y*307+x*47)+17*noise-16*edge+Grain(i,j)*5);
          int k=i*4;
          row[k]=(byte)Math.Min(219,72+wave+cloud);row[k+1]=(byte)Math.Min(224,57+wave+cloud);
          row[k+2]=(byte)Math.Min(221,23+wave+cloud);
          row[k+3]=255;
        }
        Marshal.Copy(row,0,IntPtr.Add(data.Scan0,j*data.Stride),row.Length);
      }
    }finally{image.UnlockBits(data);}
    return image;
  }
  void Ocean(Graphics g,int w,int h){
    if(sea==null)sea=Tide();
    if(oceanView==null||oceanView.Width!=w||oceanView.Height!=h){
      if(oceanView!=null)oceanView.Dispose();
      oceanView=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
      using(var output=Graphics.FromImage(oceanView)){
        output.InterpolationMode=InterpolationMode.Bilinear;
        output.DrawImage(sea,new Rectangle(-1,-1,w+2,h+2));
      }
    }
    g.DrawImageUnscaled(oceanView,0,0);
  }
  void DrawCoast(Graphics g,PointF corner){
    float pixels=(float)(Geo.G*s/Geo.Lo);
    float w=geo.Base.Width*pixels,h=geo.Base.Height*pixels;
    // Panning a continent reuses the scaled terrain. Never allocate at
    // deep zoom, where a full map could be thousands of tiles wide.
    if(w>0&&h>0&&w*h<=2400000&&Geo.G*s<=56){
      if(coastline==null||coastScale!=s||coastId!=map){
        if(coastline!=null)coastline.Dispose();
        coastId=map;coastScale=s;
        coastline=new Bitmap((int)Math.Ceiling(w),(int)Math.Ceiling(h),PixelFormat.Format32bppPArgb);
        using(var target=Graphics.FromImage(coastline)){
          target.CompositingMode=CompositingMode.SourceCopy;
          target.PixelOffsetMode=PixelOffsetMode.Half;
          target.InterpolationMode=InterpolationMode.HighQualityBilinear;
          target.DrawImage(geo.Base,0,0,w,h);
        }
      }
      g.DrawImageUnscaled(coastline,(int)Math.Round(corner.X),(int)Math.Round(corner.Y));
    }else g.DrawImage(geo.Base,corner.X,corner.Y,w,h);
  }
  static void InkChart(Bitmap image,bool coast){
    int w=image.Width,h=image.Height;
    if(!coast||SystemInformation.HighContrast||w<150||h<150)return;
    using(var g=Graphics.FromImage(image)){
      g.SmoothingMode=SmoothingMode.AntiAlias;
      var foil=Color.FromArgb(180,202,169,112);
      using(var stroke=new Pen(foil))
      using(var shadow=new Pen(Color.FromArgb(199,23,24,22),4))
      using(var wood=new Pen(Color.FromArgb(201,76,59,40),7)){
        g.DrawRectangle(wood,3,3,w-7,h-7);
        g.DrawRectangle(shadow,7,7,w-15,h-15);
        g.DrawRectangle(stroke,3,3,w-7,h-7);
        g.DrawRectangle(stroke,7,7,w-15,h-15);
        for(int i=0;i<4;i++){
          var s=g.Save();g.TranslateTransform((i&1)==0?8:w-8,i<2?8:h-8);
          g.ScaleTransform((i&1)==0?1:-1,i<2?1:-1);
          using(var p=new GraphicsPath()){
            p.AddBezier(0,51,2,15,11,13,27,10);
            p.AddBezier(27,10,37,5,44,8,52,0);
            p.AddBezier(52,0,18,0,0,0,0,51);g.DrawPath(shadow,p);g.DrawPath(stroke,p);
          }
          g.DrawArc(stroke,4,4,19,19,0,282);
          g.DrawEllipse(stroke,10,10,5,5);
          g.Restore(s);
        }
      }
    }
  }
  void Compass(Graphics g,Rectangle v){
    if(geo==null||!geo.Ready||geo.Empty||Geo.G*s>56||sel!=0)return;
    int x=v.X+Math.Min(100,v.Width/9),y=v.Bottom-Math.Min(99,v.Height/7);
    // Leave a clear area around real players and any hover card.
    if(hover!=null||snap.All.Exists(e=>e.InWorld&&e.Map==map&&Math.Abs(P(e.X,e.Y).X-x)<70&&Math.Abs(P(e.X,e.Y).Y-y)<70))return;
    var state=g.Save();g.TranslateTransform(x,y);
    float scale=Math.Min(1,v.Height/640f);g.ScaleTransform(scale,scale);
    using(var edge=new Pen(Color.FromArgb(180,187,155,105),1.15f))
    using(var black=new Pen(Color.FromArgb(198,35,31,23),3.3f))
    using(var ivory=new SolidBrush(Color.FromArgb(205,210,181,124)))
    using(var bronze=new SolidBrush(Color.FromArgb(210,81,68,46))){
      g.DrawEllipse(black,-41,-41,82,82);g.DrawEllipse(edge,-41,-41,82,82);g.DrawEllipse(edge,-35,-35,70,70);
      for(int i=0;i<32;i++){
        g.DrawLine(edge,0,-36,0,-39);g.RotateTransform(11.25f);
      }
      for(int i=0;i<8;i++){
        int length=i%2==0?58:33,width=i%2==0?8:5;
        g.FillPolygon(ivory,new[]{new Point(-width,0),new Point(0,-length),new Point(0,0)});
        g.FillPolygon(bronze,new[]{new Point(width,0),new Point(0,-length),new Point(0,0)});
        g.DrawLine(edge,0,-length,width,0);g.RotateTransform(45);
      }
      g.FillEllipse(bronze,-7,-7,14,14);g.DrawEllipse(edge,-7,-7,14,14);g.FillEllipse(ivory,-3,-3,6,6);
      using(var font=new Font("Georgia",16,FontStyle.Bold,GraphicsUnit.Pixel))g.DrawString("N",font,ivory,-9,-80);
    }
    g.Restore(state);
  }
}
