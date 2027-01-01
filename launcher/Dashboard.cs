using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

static class Ui {
  internal static readonly Color White=Color.FromArgb(245,245,235),Quiet=Color.FromArgb(172,191,189),
    Gold=Color.FromArgb(244,202,137),Teal=Color.FromArgb(117,226,175),Red=Color.FromArgb(255,134,119),
    Accent=Color.FromArgb(234,206,160),Dark=Color.FromArgb(11,19,21),Edge=Color.FromArgb(50,65,64);
  static readonly string[] families=FontFamily.Families.Select(f=>f.Name).ToArray();
  static readonly string family=families.Contains("Pretendard")?"Pretendard":"Malgun Gothic";
  static readonly bool semibold=families.Contains("Pretendard SemiBold");
  internal static Font F(float size,bool bold=false){
    bool semi=bold&&size<19&&semibold;
    return new Font(semi?"Pretendard SemiBold":family,size,bold&&!semi?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
  }
  internal static void T(Graphics g, string value, int x, int y, int w, int h, float size, Color color, bool bold = false,
                         TextFormatFlags alignment = TextFormatFlags.Left, string face = null) {
    using (var f = face == null ? F(size, bold) : new Font(face, size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
      TextRenderer.DrawText(g, value ?? "—", f, new Rectangle(x, y, w, h), color, alignment | TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter |
                            TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.PreserveGraphicsTranslateTransform);
  }
  internal static void Rule(Graphics g, int x1, int y1, int x2, int y2, Color color) {
    using (var p = new Pen(color)) g.DrawLine(p, x1, y1, x2, y2);
  }
  internal static void Mark(Graphics g, int x, int y, float size, Color color) {
    using (var b = new SolidBrush(color)) g.FillPolygon(b, new[] { new PointF(x-size,y), new PointF(x,y-size), new PointF(x+size,y), new PointF(x,y+size) });
  }
  internal static void Dot(Graphics g, int x, int y, Color c) {
    using (var b = new SolidBrush(Color.FromArgb(30,c))) g.FillEllipse(b,x-7,y-7,14,14);
    using (var b = new SolidBrush(c)) g.FillEllipse(b,x-3.5f,y-3.5f,7,7);
  }
  internal static void Glyph(Graphics g, string name, float x, float y, float size, Color c) {
    if (string.IsNullOrEmpty(name)) return;
    var state = g.Save();
    g.TranslateTransform(x, y);
    g.ScaleTransform(size / 24, size / 24);
    g.SmoothingMode = SmoothingMode.AntiAlias;
    using (var p = new Pen(c, 1.8f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
    using (var b = new SolidBrush(c)) {
      Action<int[]> poly = q => {
        Point[] pts = new Point[q.Length / 2];
        for (int i = 0; i < pts.Length; i++) pts[i] = new Point(q[2*i],q[2*i+1]);
        g.DrawLines(p,pts);
      };
      switch (name) {
        case "info":
          g.DrawEllipse(p,2,2,20,20);g.DrawLine(p,12,11,12,17);g.FillEllipse(b,10.75f,6,2.5f,2.5f);break;
        case "up":case "down":
          if(name=="up")g.FillPolygon(b,new[]{new Point(0,17),new Point(12,4),new Point(24,17)});
          else g.FillPolygon(b,new[]{new Point(0,7),new Point(12,20),new Point(24,7)});break;
        case "tick":p.Width=2.6f;poly(new[]{5,12,10,17,19,7});break;
        case "x":poly(new[]{6,6,18,18});poly(new[]{6,18,18,6});break;
        case "undo":g.DrawArc(p,3,3,18,18,-139,278);poly(new[]{5,2,5,8,11,8});break;
        case "account":
          g.DrawEllipse(p,2,2,20,20);g.DrawEllipse(p,8.5f,6,7,7);g.DrawArc(p,5,15,14,10,202,136);break;
        case "lock":case "lockok":
          using(var rim=Pal.Round(new RectangleF(4,10,16,12),4))g.DrawPath(p,rim);
          g.DrawArc(p,7,2,10,11,180,180);g.DrawLine(p,7,7,7,10);g.DrawLine(p,17,7,17,10);
          if(name=="lock")g.DrawLine(p,12,15,12,17);else poly(new[]{8,16,11,19,16,13});break;
        case "eye":case "hide":
          g.DrawBezier(p,2,12,7,2,17,2,22,12);g.DrawBezier(p,2,12,7,22,17,22,22,12);
          g.DrawEllipse(p,8.5f,8.5f,7,7);if(name=="hide")g.DrawLine(p,3,3,21,21);break;
        case "crown":poly(new[]{3,6,8,11,12,4,16,11,21,6,19,17,5,17,3,6});poly(new[]{6,21,18,21});break;
        case "magnify":g.DrawEllipse(p,3,3,14,14);g.DrawLine(p,15,15,21,21);break;
        case "server":
          for(int i=4;i<=14;i+=10){
            using(var rim=Pal.Round(new RectangleF(2,i,20,7),4))g.DrawPath(p,rim);
            g.FillEllipse(b,16,i+2,3,3);
          }break;
        case "chain":
          g.DrawLine(p,8,16,16,8);g.DrawArc(p,12,2,10,10,-135,180);g.DrawArc(p,2,12,10,10,45,180);
          g.DrawLine(p,3.5f,13.5f,7,10);g.DrawLine(p,10.5f,20.5f,14,17);
          g.DrawLine(p,10,7,13.5f,3.5f);g.DrawLine(p,17,14,20.5f,10.5f);break;
        case "controller":
          g.DrawBezier(p,8,6,2,2,-1,29,6,18);g.DrawBezier(p,16,6,22,2,25,29,18,18);
          poly(new[]{6,18,8,16,16,16,18,18});g.DrawLine(p,8,6,16,6);
          g.DrawLine(p,6,11,10,11);g.DrawLine(p,8,9,8,13);g.FillEllipse(b,14,11,2,2);g.FillEllipse(b,17,9,2,2);break;
        case "home":
          poly(new[]{3,11,12,3,21,11,21,21,3,21,3,11});poly(new[]{9,21,9,13,15,13,15,21});break;
        case "people":
          g.DrawEllipse(p,5,3,8,8);g.DrawArc(p,2,14,14,12,185,170);g.DrawArc(p,13,3,6,8,-65,130);
          g.DrawArc(p,10,14,12,12,-75,70);break;
        case "gear":
          var pts=Enumerable.Range(0,32).Select(i=>{
            var a=i*Math.PI/16.0+Math.PI/32;float rad=i%4<2?10.4f:8.2f;
            return new PointF(12+rad*(float)Math.Cos(a),12+rad*(float)Math.Sin(a));
          }).ToArray();
          g.DrawPolygon(p,pts);g.DrawEllipse(p,8.4f,8.4f,7.2f,7.2f);break;
        case "refresh":
          g.DrawArc(p,3,3,18,18,-168,131);g.DrawArc(p,3,3,18,18,12,131);
          poly(new[]{19,3,19,8,14,8});poly(new[]{5,21,5,16,10,16});break;
        case "bot":
          using(var path=Pal.Round(new RectangleF(3,7,18,14),6))g.DrawPath(p,path);
          g.DrawLine(p,12,3,12,7);g.DrawLine(p,10,3,14,3);g.DrawLine(p,8,12,8,15);g.DrawLine(p,16,12,16,15);
          g.DrawLine(p,1,13,3,13);g.DrawLine(p,21,13,23,13);break;
        case "chat":
          using(var path=Pal.Round(new RectangleF(2,4,20,15),9))g.DrawPath(p,path);
          poly(new[]{7,19,5,22,12,19});g.FillEllipse(b,7,10,2,2);g.FillEllipse(b,11,10,2,2);g.FillEllipse(b,15,10,2,2);break;
        case "ai":
          poly(new[]{11,2,13,9,20,11,13,13,11,21,8,13,2,11,8,9,11,2});
          g.DrawLine(p,20,2,20,6);g.DrawLine(p,18,4,22,4);break;
        case "back":
          poly(new[]{14,4,6,12,14,20});g.DrawLine(p,6,12,22,12);break;
        case "get":
          g.DrawLine(p,12,3,12,15);poly(new[]{7,10,12,15,17,10});poly(new[]{3,16,3,21,21,21,21,16});break;
        case "db":
          g.DrawEllipse(p,4,3,16,6); g.DrawLine(p,4,6,4,18); g.DrawLine(p,20,6,20,18);
          g.DrawArc(p,4,9,16,6,0,180); g.DrawArc(p,4,15,16,6,0,180); break;
        case "auth":
          poly(new[]{12,2,20,5,20,12,18,17,12,22,6,17,4,12,4,5,12,2}); poly(new[]{8,12,11,15,16,9}); break;
        case "world":
          g.DrawEllipse(p,2,2,20,20); g.DrawEllipse(p,8,2,8,20); g.DrawLine(p,3,12,21,12); break;
        case "ok":
          g.DrawEllipse(p,2,2,20,20); poly(new[]{7,12,11,16,17,9}); break;
        case "map":
          poly(new[]{2,6,9,3,15,6,22,3,22,18,15,21,9,18,2,21,2,6}); g.DrawLine(p,9,3,9,18); g.DrawLine(p,15,6,15,21); break;
        case "log":
          poly(new[]{5,3,15,3,20,8,20,21,5,21,5,3}); poly(new[]{15,3,15,8,20,8}); g.DrawLine(p,9,12,16,12); g.DrawLine(p,9,16,15,16); break;
        case "check":
          g.DrawEllipse(p,3,3,14,14); g.DrawLine(p,15,15,21,21); poly(new[]{7,10,9,12,13,8}); break;
        case "gm":
          g.DrawEllipse(p,5,3,8,8); g.DrawArc(p,2,14,14,12,180,160); g.DrawLine(p,19,9,19,15); g.DrawLine(p,16,12,22,12); break;
        case "conf":
          g.DrawLine(p,3,7,8,7);g.DrawEllipse(p,8,4,6,6);g.DrawLine(p,14,7,21,7);
          g.DrawLine(p,3,17,12,17);g.DrawEllipse(p,12,14,6,6);g.DrawLine(p,18,17,21,17);break;
        case "folder":
          poly(new[]{2,6,2,4,10,4,13,7,22,7,22,20,2,20,2,6});g.DrawLine(p,3,10,21,10);break;
        case "pc":
          g.DrawRectangle(p,2,4,20,13);g.DrawLine(p,12,17,12,21);g.DrawLine(p,8,21,16,21);break;
        case "power":
          p.Width=2.2f; g.DrawArc(p,3,4,18,18,-60,300);g.DrawLine(p,12,2,12,11);break;
        case "play":
          g.FillPolygon(b,new[]{new Point(6,3),new Point(21,12),new Point(6,21)});break;
        case "stop":
          using (var path = Pal.Round(new RectangleF(5,5,14,14), 4)) g.FillPath(b,path);break;
        case "file":
          g.DrawRectangle(p,2,4,20,16); poly(new[]{6,9,9,12,6,15});g.DrawLine(p,12,15,17,15);break;
      }
    }
    g.Restore(state);
  }
}

sealed class Btn : Button {
  public int Kind;
  internal bool TabFace,Bare;
  internal string glyph;
  bool hot,down;
  float heat;
  System.Windows.Forms.Timer fade;
  long lastTick;
  bool working;
  public bool Working {
    get{return working;}
    set{if(working==value)return;working=value;Invalidate();Motion();}
  }
  void Motion(){
    float target=hot&&Enabled?1f:0f;
    if(!VisualMotion.Enabled){heat=target;Invalidate();return;}
    if(fade==null){
      fade=new System.Windows.Forms.Timer{Interval=16};
      fade.Tick+=(s,e)=>{
        long now=Stopwatch.GetTimestamp();
        float dt=(float)(now-lastTick)/Stopwatch.Frequency;lastTick=now;
        float to=hot&&Enabled?1f:0f;
        heat+=Math.Sign(to-heat)*Math.Min(Math.Abs(to-heat),dt*(hot?11:8));
        Invalidate();
        if(Math.Abs(heat-to)<.003f&&!working)fade.Stop();
      };
    }
    if(!fade.Enabled){lastTick=Stopwatch.GetTimestamp();fade.Start();}
  }
  protected override void Dispose(bool disposing){if(disposing&&fade!=null){fade.Dispose();fade=null;}base.Dispose(disposing);}
  protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
  protected override void OnLostFocus(EventArgs e){down=false;base.OnLostFocus(e);Invalidate();}
  protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)down=false;base.OnMouseCaptureChanged(e);Invalidate();}
  protected override void OnEnabledChanged(EventArgs e){if(!Enabled){down=hot=false;heat=0;}base.OnEnabledChanged(e);Invalidate();}
  protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Space||e.KeyCode==Keys.Enter){down=true;Refresh();}base.OnKeyDown(e);}
  protected override void OnKeyUp(KeyEventArgs e){down=false;Invalidate();base.OnKeyUp(e);}
  protected override void OnClick(EventArgs e){
    if(!Enabled||working)return;
    down=true;Refresh();
    try{base.OnClick(e);}finally{down=false;if(!IsDisposed)Invalidate();}
  }
  internal Btn(string text, string icon, int kind, Rectangle rect, float px, EventHandler action) {
    Text = text;
    glyph = icon;
    Kind = kind;
    Name = "action_" + icon;
    Bounds = rect;
    Font = Ui.F(px, kind != 3);
    Cursor = Cursors.Hand;
    Click += action;
    SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque, true);
    FlatStyle = FlatStyle.Flat;
    FlatAppearance.BorderSize = 0;
    BackColor = Ui.Dark;
  }
  protected override void OnMouseEnter(EventArgs e) { hot=true;Motion();base.OnMouseEnter(e); }
  protected override void OnMouseLeave(EventArgs e) { hot=down=false;Motion();base.OnMouseLeave(e); }
  protected override void OnMouseDown(MouseEventArgs e) { down=e.Button==MouseButtons.Left;Invalidate();base.OnMouseDown(e); }
  protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
  protected override void OnPaint(PaintEventArgs e) {
    Graphics g = e.Graphics;
    g.SmoothingMode = SmoothingMode.AntiAlias;
    var form=FindForm();
    if(form is Studio){Interior.Button(g,this,glyph,heat,down,Focused&&ShowFocusCues,working);return;}
    var main = form as Main;
    if (main != null && main.Back != null) g.DrawImage(main.Back, ClientRectangle, new Rectangle(Location, Size), GraphicsUnit.Pixel);
    else g.Clear(BackColor);
    if(main!=null&&main.DrawCommand(this,g,glyph,heat,down,Focused&&ShowFocusCues,working))return;
    bool primary = Kind == 0 && Enabled;
    Color fg = !Enabled ? working?Ui.Accent:Color.FromArgb(138,156,173) : primary ? Color.FromArgb(37,26,9) : (glyph == "stop" && hot) ? Ui.Red : Design.Mix(Kind==3?Design.Clear:Ui.White,Ui.Gold,heat);
    Design.ButtonFace(g,Width,Height,Kind,Enabled,heat,down,Focused&&ShowFocusCues);
    var flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
    int w = TextRenderer.MeasureText(g, Text, Font, Size.Empty, flags).Width;
    int sz = Kind == 0 || Kind==4 ? 22 : Kind==1?20:17;
    int pad = Kind < 2 || Kind==4 ? 10 : 7;
    int x = (Width - w - sz - pad) / 2, dy = down ? 1 : 0;
    if(working)VisualMotion.Spinner(g,x,(Height-sz)/2,sz,Ui.Accent);
    else Ui.Glyph(g,glyph,x,(Height-sz)/2+dy,sz,!Enabled||primary||Kind==1?fg:Design.Mix(Kind==4?Ui.Accent:Ui.Quiet,Ui.Gold,heat));
    TextRenderer.DrawText(g, Text, Font, new Rectangle(x + sz + pad, dy, w+3, Height), fg, flags | TextFormatFlags.VerticalCenter);
  }
}

