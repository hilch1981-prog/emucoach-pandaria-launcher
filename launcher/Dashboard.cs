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
  internal static readonly Color White = Color.FromArgb(248, 246, 232), Quiet = Color.FromArgb(174, 194, 192),
    Gold = Color.FromArgb(240, 200, 139), Teal = Color.FromArgb(115, 225, 178), Red = Color.FromArgb(253, 153, 132),
    Dark = Color.FromArgb(10, 23, 29), Edge = Color.FromArgb(59, 82, 85);
  static readonly string family = FontFamily.Families.Any(f => f.Name == "Pretendard") ? "Pretendard" : "Malgun Gothic";
  internal static Font F(float size, bool bold = false) { return new Font(family, size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel); }
  internal static void T(Graphics g, string value, int x, int y, int w, int h, float size, Color color, bool bold = false,
                         TextFormatFlags alignment = TextFormatFlags.Left, string face = null) {
    using (var f = face == null ? F(size, bold) : new Font(face, size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
      TextRenderer.DrawText(g, value ?? "—", f, new Rectangle(x, y, w, h), color, alignment | TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter |
                            TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
  }
  // Draw the large Korean wordmark as smooth outlines at any system text-rendering setting.
  internal static void Brand(Graphics g,int left,int top,float height) {
    string name=FontFamily.Families.Any(x=>x.Name=="Pretendard ExtraBold")?"Pretendard ExtraBold":family;
    using(var font=new FontFamily(name))
    using(var path=new GraphicsPath())
    using(var transform=new Matrix())
    using(var ink=new SolidBrush(White)){
      var style=name==family&&font.IsStyleAvailable(FontStyle.Bold)?FontStyle.Bold:FontStyle.Regular;
      path.AddString("판다리아",font,(int)style,100,PointF.Empty,StringFormat.GenericTypographic);
      RectangleF b=path.GetBounds();
      float scale=height/b.Height;
      transform.Translate(left,top);
      transform.Scale(scale,scale);
      transform.Translate(-b.Left,-b.Top);
      path.Transform(transform);
      var state=g.Save();
      g.SmoothingMode=SmoothingMode.AntiAlias;g.FillPath(ink,path);g.Restore(state);
    }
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
  readonly string glyph;
  bool hot, down;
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
  protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
  protected override void OnMouseLeave(EventArgs e) { hot = down = false; Invalidate(); base.OnMouseLeave(e); }
  protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
  protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
  protected override void OnPaint(PaintEventArgs e) {
    Graphics g = e.Graphics;
    g.SmoothingMode = SmoothingMode.AntiAlias;
    var main = FindForm() as Main;
    if (main != null && main.Back != null) g.DrawImage(main.Back, ClientRectangle, new Rectangle(Location, Size), GraphicsUnit.Pixel);
    else g.Clear(BackColor);
    bool primary = Kind == 0 && Enabled;
    Color fg = !Enabled ? Color.FromArgb(125,146,150) : primary ? Color.FromArgb(44,31,11) : (glyph == "stop" && hot) ? Ui.Red : Ui.White;
    var r = new RectangleF(1, 1, Width-3, Height-3);
    using (var path = Pal.Round(r, Kind >= 2 ? 12 : 17)) {
      if (primary) {
        using (var brush = new LinearGradientBrush(r, hot ? Color.FromArgb(255,233,165) : Color.FromArgb(251,216,152),
                                                       down ? Color.FromArgb(207,152,68) : Color.FromArgb(224,170,91), 90f)) g.FillPath(brush,path);
        using (var line = new Pen(Color.FromArgb(255,231,180))) g.DrawPath(line,path);
      } else {
        Color a = !Enabled ? Color.FromArgb(18,35,40) : hot ? Color.FromArgb(235,40,68,70) :
          Kind == 3 ? Color.FromArgb(186,8,22,26) : Color.FromArgb(228,20,41,46);
        using (var brush = new SolidBrush(a)) g.FillPath(brush,path);
        using (var line = new Pen(Enabled && hot ? Ui.Gold : !Enabled ? Color.FromArgb(37,57,62) : Kind == 3 ? Color.FromArgb(95,152,169,167) : Ui.Edge)) g.DrawPath(line,path);
      }
      if (Focused && ShowFocusCues) using (var pen = new Pen(primary ? Ui.White : Ui.Gold, 2)) g.DrawPath(pen,path);
    }
    var flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
    int w = TextRenderer.MeasureText(g, Text, Font, Size.Empty, flags).Width;
    int sz = Kind == 0 ? 23 : Kind == 1 ? 20 : 18;
    int pad = Kind < 2 ? 10 : 7;
    int x = (Width - w - sz - pad) / 2, dy = down ? 1 : 0;
    Ui.Glyph(g, glyph, x, (Height-sz)/2+dy, sz, !Enabled || primary || Kind == 1 ? fg : Kind == 2 ? Ui.Gold : Ui.Quiet);
    TextRenderer.DrawText(g, Text, Font, new Rectangle(x + sz + pad, dy, w+3, Height), fg, flags | TextFormatFlags.VerticalCenter);
  }
}

partial class Main {
  public Bitmap Back;
  Btn bServer, bStop, bGame, bCheck, bAccount, bMap, bHub, bGuide, bUpdates;
  readonly ToolTip tips = new ToolTip { InitialDelay = 400, AutoPopDelay = 10000, ReshowDelay = 150 };
  const int Width0 = 1120, Hero = 466, Foot = 544;
  string currentStage, clientStatus;
  DateTime nextClientRead;
  readonly string[] metrics = { "서버 유형", "최고 레벨", "처치 경험치", "봇 설정", "진영 파티", "AI 대화" };

  Btn Add(string label, string icon, int kind, int x, int y, int w, int h, int font, string tip, Action act) {
    var button = new Btn(label, icon, kind, new Rectangle(x,y,w,h), font, (s,e) => act());
    tips.SetToolTip(button,tip);
    Controls.Add(button);
    return button;
  }

  void SetUp() {
    Text = "판다리아 통합 런처 "+LauncherUpdate.Label;
    ClientSize = new Size(Width0, 670);
    FormBorderStyle = FormBorderStyle.FixedSingle;
    MaximizeBox = false;
    StartPosition = FormStartPosition.CenterScreen;
    AutoScaleMode = AutoScaleMode.None;
    DoubleBuffered = true;
    KeyPreview = true;
    BackColor = Ui.Dark;
    try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch {}
    MakeBack();
    bServer=Add("서버 켜기","power",1,680,561,182,58,18,"게임을 열지 않고 서버만 켭니다.",()=>OpenAfterCheck(false));
    bStop=Add("서버 끄기","stop",1,680,561,182,58,18,"저장을 요청하고 월드, 로그인 서버, DB 순으로 종료합니다.",StopServer);
    bGame=Add("게임 시작","play",0,874,561,210,58,20,"필요한 경우 서버를 먼저 켜고 게임을 실행합니다.",()=>OpenAfterCheck(true));
    bHub=Add("간편 설치","get",2,36,402,252,47,17,"설치 위치를 자동으로 찾고 필요한 항목만 적용합니다.  Ctrl+I",()=>OpenHub(0));
    bAccount=Add("계정 생성","gm",2,300,402,252,47,17,"일반 계정 생성 또는 기존 계정의 GM 권한 관리  Ctrl+N",ManageAccount);
    bMap=Add("실시간 지도","map",2,564,402,252,47,17,"접속 중인 유저와 봇의 위치를 확인합니다.  Ctrl+M",OpenMap);
    bCheck=Add("설정 및 관리","conf",2,828,402,256,47,17,"월드, AI, 한글 패치, 게임 연결, 서버 로그와 점검",OpenTools);
    bUpdates=Add("자동 업데이트","get",2,766,22,176,42,15,"GitHub 릴리즈를 자동으로 확인합니다.  Ctrl+U",()=>OpenHub(6));
    bGuide=Add("사용 안내","log",3,952,22,132,42,15,"설치와 접속 방법, 백업과 복구 안내  F1",()=>OpenHub(5));
    KeyDown += (o,e) => {
      if (e.KeyCode == Keys.F5) OpenDiagnostics(false);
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
    bool idle = phase == 0&&!opening, ok = runtime.Ready && runtime.Issue == null;
    currentStage = phase == 3 ? WorldStage() : null;
    if (ok && DateTime.UtcNow >= nextClientRead) {
      clientStatus = ClientLine();
      nextClientRead = DateTime.UtcNow.AddSeconds(5);
    }
    bServer.Enabled = idle && !runtime.Ready && runtime.Issue == null;
    bServer.Text = opening?"확인 중":starting ? "시작 중" : runtime.Ready ? "실행 중" : "서버 켜기";
    bStop.Enabled = phase == 9 || (idle && runtime.Busy && !runtime.Conflict && !runtime.All.Any(x => x.State == ServiceState.Starting));
    bStop.Text = phase == 9 ? "종료 취소" : stopping ? "종료 중" : "서버 끄기";
    bool showStop=runtime.Ready||stopping||phase==9;
    bServer.Visible=!showStop;bStop.Visible=showStop||runtime.Busy&&!starting;
    // If only some services are running, keep both recovery actions available.
    bServer.Left=!showStop&&runtime.Busy&&!starting?486:680;
    bAccount.Enabled=bCheck.Enabled=bMap.Enabled=bHub.Enabled=bGuide.Enabled=bUpdates.Enabled=idle;
    bGame.Enabled=idle;
    bGame.Text=client==null?"게임 찾기":"게임 시작";
    int sk=idle&&client==null&&!runtime.Ready?0:1,gk=sk==1?0:1;
    if(bServer.Kind!=sk){bServer.Kind=sk;bServer.Invalidate();}
    if(bGame.Kind!=gk){bGame.Kind=gk;bGame.Invalidate();}
  }

  static void Fill(Graphics g, Rectangle r, Color c) { using (var b = new SolidBrush(c)) g.FillRectangle(b,r); }
  static void Fade(Graphics g, Rectangle rect, Color a, Color b, float angle) {
    using (var brush = new LinearGradientBrush(rect, a, b, angle)) g.FillRectangle(brush,rect);
  }
  void MakeBack() {
    Back = new Bitmap(ClientSize.Width, ClientSize.Height);
    using (var g = Graphics.FromImage(Back)) {
      g.Clear(Ui.Dark);
      g.InterpolationMode = InterpolationMode.HighQualityBicubic;
      g.PixelOffsetMode = PixelOffsetMode.HighQuality;
      g.SmoothingMode = SmoothingMode.AntiAlias;
      Image art = null;
      try { if (File.Exists(bgFile)) using (var input = Image.FromFile(bgFile)) art = new Bitmap(input); } catch (Exception) {}
      if (art == null) using (var memory = Assembly.GetExecutingAssembly().GetManifestResourceStream("bg.jpg"))
        using (var input = Image.FromStream(memory)) art = new Bitmap(input);
      g.SetClip(new Rectangle(0,0,Width0,Hero));
      using (art) {
        float scale = Math.Max((float)Width0 / art.Width, (float)Hero / art.Height);
        float w = art.Width*scale, h = art.Height*scale;
        g.DrawImage(art,(Width0-w)/2,Math.Max(-12,(Hero-h)*.18f),w,h);
      }
      Color dark = Color.FromArgb(6,20,26);
      Fill(g,new Rectangle(0,0,Width0,Hero),Color.FromArgb(18,dark));
      Fade(g,new Rectangle(-1,0,700,Hero),Color.FromArgb(252,dark),Color.FromArgb(0,dark),0);
      Fade(g,new Rectangle(-1,0,552,Hero),Color.FromArgb(205,dark),Color.FromArgb(0,dark),0);
      Fade(g,new Rectangle(0,300,Width0,Hero-299),Color.FromArgb(0,dark),Color.FromArgb(245,dark),90);
      g.ResetClip();
      Fill(g,new Rectangle(0,Hero,Width0,Foot-Hero), Color.FromArgb(17,35,40));
      Ui.Rule(g,0,Hero,Width0,Hero,Color.FromArgb(116,109,83));
      Ui.Rule(g,0,Foot,Width0,Foot,Color.FromArgb(41,63,68));
      var gold = Ui.Gold;
      Ui.Mark(g,43,35,5,gold);
      Ui.Rule(g,54,35,75,35,Color.FromArgb(190,156,102));
      Ui.T(g,"EMUCOACH   /   PREMIUM  8.1",85,21,336,27,14,gold,true,TextFormatFlags.Left,"Segoe UI");
      Ui.Brand(g,37,58,54);
      Ui.T(g,"통합 런처  "+LauncherUpdate.Label+"     ·     5.4.8     /     빌드 18414",38,121,390,26,16,Ui.Quiet,true);
      Ui.Rule(g,36,633,1084,633,Color.FromArgb(39,61,66));
      Ui.T(g,"※ 상업적 이용은 금지합니다. 개인 학습·연구 및 로컬 테스트 용도로만 사용해 주세요.",36,635,1048,32,15,Color.FromArgb(233,190,166),false,TextFormatFlags.HorizontalCenter);
      using (var panel = Pal.Round(new RectangleF(36.5f,161.5f,395,228),20)) {
        using (var brush = new SolidBrush(Color.FromArgb(215,9,26,32))) g.FillPath(brush,panel);
        using (var pen = new Pen(Color.FromArgb(125,132,158,148))) g.DrawPath(pen,panel);
      }
      Ui.T(g,"서버 현황",56,172,150,28,19,Ui.White,true);
      Ui.Rule(g,56,209,412,209,Ui.Edge);
      Ui.Rule(g,56,341,412,341,Ui.Edge);
      Ui.Glyph(g,"file",56,355,19,Ui.Quiet);
      Ui.T(g,ServerFiles.World,85,349,240,31,14,Ui.Quiet,false,TextFormatFlags.Left,"Segoe UI");
      for (int i=0;i<3;i++) {
        int y = 232 + i*43;
        Ui.Glyph(g,new[]{"db","auth","world"}[i],55,y-10,21,Ui.Gold);
        Ui.T(g,runtime.All[i].Name,85,y-14,104,28,16,Ui.White,true);
      }
      for (int i=0;i<metrics.Length;i++) {
        int x = 37 + i*178;
        if (i>0) Ui.Rule(g,x-25,Hero+19,x-25,Foot-19,Ui.Edge);
        Ui.T(g,metrics[i],x,Hero+12,152,21,14,Ui.Quiet);
      }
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
    int ready = runtime.All.Count(s => s.Ready);
    var right = TextFormatFlags.Right;
    string elapsed = runtime.World.Ready ? "월드 가동   " + Clock(DateTime.Now-runtime.World.Since) : "준비 완료   " + ready + " / 3";
    Ui.T(g, elapsed,185,171,227,30,14,runtime.Ready ? Ui.Teal : Ui.Quiet,true,right);
    for (int i=0; i<3; i++) {
      var s = runtime.All[i];
      int y = 232+i*43;
      bool waiting = (starting && i == phase-1 && s.Off) || (stopping && i == 12-phase && s.Pid != 0);
      Color c = s.Blocked ? Ui.Red : waiting || s.State == ServiceState.Starting ? Ui.Gold : s.Ready ? Ui.Teal : Ui.Quiet;
      Ui.Rule(g,193,y,314,y,Color.FromArgb(41,64,67));
      Ui.Dot(g,340,y,c);
      Ui.T(g,waiting ? (stopping ? "종료 중" : "시작 중") : s.Label,352,y-14,61,28,14,c,true,right);
    }
    bool good = runtime.WorldProblem == null;
    Ui.Glyph(g,good ? "ok" : "check",320,355,18,good ? Ui.Teal : Ui.Red);
    Ui.T(g,good ? "파일 확인" : "확인 필요",342,350,70,29,14,good ? Ui.Teal : Ui.Red,true,right);
    for (int i=0;i<metrics.Length;i++)
      Ui.T(g,runtime.Info[i],37+i*178,Hero+35,159,29,18,Ui.White,true);
    string title, text;
    Color tone = Ui.Quiet;
    if (starting) {
      title = phase + " / 3     " + runtime.All[phase-1].Name + " 시작 중     " + Clock(DateTime.UtcNow-since);
      text = phase == 3 ? currentStage : "포트와 실행 파일을 확인한 뒤 다음 단계로 넘어갑니다.";
      tone = Ui.Gold;
    } else if (phase == 9) {
      title = "캐릭터 저장 요청    ·    " + Grace + "초 후 종료 시작";
      text = "서버를 계속 사용하려면 종료 취소를 누르세요.";
      tone = Ui.Gold;
    } else if (stopping) {
      title = phase == 10 ? "캐릭터 저장 및 월드 종료 중" : phase == 11 ? "로그인 서버 종료 중" : "데이터베이스 종료 중";
      text = "서비스가 순서대로 종료될 때까지 런처를 열어 두세요.";
      tone = Ui.Gold;
    } else if (runtime.Issue != null || (noteBad && notice != null)) {
      title = runtime.Conflict ? "실행 상태를 확인하세요" : "점검이 필요합니다";
      text = runtime.Issue ?? notice;
      tone = Ui.Red;
    } else if (runtime.Ready) {
      title = "게임 접속 준비 완료";
      tone = Ui.Teal;
      text = clientStatus;
    } else if (runtime.Busy) {
      title = runtime.All.Any(x => x.State == ServiceState.Starting) ? "서버가 준비 중입니다" : "일부 서버가 꺼져 있습니다";
      text = "서버 켜기를 누르면 필요한 서비스만 순서대로 시작합니다.";
      tone = Ui.Gold;
    } else {
      title = "서버 대기 중";
      text = client==null?"간편 설치에서 게임을 연결해 주세요.":"게임 시작을 누르면 서버도 함께 켭니다.";
    }
    if (!noteBad && notice != null && DateTime.UtcNow < until && phase == 0 && runtime.Issue == null) text = notice;
    Ui.Dot(g,45,577,tone);
    Ui.T(g,title,62,560,bServer.Left-78,34,21,tone == Ui.Quiet ? Ui.White : tone,true);
    using (var f = Ui.F(15)) TextRenderer.DrawText(g,text,f,new Rectangle(37,595,bServer.Left-53,36),Ui.Quiet,
      TextFormatFlags.NoPadding | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
  }
  string WorldStage() {
    const string fallback = "월드 데이터를 읽고 있습니다. 자세한 진행 상황은 서버 로그에서 확인하세요.";
    try {
      string path = Path.Combine(runtime.Repack,"Server.log");
      if (!File.Exists(path) || File.GetLastWriteTimeUtc(path) < since.AddSeconds(-3))
        return "월드 콘솔에서 입력을 요청하는지 확인하세요.";
      string tail = DiagnosticsWin.Tail(path, 8192);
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
  string ClientLine() {
    if (client == null || !File.Exists(client)) return "클라이언트 메뉴에서 게임을 설치하거나 연결하세요.";
    var address = RealmAddress();
    return Path.GetFileName(client) + "   ·   " + (Is548(client) ? "빌드 18414" : "빌드 미확인") + "   ·   " +
           (address == null ? "접속 주소 미설정" : LocalClient(address) ? "로컬 접속   " + address : "외부 접속   " + address);
  }
  string DiagnosticText() {
    if (phase == 0) runtime.Reload(true);
    runtime.Poll();
    if (phase == 0 && !noteBad) notice = null;
    Buttons();
    Invalidate();
    var b = new StringBuilder();
    b.AppendLine("판다리아 5.4.8 (18414)    /    EmuCoach Premium 8.1    /    통합 런처 "+LauncherUpdate.Label);
    b.AppendLine("점검 시각    " + DateTime.Now.ToString("yyyy-MM-dd  HH:mm:ss"));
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
    foreach (var dir in new[] { "dbc", "db2", "maps", "vmaps", "mmaps" }) {
      b.Append("  " + dir + "  " + (Directory.Exists(Path.Combine(runtime.Repack,dir)) ? "있음" : "없음") + "    ");
    }
    b.AppendLine();
    if (runtime.Get("PlayerBots.AI.Enabled") == "1") {
      string name = runtime.Get("PlayerBots.AI.Model");
      b.AppendLine("대화 모델    " + name + "    " + (File.Exists(Path.Combine(runtime.Repack,"ai_models",name)) ? "있음" : "없음"));
    }
    b.AppendLine();
    b.AppendLine("[ 게임 클라이언트 ]");
    b.AppendLine(ClientLine());
    if (client != null) b.AppendLine(client);
    return b.ToString();
  }
}

sealed class DiagnosticsWin : Form {
  readonly ComboBox pages;
  readonly RichTextBox view;
  readonly Label foot;
  readonly string[] logs;
  readonly Func<string> build;
  readonly CheckBox live;
  readonly System.Windows.Forms.Timer pulse = new System.Windows.Forms.Timer { Interval = 2000 };
  long stamp = -1, lastLength = -1;
  internal DiagnosticsWin(ServerRuntime rt, Func<string> describe) {
    build = describe;
    logs = new[] { "", Path.Combine(rt.Repack,"Server.log"), Path.Combine(rt.Repack,"Auth.log"), Path.Combine(rt.Repack,"DBErrors.log"), rt.LogPath,
                   Path.Combine(rt.Db,"mysql","data","launcher-mysql.err"),rt.ExitLog };
    Text = "서버 점검 및 로그";
    Font = Ui.F(15);
    StartPosition = FormStartPosition.CenterParent;
    AutoScaleMode = AutoScaleMode.None;
    ClientSize = new Size(950,616);
    MinimumSize = new Size(720,450);
    BackColor = Ui.Dark;
    ForeColor = Ui.White;
    try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch {}
    pages = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Bounds = new Rectangle(20,22,285,30), Font = Ui.F(16,true), AccessibleName = "보기 선택" };
    pages.Items.AddRange(new object[]{"서버 점검", "월드 서버    ·    Server.log", "로그인 서버    ·    Auth.log", "DB 오류    ·    DBErrors.log", "런처 기록    ·    launcher_v30.log", "MySQL 시작 및 종료 기록", "최근 월드 종료 기록"});
    live = new CheckBox { Text = "자동 갱신", Checked = true, ForeColor = Ui.Quiet, Bounds = new Rectangle(322,17,110,34) };
    var copy = new Btn("내용 복사", "log", 2, new Rectangle(677,12,121,40),15,(s,e) => {
      try { if (view.TextLength > 0) Clipboard.SetText(view.Text); foot.Text = "표시된 내용을 복사했습니다."; }
      catch (Exception x) { foot.Text = "복사 실패 · " + x.Message; }
    }) { Anchor = AnchorStyles.Right | AnchorStyles.Top };
    var refresh = new Btn("새로 고침", "check", 2, new Rectangle(807,12,123,40),15,(s,e) => LoadNow(true)) { Anchor = AnchorStyles.Right | AnchorStyles.Top };
    view = new RichTextBox {
      ReadOnly = true, DetectUrls = false, BorderStyle = BorderStyle.None, Font = Ui.F(15),
      BackColor = Color.FromArgb(17,35,40), ForeColor = Ui.White, Bounds = new Rectangle(20,66,910,500),
      Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top | AnchorStyles.Bottom, AccessibleName = "점검 및 기록 내용"
    };
    foot = new Label { ForeColor = Ui.Quiet, Bounds = new Rectangle(20,578,910,28), AutoEllipsis = true,
                       Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom };
    Controls.AddRange(new Control[] {pages,live,copy,refresh,view,foot});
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
    int n = pages.SelectedIndex;
    if (n < 0) return;
    live.Visible = n != 0;
    try {
      if (n == 0) {
        view.Text = build();
        view.Select(0,0);
        view.ScrollToCaret();
        foot.Text = "파일과 포트, 현재 설정을 확인합니다. 설정값을 바꾸려면 런처의 월드 설정을 여세요.";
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
    } catch (Exception x) { foot.Text = "표시 실패 · " + x.Message; stamp = -1; }
  }
}
