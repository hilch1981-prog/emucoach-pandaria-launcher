using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Drawing.Imaging;
using System.Threading.Tasks;
using System.Windows.Forms;

// Keep all work limited to this launcher. The controls and the main still
// remain painted, and the monitor and the installer keep their normal cadence.
partial class Main {
  sealed class ResourceCheck:CheckBox {
    internal string Hint;
    bool hot;
    internal ResourceCheck(){
      AccessibleName=Text="PC 최적화";AccessibleRole=AccessibleRole.CheckButton;
      FlatStyle=FlatStyle.Flat;Cursor=Cursors.Hand;Tag="home-only";TabStop=true;
      SetStyle(ControlStyles.Opaque|ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);
    }
    protected override void OnMouseEnter(EventArgs e){hot=true;Invalidate();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e){hot=false;Invalidate();base.OnMouseLeave(e);}
    protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Enter){Checked=!Checked;e.Handled=e.SuppressKeyPress=true;}else base.OnKeyDown(e);}
    protected override void OnPaint(PaintEventArgs e){
      var m=Parent as Main;
      if(m==null||m.Back==null)return;
      var g=e.Graphics;g.DrawImage(m.Back,ClientRectangle,Bounds,GraphicsUnit.Pixel);
      int d=Math.Max(12,m.S(16)),x=m.S(6),y=(Height-d)/2;
      Interior.Tick(g,new Rectangle(x,y,d,d),CheckState,Enabled,hot||Focused);
      Ui.T(g,Text,x+d+m.S(8),0,m.S(98),Height,Math.Max(11.5f,m.factor*14.5f),hot||Checked?Sand:Ivory,true);
      Ui.T(g,Hint,m.S(122),0,Width-m.S(126),Height,Math.Max(10.5f,m.factor*12.8f),Checked?Ui.Teal:Dim,false,End);
      if(Focused&&ShowFocusCues)Design.FocusRing(g,new RectangleF(1,1,Width-3,Height-3),false);
    }
  }
  ResourceCheck reduce;
  bool light,readSetting;
  string LiteFile{get{return Path.Combine(root,@"KO_Patch\launcher-light.txt");}}
  Btn bTuning;
  void BuildPerformance(){
    bTuning=Add("PC 진단 · 추천 설정","conf",1,79,592,268,43,15,"사양과 최근 부하를 보고 적용할 값을 직접 고릅니다.",OpenTuning);
    bTuning.Tag="home-only";
    reduce=new ResourceCheck();Controls.Add(reduce);
    try{
      SafeFiles.NoLinks(root,LiteFile);
      reduce.Checked=File.Exists(LiteFile)&&new FileInfo(LiteFile).Length<=12&&File.ReadAllText(LiteFile).Trim()=="on";
    }catch(IOException){}catch(UnauthorizedAccessException){}
    tips.SetToolTip(reduce,"실행을 준비하거나 서버·게임을 사용하는 동안 런처의 배경 효과를 멈추고 그림 캐시를 비웁니다.\n다른 프로그램이나 봇·AI·그래픽 설정은 건드리지 않습니다. 체크를 풀면 기존 동작으로 돌아갑니다.");
    reduce.CheckedChanged+=(s,e)=>{
      if(readSetting)return;
      try{
        SafeFiles.NoLinks(root,LiteFile);
        if(!Directory.Exists(Path.Combine(root,"Repack")))throw new IOException("먼저 서버 폴더를 연결하세요.");
        SafeFiles.Atomic(LiteFile,Encoding.ASCII.GetBytes(reduce.Checked?"on":"off"));
      }catch(Exception ex){
        readSetting=true;reduce.Checked=!reduce.Checked;readSetting=false;
        Say("PC 최적화 선택을 저장하지 못했습니다. "+ex.Message,true);
      }
      UpdateMotion();
    };
  }
  internal static bool ShouldConserve(bool opted,bool boot,bool world,bool game,bool minimized){
    return opted&&(boot||world||game||minimized);
  }
  void Conserve(bool on){
    if(reduce==null||scene==null||Back==null)return;
    bool changed=light!=on;light=on;
    if(on){
      scene.Visible=false;scene.Park();
      if(!InTab&&!hubOpen)HallArt.ReleaseIdle();
    }else if(scene.Parked&&!InTab&&WindowState!=FormWindowState.Minimized){
      scene.ResumeStill(Back,BoxAt(369,112,641,610));scene.Visible=true;
    }
    string label=on?"런처 절약 중":reduce.Checked?"시작 시 절약":"런처 절약 꺼짐";
    if(changed||label!=reduce.Hint){reduce.Hint=reduce.AccessibleDescription=label;reduce.Invalidate();}
  }
  void OpenTuning(){
    if(!Navigate())return;
    runtime.Reload(false);RefreshStatus();
    var page=new TuningPage(this);
    ShowTab(page,bCheck,()=>{runtime.Reload(false);RefreshStatus();});
  }
}
sealed partial class HallScene {
  internal bool Parked{get{return ground==null;}}
  internal int LayerBytes{get{return ground==null?0:ground.Width*ground.Height*4;}}
  internal void Park(){
    Play(false);
    if(guardian!=null){guardian.Dispose();guardian=null;}
    if(ground!=null){ground.Dispose();ground=null;}
  }
  internal void ResumeStill(Bitmap back,Rectangle area){
    if(ground==null)ground=back.Clone(area,PixelFormat.Format32bppPArgb);
    Invalidate();
  }
}
