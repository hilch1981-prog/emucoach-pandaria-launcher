using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;

// Persist the last scene only after the genuine main window becomes visible.
// A duplicate launch never constructs Main. An updater relay is the same visit.
static class SceneCycle {
  internal static readonly Rectangle Stage=new Rectangle(152,104,1104,621);
  internal static bool Next(string last,bool relay){return relay?last=="raid":last!="raid";}
  static string FileName(string root){return Path.Combine(root,"KO_Patch","launcher-scene.txt");}
  internal static bool Select(string root,bool relay){
    string value=null;
    try{
      string file=FileName(root);SafeFiles.NoLinks(root,file);
      if(File.Exists(file)&&new FileInfo(file).Length<16)value=File.ReadAllText(file).Trim();
    }catch(IOException){}catch(UnauthorizedAccessException){}
    return Next(value,relay);
  }
  internal static void Shown(string root,bool raid,bool relay,bool builtin){
    if(!builtin||relay)return;
    try{
      string file=FileName(root);SafeFiles.NoLinks(root,file);
      SafeFiles.Atomic(file,Encoding.ASCII.GetBytes(raid?"raid":"hall"));
    }catch(IOException){}catch(UnauthorizedAccessException){}
  }
}

sealed partial class HallScene {
  bool raid;
  readonly Bitmap violet=Bloom(Color.FromArgb(186,154,47,246)),rose=Bloom(Color.FromArgb(220,255,56,130));
  static readonly Color Rift=Color.FromArgb(216,138,255);
  static PointF PathPoint(float x,float y,float dx,float dy,float arch,float u){
    return new PointF(x+dx*u,y+dy*u-4*arch*u*(1-u));
  }
  // A luminous head, curved tail, ejecta and a short impact with independent
  // clocks. The figures and hanging chains keep their original silhouettes.
  void Cast(Graphics g,double phase,float x,float y,float tx,float ty,float arch,bool frost){
    float u=Frac(phase)*2.21f;
    var halo=frost?blue:amber;
    Color tint=frost?Arc:Light;
    float dx=tx-x,dy=ty-y;
    Glow(g,halo,x,y,42+9*Wave(phase*20),59);
    if(u<1.065f){
      PointF prev=PathPoint(x,y,dx,dy,arch,Math.Min(1,u));
      int n=14;
      for(int j=1;j<=n;j++){
        float q=Math.Max(0,u-.018f*j);
        var p=PathPoint(x,y,dx,dy,arch,q);
        float k=1f-j/(float)(n+1);
        using(var line=new Pen(Color.FromArgb((int)(179*k),tint),.4f+4.2f*k)){
          line.StartCap=line.EndCap=LineCap.Round;g.DrawLine(line,p,prev);
        }
        if(j%2==0)Glow(g,halo,prev.X,prev.Y,34*k,28*k);
        Speck(g,tint,169*k,p.X,p.Y+10*(1-k)*Wave(phase*98+j*9),2.6f);
        prev=p;
      }
      var head=PathPoint(x,y,dx,dy,arch,Math.Min(1,u));
      Glow(g,halo,head.X,head.Y,63,55);
      Speck(g,Color.White,243,head.X,head.Y,6.3f);
    }
    if(u<1||u>1.55f)return;
    float z=(u-1)/.55f;
    Glow(g,halo,tx,ty,128*(1-z),96*(1-z));
    for(int j=0;j<14;j++){
      float theta=j*2.399f,r=(24+j%5*8)*z;
      Speck(g,tint,220*(1-z),tx+r*Wave(theta),ty+r*Wave(theta+1.571)+25*z*z,3.3f*(1-z));
    }
  }
  void RaidFrame(Graphics g,double t){
    float cycle=Frac(t*.86);
    float first=(float)Math.Exp(-Math.Pow((cycle-.082)*17,2));
    float second=.64f*(float)Math.Exp(-Math.Pow((cycle-.32)*20,2));
    float pulse=first+second,glow=100+85*pulse;
    Glow(g,violet,1143,270,glow*1.3f,glow*1.46f);
    Glow(g,rose,1123,295,glow*.81f,glow*1.04f);
    // Light travels along raised veins and then disperses towards the floor.
    for(int i=0;i<3;i++){
      float dir=i==0?-1:i==1?1:.32f;
      using(var p=new Pen(Color.FromArgb((int)(44+114*pulse),Rift),1.2f+pulse*1.1f)){
        g.DrawBezier(p,1149,258,1150+35*dir,310,1137+72*dir,292,1134+61*dir,345);
      }
      float u=Frac(t*.86+i*.36);
      Glow(g,rose,1155+dir*(27+42*u),252+102*u,23*(1-u),30*(1-u));
    }
    for(int j=0;j<38;j++){
      float u=Frac(j*.639+t*(.22+.03*(j%6)));
      float x=1063+149*Frac(j*.793)+12*Wave(8*u+j*.43),y=365-u*209;
      Speck(g,Rift,170*Wave(Math.PI*u),x,y,1.3f+j%4*.61f);
    }
    // Progressively catch the highlights of the existing iron links.
    for(int k=0;k<7;k++){
      float u=Frac(t*.67+k*.137);
      Speck(g,Light,(.5f+.5f*Wave(13*u))*96,1085-83*u,191-93*u,3);
    }
    for(int i=0;i<5;i++){
      float baseX=703+i*95,baseY=(i%3==0?727:614)+6*Wave(i*7.2);
      for(int j=0;j<6;j++){
        float u=Frac(t*.26+j/6.0+i*.179),x=baseX+10*Wave(9*u+i)+5*Wave(3*t+j);
        float d=Wave(Math.PI*u);
        Glow(g,violet,x,baseY-88*u,19*d,49*d);
        Speck(g,Rift,153*d,x+5,baseY-92*u,1.9f*d);
      }
    }
    Cast(g,t*.44+.11,538,406,882,342,41,false);
    Cast(g,t*.53+.49,826,557,915,425,17,true);
    float glint=Wave(t*2.43);
    Glow(g,violet,757,294,77+24*glint,99+28*glint);
    var at=PathPoint(699,276,66,100,19,Frac(t*.54));
    Glow(g,dust,at.X,at.Y,10,10);
    Glow(g,core,542,410,31+glint*10,44);
    Glow(g,blue,841,625,50+glint*13,65);
    for(int k=0;k<26;k++){
      float u=Frac(t*.32+k*.1397),p=Wave(u*Math.PI);
      float x=475+135*Frac(k*.493)+14*Wave(t+u*6+k),y=468-119*u;
      Speck(g,Light,184*p,x,y,2.2f*p);
    }
  }
}