partial class Main {
  public Bitmap Back;
  Btn bServer, bStop, bGame, bCheck, bAccount, bMap, bHub, bGuide, bUpdates;
  readonly ToolTip tips = new ToolTip { InitialDelay = 400, AutoPopDelay = 10000, ReshowDelay = 150 };
  bool checkingGame;
  string currentStage, clientStatus;
  bool clientReady;
  DateTime nextClientRead;
  readonly string[] metrics = { "서버 유형", "최고 레벨", "처치 경험치", "봇 설정", "AI 대화" };

  Btn Add(string label, string icon, int kind, int x, int y, int w, int h, int font, string tip, Action act) {
    var button = new Btn(label, icon, kind, new Rectangle(x,y,w,h), font, (s,e) => act());
    tips.SetToolTip(button,tip);
    Controls.Add(button);
    return button;
  }

  void SetUp() {
    Text = "판다리아 통합 런처 "+LauncherUpdate.Label;
    AutoScaleMode = AutoScaleMode.None;
    FormBorderStyle = FormBorderStyle.None;
    MaximizeBox = MinimizeBox = true;
    ClientSize = HomeSize(Screen.FromPoint(Cursor.Position).WorkingArea);
    StartPosition = FormStartPosition.CenterScreen;
    AutoScaleMode = AutoScaleMode.None;
    DoubleBuffered = true;
    KeyPreview = true;
    BackColor = Ui.Dark;
    try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch {}
    LiveControls();
    bServer=Add("서버 켜기","power",1,79,504,268,44,18,"DB, 로그인 서버, 월드 서버를 차례로 시작합니다.",()=>OpenAfterCheck(false));
    bStop=Add("서버 끄기","stop",1,79,504,268,44,18,"저장을 요청하고 월드, 로그인 서버, DB 순으로 종료합니다.",StopServer);
    bGame=Add("게임 시작","play",0,77,431,272,62,23,"데이터베이스, 로그인, 월드 서버가 준비되면 게임을 시작할 수 있습니다.",()=>OpenAfterCheck(true));
    bRealm=Add("접속 서버","world",1,79,553,268,40,15,"접속 주소 변경  /  내 서버 초대",RealmMenu);
    bRealm.Tag="home-only";ReadRealm(true);
    bCommunity=Add("통합 채팅","chat",4,321,23,100,88,15,"통합 채팅 설정  Ctrl+J",ChatDialog);
    bHome=Add("홈","home",4,430,25,74,86,15,"서버와 PC 상태 새로 확인  Alt+Home",RefreshHome);
    bHub=Add("간편 설치","get",4,507,25,100,86,15,"설치 위치를 자동으로 찾고 필요한 항목만 적용합니다.  Ctrl+I",()=>OpenHub(0));
    bAccount=Add("계정 생성","people",4,608,25,100,86,15,"일반 계정 생성 또는 기존 계정의 GM 권한 관리  Ctrl+N",ManageAccount);
    bMap=Add("실시간 지도","map",4,710,25,109,86,15,"접속 중인 유저와 봇의 위치를 확인합니다.  Ctrl+M",OpenMap);
    bCheck=Add("설정 및 관리","gear",4,822,25,112,86,15,"월드 설정, 배경 움직임, 서버 점검과 로그",OpenTools);
    bUpdates=Add("자동 업데이트","refresh",5,951,8,207,35,14,"정식 버전을 자동으로 확인합니다.  Ctrl+U",()=>OpenHub(6));
    bGuide=Add("사용 안내","log",5,1164,8,74,35,14,"설치와 접속 방법, 백업과 복구 안내  F1",()=>OpenHub(5));
    BuildHome();
    KeyDown += (o,e) => {
      if(e.Control&&e.KeyCode==Keys.J&&bCommunity.Enabled)ChatDialog();
      else if (e.Alt&&e.KeyCode==Keys.Home)RefreshHome();
      else if (e.KeyCode == Keys.F5) OpenDiagnostics(false);
      else if (e.KeyCode == Keys.F1) OpenHub(5);
      else if(e.Control && e.KeyCode == Keys.I)OpenHub(0);
      else if (e.Control && e.KeyCode == Keys.N) ManageAccount();
      else if (e.Control && e.KeyCode == Keys.U) OpenHub(6);
      else if (e.Control && e.KeyCode == Keys.M) OpenMap();
      else if (e.Control && e.KeyCode == Keys.L) OpenDiagnostics(true);
      else return;
      e.Handled = true;
      e.SuppressKeyPress = true;
    };
  }
  void Buttons() {
    ReadRealm(false);
    bool idle = phase == 0&&!opening, ok = GameOnline;
    if(bRealm!=null)bRealm.Enabled=idle&&!prompting&&!switching&&!releaseWriting&&!hubOpen;
    currentStage = phase == 3 ? WorldStage() : null;
    if (!ok) nextClientRead=DateTime.MinValue;
    if (ok && DateTime.UtcNow >= nextClientRead) {
      clientStatus = ClientLine(true,out clientReady);
      nextClientRead = DateTime.UtcNow.AddSeconds(5);
    }
    bServer.Enabled = idle && !runtime.Ready;
    bServer.Text = opening?"확인 중":starting ? "시작 중" : runtime.Ready ? "실행 중" : "서버 켜기";
    bStop.Enabled = phase == 9 || (idle && runtime.Busy && !runtime.Conflict && !runtime.All.Any(x => x.State == ServiceState.Starting));
    bStop.Text = phase == 9 ? "종료 취소" : stopping ? "종료 중" : "서버 끄기";
    bool showStop=runtime.Ready||stopping||phase==9;
    bServer.Visible=!InTab&&!showStop;bStop.Visible=!InTab&&(showStop||runtime.Busy&&!starting);
    // If only some services are running, keep both recovery actions available.
    PlacePower(!showStop&&runtime.Busy&&!starting);
    bHome.Enabled=idle;
    bAccount.Enabled=bCheck.Enabled=bMap.Enabled=bHub.Enabled=bGuide.Enabled=bUpdates.Enabled=idle;
    bCommunity.Enabled=idle&&!releaseWriting&&!switching;
    bGame.Enabled=idle&&remoteRealm!=null&&(ok||RemoteChosen)&&!prompting&&!switching&&!releaseWriting&&!hubOpen&&!recoveryRequired;
    bGame.AccessibleDescription=RemoteChosen?"내 서버를 켜지 않고 다른 서버 설정으로 실행합니다.":bGame.Enabled?"설치 파일을 확인하고 게임을 실행합니다.":
      recoveryRequired?"업데이트 복구 상태를 확인하세요.":playGate.Hint??"서버 켜기를 누르고 세 서버가 준비될 때까지 기다리세요.";
    if(bTuning!=null)bTuning.Enabled=idle;
    bGame.Working=opening&&checkingGame;
    bServer.Working=starting||(opening&&!checkingGame);bStop.Working=stopping&&phase!=9;
    if(healthCard!=null)healthCard.Enabled=idle;
    foreach(var link in links)if(link!=null)link.Enabled=idle;
    bGame.Text=bGame.Working?"확인 중":RemoteChosen?"게임 시작":ok&&playGate.NeedsConsent?"실행 확인":ok&&client==null?"게임 찾기":"게임 시작";
    bGame.AccessibleName=bGame.Text;
    int sk=1,gk=0;
    if(bServer.Kind!=sk){bServer.Kind=sk;bServer.Invalidate();}
    if(bGame.Kind!=gk){bGame.Kind=gk;bGame.Invalidate();}
  }

