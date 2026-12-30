using System;
using System.Drawing;
using System.IO;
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
      Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
      Application.ThreadException+=(sender,error)=>{Console.Error.WriteLine(error.Exception);Environment.Exit(1);};
      foreach(var id in new[]{"dungeon.png","raid.png","brand-ko.png"}){
        using(var stream=typeof(HallArt).Assembly.GetManifestResourceStream(id)){
          Check(stream!=null&&stream.Length>8,"required UI artwork "+id);
        }
      }
      Application.EnableVisualStyles();
      // The test form is a child of an offscreen panel, never a desktop window.
      using(var host=new Panel{Size=new Size(660,380)})using(var form=new EntryProblem()){
        form.TopLevel=false;host.Controls.Add(form);form.Visible=true;
        host.CreateControl();form.CreateControl();form.PerformLayout();
        Check(!form.TopLevel&&form.Parent==host&&form.Choice==null,"report dialog opens without sending");
        foreach(Control c in form.Controls){
          Check(form.ClientRectangle.Contains(c.Bounds),"report dialog bounds "+c.GetType().Name);
          var combo=c as ComboBox;
          if(combo!=null){
            Check(combo.SelectedIndex==0&&combo.Items.Count==EntryProblem.Codes.Length&&
              combo.DropDownStyle==ComboBoxStyle.DropDownList,"optional failure stage codes");
            foreach(var text in combo.Items)Check(TextRenderer.MeasureText(text.ToString(),combo.Font).Width<combo.Width-56,"stage label fits "+text);
          }
        }
        using(var frame=new Bitmap(form.Width,form.Height))form.DrawToBitmap(frame,new Rectangle(Point.Empty,frame.Size));
      }
      var root=Path.Combine(Path.GetTempPath(),"E81-scene-"+Guid.NewGuid().ToString("N"));
      string folder=Path.Combine(root,"KO_Patch"),file=Path.Combine(folder,"launcher-scene.txt");
      Directory.CreateDirectory(folder);
      try{
        Check(SceneCycle.Select(root,false)&&!File.Exists(file),"first run waits until shown");
        SceneCycle.Shown(root,true,false,false);
        Check(!File.Exists(file),"custom art does not advance the rotation");
        SceneCycle.Shown(root,true,false,true);
        Check(File.ReadAllText(file)=="raid"&&!SceneCycle.Select(root,false),"next genuine launch uses hall");
        SceneCycle.Shown(root,false,true,true);
        Check(File.ReadAllText(file)=="raid"&&SceneCycle.Select(root,true),"updater restart retains last shown scene");
        SceneCycle.Shown(root,false,false,true);
        Check(File.ReadAllText(file)=="hall"&&SceneCycle.Select(root,false),"third genuine launch returns to raid");
      }finally{
        if(File.Exists(file))File.Delete(file);
        Directory.Delete(folder);Directory.Delete(root);
      }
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
      Check(SceneCycle.Next(null,false)&&!SceneCycle.Next("raid",false)&&SceneCycle.Next("hall",false),"ordinary launches alternate from new to hall");
      Check(SceneCycle.Next("raid",true)&&!SceneCycle.Next("hall",true),"update restart keeps scene");
      Check(HallArt.Raid.Width==1600&&HallArt.Raid.Height==900,"raid coordinates match embedded image");
      using(var baseImage=new Bitmap(1344,756))
      using(var stage=new HallScene())
      using(var a=new Bitmap(641,610))
      using(var b=new Bitmap(641,610)){
        var crop=new Rectangle(369,112,641,610);
        using(var g=Graphics.FromImage(baseImage))g.DrawImage(HallArt.Raid,SceneCycle.Stage);
        stage.Reset(baseImage,crop,1,0,0,true,true);
        Render(stage,a,.075,true);Render(stage,b,1.82,true);
        Check(Changes(a,b,new Rectangle(518,88,110,155),18)>290,"heart pulses in its own coordinate system");
        Check(Changes(a,b,new Rectangle(120,210,209,100),18)>100,"paladin casts in front of the party");
        Check(Changes(a,b,new Rectangle(308,324,224,75),14)>100,"ice cast and ground effects move");
        Check(Changes(a,b,new Rectangle(417,179,26,25),80)<35,"boss face stays intact");
        stage.Play(true);Check(stage.Running,"second scene timer starts");
        stage.Play(false);Render(stage,a,.075,false);Render(stage,b,3,false);
        Check(Changes(a,b,new Rectangle(0,0,a.Width,a.Height),1)==0,"second scene pauses without residual effects");
        stage.Reset(baseImage,crop,1,0,0,false,false);stage.Play(true);
        Check(!stage.Running,"custom image stays static");
      }
      Console.WriteLine("PASS  "+checks+" scene checks");return 0;
    }catch(Exception e){Console.Error.WriteLine(e);return 1;}
  }
}
