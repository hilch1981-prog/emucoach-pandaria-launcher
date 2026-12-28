using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;

// Offline rendering checks. No server, client, preferences or installer.
static class SceneTests {
  static int checks;
  static void Check(bool ok,string name){
    if(!ok)throw new Exception(name);
    Console.WriteLine("PASS  "+name);checks++;
  }
  static int Changes(Bitmap a,Bitmap b,Rectangle r,int minimum){
    int n=0;
    for(int x=r.Left;x<r.Right;x++)for(int y=r.Top;y<r.Bottom;y++){
      Color v=a.GetPixel(x,y),w=b.GetPixel(x,y);
      if(Math.Abs(v.R-w.R)+Math.Abs(v.G-w.G)+Math.Abs(v.B-w.B)>=minimum)n++;
    }
    return n;
  }
  static void Render(HallScene scene,Bitmap frame,double time,bool animate){
    using(var g=Graphics.FromImage(frame))scene.DrawFrame(g,time,animate);
  }
  [STAThread]static int Main(){
    try{
      Application.EnableVisualStyles();
      var original=HallArt.Hall;
      Check(original.Width==1672&&original.Height==941,"hall matches joint coordinates");
      var area=new Rectangle(730,176,355,356);
      using(var stage=new HallScene())
      using(var a=new Bitmap(area.Width,area.Height,PixelFormat.Format32bppPArgb))
      using(var b=new Bitmap(a.Width,a.Height,PixelFormat.Format32bppPArgb)){
        float scale=1672f/1344f;
        var all=new Rectangle(0,0,a.Width,a.Height);
        stage.Reset(original,area,scale,0,0,true);
        Check(!stage.TabStop&&!stage.Running,"decorative surface has no focus or active timer");
        Render(stage,a,1.44,true);
        Render(stage,b,1.91,true);
        Check(Changes(a,b,new Rectangle(58,39,112,101),82)>500,"blade leaves high position");
        Check(Changes(a,b,new Rectangle(51,229,109,88),82)>500,"blade reaches impact zone");
        Check(Changes(a,b,new Rectangle(259,89,46,71),82)<35,"guardian face stays in place");
        Render(stage,b,7.04,true);
        Check(Changes(a,b,new Rectangle(58,39,112,101),82)<80,"weapon returns to lift on the next cycle");
        stage.Play(true);Check(stage.Running,"scene starts");
        stage.Play(false);Check(!stage.Running,"scene stops");
        Render(stage,a,1.44,false);Render(stage,b,1.91,false);
        Check(Changes(a,b,all,1)==0,"paused surface is still");
        using(var crop=original.Clone(area,a.PixelFormat))
          Check(Changes(a,crop,all,1)==0,"paused surface uses unchanged original art");
        stage.Reset(original,area,scale,0,0,false);
        stage.Play(true);
        Render(stage,b,1.91,true);
        Check(!stage.Running&&Changes(a,b,all,1)==0,"static backgrounds do not receive effects");
      }
      Console.WriteLine("PASS  "+checks+" scene checks");return 0;
    }catch(Exception e){Console.Error.WriteLine(e);return 1;}
  }
}