  static void Fill(Graphics g, Rectangle r, Color c) { using (var b = new SolidBrush(c)) g.FillRectangle(b,r); }
  static void Fade(Graphics g, Rectangle rect, Color a, Color b, float angle) {
    using (var brush = new LinearGradientBrush(rect, a, b, angle)) g.FillRectangle(brush,rect);
  }
  string ArtChoice{get{return Path.Combine(root,"KO_Patch","launcher-art.txt");}}
  bool Landscape{
    get{
      if(!File.Exists(bgFile))return true;
      try{SafeFiles.NoLinks(root,ArtChoice);
        return File.Exists(ArtChoice)&&new FileInfo(ArtChoice).Length<25&&File.ReadAllText(ArtChoice).Trim()=="valley";
      }catch{return false;}
    }
  }
  void SwitchArt(){
    try{
      SafeFiles.NoLinks(root,ArtChoice);
      SafeFiles.Atomic(ArtChoice,Encoding.UTF8.GetBytes(Landscape?"custom":"valley"));
      MakeBack();Invalidate(true);
    }catch(Exception e){Say("배경 변경 실패   "+e.Message,true);}
  }
  Reader playerReader;
  int countedPid;
  DateTime countedSince;
  void DropPlayers(){
    if(playerReader!=null)playerReader.Dispose();
    playerReader=null;
  }
  void TrackPlayers(){
    var world=runtime.World;
    if(!world.Ready||runtime.WorldProblem!=null){DropPlayers();return;}
    if(playerReader!=null && countedPid==world.Pid && countedSince==world.Since)return;
    DropPlayers();
    countedPid=world.Pid;countedSince=world.Since;
    playerReader=new Reader(runtime.Repack,countedPid);
  }
  internal static string PlayerText(bool off,Snap snapshot,DateTime now){
    if(off||snapshot!=null&&snapshot.Off)return "서버 꺼짐";
    if(snapshot==null||snapshot.Checking)return "접속 확인 중";
    if(snapshot.Unverified)return "접속 미확인";
    if(!snapshot.Ok||snapshot.Stale(now))return "조회 실패";
    return "접속자 "+snapshot.Players.ToString("N0")+"명";
  }
  Snap OnlineSample {
    get {
      var sample=playerReader!=null&&runtime.World.Pid==countedPid&&runtime.World.Since==countedSince?playerReader.Last:null;
      return Roster.ForWorld(runtime,playGate,sample);
    }
  }
  internal static string BotText(bool off,Snap snapshot,DateTime now){
    if(off||snapshot!=null&&snapshot.Off)return "접속 봇  ·  서버 꺼짐";
    if(snapshot==null||snapshot.Checking)return "접속 봇 확인 중";
    if(snapshot.Unverified)return "접속 봇 미확인";
    if(!snapshot.Ok||snapshot.Stale(now))return "접속 봇 조회 실패";
    return "접속 봇 "+snapshot.All.Count(e=>e.Bot).ToString("N0")+"명";
  }
  string OnlineText { get {return runtime.World.Off&&runtime.Busy?"월드 꺼짐":PlayerText(runtime.World.Off,OnlineSample,DateTime.UtcNow);} }
  string OnlineBots {
    get {
      if(runtime.Issue!=null)return "접속 봇 확인 불가";
      return BotText(runtime.World.Off,OnlineSample,DateTime.UtcNow);
    }
  }
  static string Clock(TimeSpan time) {
    if (time.TotalSeconds < 0) return "00:00:00";
    return ((int)time.TotalHours).ToString("00") + ":" + time.Minutes.ToString("00") + ":" + time.Seconds.ToString("00");
  }
  protected override void OnPaint(PaintEventArgs e) {
    if (Back == null || runtime == null) return;
    Graphics g = e.Graphics;
    g.DrawImageUnscaled(Back,0,0);
    g.SmoothingMode = SmoothingMode.AntiAlias;
    PaintHome(g);
    if(InTab)return;
    string title, text;
    Color tone = Ui.Quiet;
    if (starting) {
      title = phase + " / 3     " + runtime.All[phase-1].Name + " 시작 중     " + Clock(DateTime.UtcNow-since);
      text = doubleSince>=0 ? "월드 프로세스 두 개를 감지했습니다. 실행 상태를 다시 확인합니다." : phase == 3 ? (Seconds>600?"최근 월드 파일 읽기 확인  ·  접속 준비 대기 중":currentStage)
                        : "포트와 실행 파일을 확인한 뒤 다음 단계로 넘어갑니다.";
      tone = Ui.Gold;
    } else if (phase == 9) {
      title = SaveStatus;
      text = "서버를 계속 사용하려면 종료 취소를 누르세요.";
      tone = Ui.Gold;
    } else if (stopping) {
      title = phase == 10 ? "월드 종료 대기  ·  "+Clock(DateTime.UtcNow-since) : phase == 11 ? "로그인 서버 종료 중" : "데이터베이스 종료 중";
      text = phase!=10?"서비스가 순서대로 종료될 때까지 런처를 열어 두세요.":
        stopMarker?"종료 기록 확인 · 프로세스가 끝날 때까지 기다려 주세요.":
        runtime.World.State==ServiceState.Starting?"월드 포트 닫힘  ·  종료 확인 전까지 DB를 유지합니다.":
        Seconds>180?"월드 종료 대기를 연장했습니다. 창을 닫지 마세요.":
        Seconds>=30?"콘솔에서 글자를 선택했다면 Esc로 해제하세요. 창은 닫지 마세요.":
        "콘솔 창을 닫지 마세요. 월드가 꺼진 뒤 로그인 서버와 DB를 종료합니다.";
      tone = Ui.Gold;
    } else if (RemoteChosen&&!recoveryRequired&&!noteBad) {
      title="다른 서버 선택됨";
      text=remoteRealm+"\n내 서버를 켜지 않아도 됩니다.";
      tone=Ui.Gold;
    } else if (runtime.Issue != null || (noteBad && notice != null)) {
      title = runtime.Conflict ? "실행 상태를 확인하세요" : "점검이 필요합니다";
      text = runtime.Issue ?? notice;
      tone = Ui.Red;
    } else if (recoveryRequired) {
      title = "업데이트 복구 확인";
      text = "자동 업데이트에서 백업과 적용 기록을 확인하세요.";
      tone = Ui.Red;
    } else if (runtime.Ready&&!GameOnline) {
      title = playGate.Unavailable?"접속 준비 확인 불가":"접속 준비 확인 중";
      text = playGate.Hint??"모든 서버가 준비되면 게임 시작이 활성화됩니다.";
      tone = playGate.Unavailable?Ui.Red:Ui.Gold;
    } else if (GameOnline&&playGate.NeedsConsent) {
      title="월드 응답 확인 불가";
      text="F5에서 상태를 다시 확인하거나 ‘실행 확인’을 누르세요.";
      tone=Ui.Gold;
    } else if (GameOnline) {
      title = clientReady?"게임 접속 준비 완료":"접속 설정 확인";
      tone = clientReady?Ui.Teal:Ui.Gold;
      text = clientStatus;
    } else if (runtime.Busy) {
      title = runtime.All.Any(x => x.State == ServiceState.Starting) ? "서버가 준비 중입니다" : "일부 서버가 꺼져 있습니다";
      text = runtime.All.Any(x=>x.State==ServiceState.Starting)?"모든 서버가 준비되면 게임 시작이 활성화됩니다.":"서버 켜기를 눌러 나머지 서비스를 시작하세요.";
      tone = Ui.Gold;
    } else {
      title = "서버 대기 중";
      text = client==null?"간편 설치에서 게임을 연결해 주세요.":"‘서버 켜기’를 누르세요. 준비가 끝나면\n‘게임 시작’이 활성화됩니다.";
    }
    if (!noteBad && notice != null && DateTime.UtcNow < until && phase == 0 && runtime.Issue == null &&
        (!runtime.Ready||GameOnline)&&!recoveryRequired) text = notice;
    ActionMessage(g,title,text,tone);
  }
  string WorldStage() {
    const string fallback = "월드 데이터를 읽고 있습니다. 자세한 진행 상황은 서버 로그에서 확인하세요.";
    try {
      string path = Path.Combine(runtime.Repack,"Server.log");
      if (!File.Exists(path) || File.GetLastWriteTimeUtc(path) < since.AddSeconds(-3))
        return Seconds<8?"월드 서버를 시작하고 있습니다.":"월드 콘솔에서 입력을 요청하는지 확인하세요.";
      string tail = DiagnosticsWin.Tail(path, 8192);
      if(runtime.WorldAsksAi&&tail.IndexOf("Setting up playerbot system",StringComparison.OrdinalIgnoreCase)>=0&&
         tail.IndexOf("World initialized in",StringComparison.OrdinalIgnoreCase)<0)return AiStartup.Hint;
      var parts = new[] {
        new[] { "World initialized in", "월드 초기화를 마쳤습니다. 접속 포트를 확인하고 있습니다." },
        new[] { "Loading black market", "경매와 도전 과제 정보를 불러오고 있습니다." },
        new[] { "Initialize AuctionHouseBot", "경매장 봇을 준비하고 있습니다." },
        new[] { "Starting Map System", "지도와 전장, 이벤트를 준비하고 있습니다." },
        new[] { "Loading Battle Pet", "전투 애완동물과 도감 정보를 불러오고 있습니다." },
        new[] { "Loading SmartAI", "NPC 행동 스크립트를 읽고 있습니다." },
        new[] { "Initializing Embedded LLM", "봇 대화 모델을 불러오고 있습니다." },
        new[] { "Loading Creature Text", "NPC 대사와 번역을 읽고 있습니다." },
        new[] { "Loading Quest", "퀘스트 정보를 불러오고 있습니다." },
        new[] { "Loading Localization", "한글 이름과 번역 데이터를 불러오고 있습니다." }
      };
      foreach (var a in parts) if (tail.IndexOf(a[0],StringComparison.OrdinalIgnoreCase) >= 0) return a[1];
    } catch (IOException) {} catch (UnauthorizedAccessException) {}
    return fallback;
  }
  string ClientLine(bool compact,out bool ready) {
    ready=false;
    if (client == null || !File.Exists(client)) return "간편 설치의 ‘게임 받기’에서 게임을 설치하거나 연결하세요.";
    string address;
    bool valid=Is548(client);
    try{
      var link=GameConnection.Read(client);
      ready=valid&&link.Local(runtime.Auth.Port);
      address=link.Summary(runtime.Auth.Port);
    }catch(Exception){address="접속 설정 확인 불가";}
    if(compact){
      if(!valid)return "빌드 미확인 · 간편 설치에서 게임을 다시 선택하세요.";
      return ready?"게임 연결 설정 확인  ·  빌드 18414\n"+address:address;
    }
    return Path.GetFileName(client) + "   ·   " + (valid ? "빌드 18414" : "빌드 미확인") + "   ·   " + address;
  }
  // Only fixed labels, numbers and measured state. No paths, account names,
  // arbitrary error messages, log content, server names or addresses.
  string launchedGame;
  DateTime gameRequested;
  string SupportSummary() {string hint,display;return ConnectionOverview(out hint,out display);}
  string ConnectionOverview(out string guidance,out string display) {
    guidance=null;
    var text = new StringBuilder();
    text.AppendLine("통합 런처 "+LauncherUpdate.Label+"  ·  "+DateTime.Now.ToString("MM/dd HH:mm:ss"));
    foreach (var service in runtime.All) {
      string port = runtime.Problem == null ? " "+service.Port+"번" : " 포트 미확인";
      text.AppendLine(service.Name+port+"  ·  "+(service==runtime.World&&(playGate.Silent(runtime)||playGate.NeedsConsent||playGate.Warming)?"포트 열림 · 응답 확인 필요":service.Label)+(service.Duplicate?" (서로 다른 두 프로세스 확인)":""));
    }
    string route = playGate.AdvertisedPort>0 ? playGate.AdvertisedPort+"번"+
      (playGate.AdvertisedPort==runtime.World.Port?" (월드 일치)":" (월드와 다름)") :
      playGate.AdvertisedPort<0?"외부 주소 · 포트 비교 제외":"미확인";
    text.AppendLine("서버 목록  ·  "+route);
    text.AppendLine("게임 시작  ·  "+(GameOnline?(playGate.NeedsConsent?"월드 응답 미확인":"서버 준비 완료"):playGate.Unavailable?"준비 확인 불가":runtime.Ready||starting?"준비 확인 중":"대기"));
    if(playGate.Silent(runtime)||playGate.Warming||playGate.NeedsConsent)text.AppendLine(playGate.Hint??"월드 응답 미확인 · F5 → 월드 지연 조회");
    string game="파일 미확인",profile=null,localProfile=null;
    try {
      if (client != null && File.Exists(client)) {
        game=Is548(client)?"빌드 18414":"빌드 미확인";
        var link=GameConnection.Read(client);
        int port=runtime.Problem==null?runtime.Auth.Port:0;
        localProfile=link.RouteReport(port,true);
        profile=link.RouteReport(port);
        game+="  ·  "+(runtime.Problem!=null?"주소 미확인":link.Local(runtime.Auth.Port)?"이 PC로 설정":link.CanFix(runtime.Auth.Port)?"접속 주소 변경 예정":"접속 주소 점검 필요");
      }
    } catch (Exception) { game+="  ·  설정 확인 불가"; }
    text.AppendLine("게임 설정  ·  "+game);
    if(profile!=null)text.AppendLine(profile+GameConnection.AuxiliaryReport(client,runtime.Problem==null?runtime.Auth.Port:0));
    if (Is548(client)) {
      text.AppendLine("선택 파일  ·  "+GameBinary.Summary(client));
      int running;
      text.AppendLine("실행 확인  ·  "+Language.RunningSummary(client,out running));
      var since=runtime.Auth.Since;
      if (gameRequested>since&&ServerFiles.SamePath(client,launchedGame))since=gameRequested;
      var trace=LoginTrace.Read(client,DateTime.Now,since,runtime.Problem==null?runtime.Auth.Port:0);
      text.AppendLine(trace.Report());
      var nowConnected=TcpOwners.AtCheck(running,runtime.Auth,runtime.World);
      if(nowConnected!=null)text.AppendLine(nowConnected);
      guidance=trace.Advice()+Environment.NewLine+
        "선택한 게임 폴더의 최근 15분 기록입니다. 서버 준비만으로 로그인 성공을 확인할 수 없습니다.";
    }
    if(startupExit!=null)text.AppendLine(startupExit);
    // The on-screen address must never be part of the copy-to-support value.
    string masked=text.ToString();
    display=profile==null?masked:masked.Replace(profile,localProfile);
    return masked;
  }
  string DiagnosticText(out string support) {
    if (phase == 0) runtime.Reload(true);
    runtime.Poll();
    ObservePlay();
    if (phase == 0 && !noteBad) notice = null;
    Buttons();
    Invalidate();
    var b = new StringBuilder();
    b.AppendLine("[ 접속 점검 ]");
    string guidance,display;
    support=ConnectionOverview(out guidance,out display);
    b.Append(display);
    if(guidance!=null)b.AppendLine(guidance);
    if (runtime.World.Duplicate) b.AppendLine(runtime.World.Detail);
    if (startupExit!=null)b.AppendLine("위쪽 목록의 ‘최근 월드 종료 기록’에서 종료 코드와 충돌 기록을 확인하세요.");
    if (playGate.AdvertisedPort>0 && playGate.AdvertisedPort!=runtime.World.Port)
      b.AppendLine("서버를 정상 종료하고 다시 켜세요. 로컬 단일 서버는 포트를 맞출지 확인합니다.");
    else if (!GameOnline && playGate.Hint!=null)b.AppendLine(playGate.Hint);
    b.AppendLine("로그인할 때는 런처 ‘계정 생성’에서 만든 아이디와 비밀번호를 사용하세요.");
    b.AppendLine("게임 폴더를 바꾸려면 게임을 닫고 ‘게임 설정’에서 선택한 뒤 ‘연결 저장’을 누르세요.");
    b.AppendLine();
    b.AppendLine("[ 게임과 부하 ]");
    bool linked;
    b.AppendLine(ClientLine(false,out linked));
    var people=OnlineSample;
    string counts=PlayerText(runtime.World.Off,people,DateTime.UtcNow);
    if(people.Unverified)counts+="   ·   월드 응답 미확인으로 유저·봇 인원 표시를 보류합니다.";
    if(FieldReport.Fresh(people,DateTime.UtcNow))
      counts+="   ·   접속 중인 봇 "+people.All.Count(p=>p.Bot)+"명";
    b.AppendLine(counts);
    if(runtime.Problem==null)b.AppendLine("저장된 설정    맵 처리 스레드 "+runtime.Get(MapWorkers.Key)+"개    ·    봇 "+runtime.Get(MapWorkers.Bots)+"명");
    var measure=view.Data;
    if(measure.At>0&&LoadSampler.Now-measure.At<=7&&new LiveWorld(runtime,savedState).Same(measure.World)){
      b.AppendLine("PC    CPU "+Health.Percent(measure.Cpu,measure.CpuPending)+"    ·    RAM "+Health.Percent(measure.Ram)+"    ·    "+view.ModelLine);
      if(runtime.World.Ready)b.AppendLine("월드 프로세스    전체 CPU 중 "+Health.Percent(measure.WorldCpu,measure.WorldPending)+"   ·   전체 RAM 중 "+Health.Percent(measure.WorldRam,measure.WorldPending));
    }else b.AppendLine("현재 부하    측정값 확인 중 또는 확인 불가");
    b.AppendLine("접속이 느리면 ‘월드 지연 조회’로 서버의 처리 시간을 비교하세요. 게임 화면과 네트워크 지연은 측정하지 않습니다.");
    b.AppendLine("서버가 막 켜졌다면 봇 접속 수가 안정된 뒤 다시 확인하세요. 봇 인원은 메인의 봇 설정에서, AI 대화는 월드 설정에서 조정합니다.");
    b.AppendLine();
    b.AppendLine("서버 폴더    " + root);
    b.AppendLine();
    b.AppendLine("[ 월드 실행 파일 ]");
    b.AppendLine("Repack\\" + ServerFiles.World + "    ·    " + (runtime.WorldProblem ?? "8.1 종료 수정본  ·  SHA-256 일치"));
    b.AppendLine("기준값    " + ServerFiles.PatchedHash);
    if (runtime.WorldProblem != null && File.Exists(runtime.World.PathName)) {
      try { b.AppendLine("실제값    " + ServerFiles.Hash(runtime.World.PathName)); } catch (IOException) {}
    }
    b.AppendLine();
    b.AppendLine("[ 서비스와 포트 ]");
    foreach (var s in runtime.All) {
      b.AppendLine(s.Name + "    ·    " + Path.GetFileName(s.PathName) + "    ·    TCP " + s.Port + "    ·    " + s.Label +
        (s.Pid == 0 ? "" : "    ·    PID " + s.Pid + "    ·    " + Clock(DateTime.Now - s.Since)));
      if (s.Detail != "") b.AppendLine("    " + s.Detail);
    }
    if (runtime.Problem != null) b.AppendLine(runtime.Problem);
    if (runtime.ScanProblem != null) b.AppendLine(runtime.ScanProblem);
    b.AppendLine();
    b.AppendLine("[ 서버 환경 ]");
    b.AppendLine("로그인 수신 주소    " + ServerFiles.Value(runtime.Login,"BindIP","기본값") + "        월드 수신 주소    " + runtime.Get("BindIP"));
    b.AppendLine("MySQL    이 런처에서 켤 때 127.0.0.1로 제한");
    try {
      string data=ServerDbc.Data(runtime.Root);
      foreach (var dir in new[] { "dbc", "db2", "maps", "vmaps", "mmaps" })
        b.Append("  " + dir + "  " + (Directory.Exists(Path.Combine(data,dir)) ? "있음" : "없음") + "    ");
      b.AppendLine();
      b.Append("서버용 AreaTable.dbc    " + (File.Exists(ServerDbc.Target(runtime.Root,"AreaTable.dbc"))?"있음":"없음"));
    }catch(IOException){b.Append("서버 데이터 경로 확인 실패");}
    catch(InvalidDataException e){b.Append(e.Message);}
    catch{b.Append("DataDir 확인 불가");}
    b.AppendLine();
    if (runtime.Get("PlayerBots.AI.Enabled") == "1") {
      string name = runtime.Get("PlayerBots.AI.Model");
      b.AppendLine("대화 모델    " + (name.Equals(Core.Model,SafeFiles.Ci)?"카나나    "+(Package.Model.Size(Kanana.Target(runtime.Root))?"파일 있음":"파일 확인 필요"):"사용자 지정 · 모델 확인 불가"));
    }
    b.AppendLine();
    b.AppendLine("[ 게임 클라이언트 ]");
    if (client != null) {
      b.AppendLine(client);
      if(Discovery.ValidExe(client)){
        b.AppendLine(GameConnection.ErrorFiles(client));
        b.AppendLine("한국어 파일은 ‘게임 설정 → 연결 저장’에서 자동으로 확인합니다.");
      }
    }
    return b.ToString();
  }
}

sealed class DiagnosticsWin : LauncherWindow {
  readonly ComboBox pages;
  readonly RichTextBox view;
  readonly Label foot;
  readonly string[] logs;
  internal delegate string ReadReport(out string support);
  readonly ReadReport build;
  string currentSupport;
  readonly CheckBox live;
  readonly System.Windows.Forms.Timer pulse = new System.Windows.Forms.Timer { Interval = 2000 };
  long stamp = -1, lastLength = -1;
  readonly Btn timing;
  readonly Label reading;
  int generation;
  internal DiagnosticsWin(ServerRuntime rt,ReadReport describe,Func<bool> allowed,Action gameSettings=null,Action participation=null,Action findOther=null,PlayGate gate=null) {
    build = describe;
    logs = new[] { "", Path.Combine(rt.Repack,"Server.log"), Path.Combine(rt.Repack,"Auth.log"), Path.Combine(rt.Repack,"DBErrors.log"), rt.LogPath,
                   Path.Combine(rt.Db,"mysql","data","launcher-mysql.err"),rt.ExitLog };
    Text = "서버 점검 및 로그";
    Font = Ui.F(15);
    StartPosition = FormStartPosition.CenterParent;
    AutoScaleMode = AutoScaleMode.None;
    ClientSize = new Size(950,616);
    MinimumSize = new Size(782,450);
    BackColor = Ui.Dark;
    ForeColor = Ui.White;
    try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch {}
    pages = new FieldCombo {DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,
      DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=25,BackColor=Design.Shade,ForeColor=Ui.White,
      Bounds=new Rectangle(20,17,285,32),Font=Ui.F(14,true), AccessibleName="보기 선택"};
    pages.DrawItem+=(s,e)=>{
      if(e.Index<0)return;
      using(var b=new SolidBrush((e.State&DrawItemState.Selected)!=0?Color.FromArgb(105,84,54):Design.Shade))e.Graphics.FillRectangle(b,e.Bounds);
      TextRenderer.DrawText(e.Graphics,pages.Items[e.Index].ToString(),pages.Font,e.Bounds,Ui.White,TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
      if((e.State&DrawItemState.Focus)!=0)e.DrawFocusRectangle();
    };
    pages.Items.AddRange(new object[]{"서버 점검", "월드 서버    ·    Server.log", "로그인 서버    ·    Auth.log", "DB 오류    ·    DBErrors.log", "런처 기록    ·    launcher_v30.log", "MySQL 시작 및 종료 기록", "최근 월드 종료 기록"});
    live = new CheckBox { Text = "자동 갱신", Checked = true, ForeColor = Ui.Quiet, Bounds = new Rectangle(322,17,110,34) };
    var copy = new Btn("내용 복사", "log", 2, new Rectangle(677,12,121,40),15,(s,e) => {
      try { if (view.TextLength > 0) Clipboard.SetText((reading.Visible?reading.Text+Environment.NewLine:"")+view.Text); foot.Text = "표시된 내용을 복사했습니다."; }
      catch (Exception x) { foot.Text = "복사 실패 · " + x.Message; }
    }) { Anchor = AnchorStyles.Right | AnchorStyles.Top };
    var refresh = new Btn("새로 고침", "check", 2, new Rectangle(807,12,123,40),15,(s,e) => LoadNow(true)) { Anchor = AnchorStyles.Right | AnchorStyles.Top };
    view = new RichTextBox {
      ReadOnly = true, DetectUrls = false, BorderStyle = BorderStyle.None, Font = Ui.F(15),
      BackColor = Color.FromArgb(23,32,43), ForeColor = Ui.White, Bounds = new Rectangle(20,66,910,500),
      Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top | AnchorStyles.Bottom, AccessibleName = "점검 및 기록 내용"
    };
    foot = new Label { ForeColor = Ui.Quiet, Bounds = new Rectangle(20,578,910,28), AutoEllipsis = true,
                       Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom };
    reading=new Label{Bounds=new Rectangle(20,66,910,38),Font=Ui.F(15,true),AutoEllipsis=true,Padding=new Padding(10,0,8,0),
      TextAlign=ContentAlignment.MiddleLeft,ForeColor=Interior.Gold,BackColor=Design.Shade,AccessibleName="월드 지연 조회 결과",
      Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right};
    timing=new Btn("월드 지연 조회","check",2,new Rectangle(318,12,146,40),15,async(s,e)=>{
      if(timing.Working||pages.SelectedIndex!=0)return;
      int token=++generation;
      Func<bool> current=()=>!IsDisposed&&!Disposing&&token==generation&&pages.SelectedIndex==0;
      timing.Enabled=false;timing.Working=true;
      try{
        reading.Text="월드 응답 확인 중…";
        foot.Text="응답을 기다리는 동안 월드 콘솔에 입력하지 마세요.";
        bool replied=false;
        var answer=await WorldTiming.Query(rt,()=>current()&&allowed(),gate,()=>replied=true);
        if(!current())return;
        reading.Text=answer;
        view.Text=build(out currentSupport);
        view.Select(0,0);view.ScrollToCaret();
        foot.Text=replied?"월드 갱신 간격에는 대기도 포함됩니다. 한 번의 수치만으로 부하 원인을 판단할 수 없습니다.":
          gate!=null&&gate.Warming?"첫 응답을 기다리고 있습니다. 중복 명령은 보내지 않습니다.":
          gate!=null&&gate.Silent(rt)?"응답 확인 전까지 게임 시작을 보류합니다. 계속 지연되면 월드 상태와 맵 스레드를 확인하세요.":"월드 응답 확인 불가 · 안내를 확인하고 다시 조회하세요.";
      }catch(Exception){
        if(current()){reading.Text="월드 응답 확인 불가";foot.Text="서버 상태와 로그를 확인하세요.";}
      }finally{if(!IsDisposed&&!Disposing){timing.Working=false;timing.Enabled=true;}}
    });
    timing.AccessibleDescription="실행 중인 월드 콘솔에 server info를 1회 요청합니다. 설정은 바꾸지 않습니다.";
    var help = new Btn("문의용 복사","file",2,new Rectangle(494,12,153,40),15,(s,e)=>{
      try {
        LoadNow(true);
        // Copy only the whitelisted fields from this exact refresh. Never
        // serialize the full local view, nor reuse an older reading on error.
        if(String.IsNullOrEmpty(currentSupport))throw new IOException();
        Clipboard.SetText(currentSupport);
        foot.Text="문의용 상태만 복사했습니다. 경로, 계정, 주소와 로그 원문은 제외했습니다.";
      } catch(Exception) { foot.Text="문의용 요약을 복사하지 못했습니다. 잠시 후 다시 시도하세요."; }
    });
    help.AccessibleDescription="서버 상태와 접속 점검 결과만 복사합니다. 자동으로 전송되지 않습니다.";
    var settings=new Btn("게임 설정","controller",2,new Rectangle(800,64,144,40),15,(s,e)=>{
      if(gameSettings!=null&&allowed())gameSettings();
    });
    settings.AccessibleDescription="게임 파일을 선택하고 내 서버로 연결하는 화면을 엽니다. 저장 전에는 변경하지 않습니다.";
    var consent=new Btn("진단 참여","info",2,new Rectangle(636,64,144,40),15,(s,e)=>{
      if(participation!=null&&allowed())participation();
    });
    consent.AccessibleDescription="실행 수만 공유하거나 접속 오류 진단에도 참여할 수 있습니다. 기본값은 꺼짐입니다.";
    var alternate=new Btn("일반판 찾기","check",2,new Rectangle(480,64,144,40),15,(s,e)=>{
      if(findOther!=null&&allowed())findOther();
    });
    alternate.AccessibleDescription="이 PC의 다른 18414 게임을 찾습니다. 연결 저장 전까지 선택한 게임을 바꾸지 않습니다.";
    Controls.AddRange(new Control[] {pages,live,copy,refresh,view,foot,timing,reading,help,settings,consent,alternate});
    Action arrange=()=>{
      int width=ClientSize.Width;
      int left=width<910?12:20, gap=width<910?5:10;
      int unit=(width-2*left-4*gap)/6;
      pages.SetBounds(left,17,unit*2,32);
      int x=pages.Right+gap;
      timing.SetBounds(x,12,unit,40);live.Left=x;
      settings.SetBounds(width-left-unit,64,unit,40);
      consent.SetBounds(settings.Left-unit-gap,64,unit,40);
      alternate.SetBounds((participation==null?settings.Left:consent.Left)-unit-gap,64,unit,40);
      reading.SetBounds(left,64,(findOther!=null?alternate.Left:participation==null?settings.Left:consent.Left)-left-gap,40);
      help.SetBounds(x+unit+gap,12,unit,40);
      copy.SetBounds(x+2*(unit+gap),12,unit,40);
      refresh.SetBounds(x+3*(unit+gap),12,unit,40);
    };
    arrange();ClientSizeChanged+=(s,e)=>arrange();
    pages.SelectedIndexChanged += (s,e)=>{help.Visible=pages.SelectedIndex==0;settings.Visible=pages.SelectedIndex==0&&gameSettings!=null;consent.Visible=pages.SelectedIndex==0&&participation!=null;alternate.Visible=pages.SelectedIndex==0&&findOther!=null;};
    pages.SelectedIndexChanged += (s,e) => LoadNow(true);
    pulse.Tick += (s,e) => { if (live.Checked && pages.SelectedIndex > 0 && view.SelectionLength == 0) LoadNow(false); };
    pulse.Start();
    FormClosed += (s,e) => pulse.Dispose();
    KeyPreview = true;
    KeyDown += (s,e) => { if(e.KeyCode == Keys.Escape) Close(); else if(e.KeyCode == Keys.F5) LoadNow(true); };
  }
  internal void SelectPage(bool logsMode) {
    int next = logsMode ? 1 : 0;
    if (pages.SelectedIndex == next) LoadNow(true);
    else pages.SelectedIndex = next;
  }
  internal static string Tail(string file, int bytes = 49152) {
    using (var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) {
      bool cut = f.Length > bytes;
      if (cut) f.Seek(-bytes, SeekOrigin.End);
      var encoding = file.EndsWith(".err", StringComparison.OrdinalIgnoreCase) ? Encoding.Default : Encoding.UTF8;
      using (var r = new StreamReader(f, encoding, true)) {
        if (cut) r.ReadLine();
        var s = new StringBuilder();
        string line;
        while ((line = r.ReadLine()) != null) {
          if (Regex.IsMatch(line, @"(?i)(password|passwd|secret|token|databaseinfo|licen[cs]e[ _-]?key|api[ _-]?key|비밀번호|라이선스 키)")) s.AppendLine("[민감한 항목 생략]");
          else s.AppendLine(line);
        }
        return s.ToString();
      }
    }
  }
  void LoadNow(bool force) {
    currentSupport=null;
    int n = pages.SelectedIndex;
    if (n < 0) return;
    live.Visible = n != 0;
    timing.Visible=reading.Visible=n==0;
    int contentTop=n==0?112:66;
    view.SetBounds(20,contentTop,ClientSize.Width-40,ClientSize.Height-contentTop-50);
    generation++;
    try {
      if (n == 0) {
        reading.Text="접속 실패 직후 ‘문의용 복사’를 눌러 주세요.";
        view.Text = build(out currentSupport);
        view.Select(0,0);
        view.ScrollToCaret();
        foot.Text = "카페 문의 시 ‘문의용 복사’를 사용하세요. ‘내용 복사’에는 개인 폴더 경로가 포함될 수 있습니다.";
      } else {
        string file = logs[n];
        long when = File.GetLastWriteTimeUtc(file).Ticks, length = -1;
        if (File.Exists(file)) using (var stream = new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
          length = stream.Length;
        if (when == stamp && length == lastLength && !force) return;
        stamp = when;
        lastLength = length;
        view.Text = File.Exists(file) ? Tail(file) : "아직 로그 파일이 없습니다.";
        view.Select(view.TextLength,0);
        view.ScrollToCaret();
        foot.Text = (File.Exists(file) ? File.GetLastWriteTime(file).ToString("yyyy-MM-dd  HH:mm:ss") + "    ·    " : "") +
                    Path.GetFileName(file) + "    ·    최근 48 KB까지 표시합니다.";
      }
    } catch (Exception x) { currentSupport=null; foot.Text = "표시 실패 · " + x.Message; stamp = -1; }
  }
}
