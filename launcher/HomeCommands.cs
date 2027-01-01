using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

partial class Main {
  internal bool DrawCommand(Btn b,Graphics g,string icon,float heat,bool down,bool focus,bool working){
    int w=b.Width,h=b.Height;
    if(w<6||h<6)return false;
    float a=b.Enabled?heat:0;
    int sink=down?Math.Max(1,S(1)):0;
    var rect=new RectangleF(.7f,.7f,w-1.6f,h-1.6f);
    Color ink=b.Enabled?Design.Mix(Dim,Ivory,a):Color.FromArgb(142,151,154);
    if(b==bMin||b==bMax||b==bExit){
      if(a>0||down)Fill(g,b.ClientRectangle,Color.FromArgb(down?187:(int)(a*144),b==bExit?Color.Firebrick:Color.FromArgb(74,86,95)));
      float x=w/2f,y=h/2f+sink,d=Math.Max(4,S(5));
      using(var p=new Pen(ink,Math.Max(1,factor*1.22f))){
        if(b==bMin)g.DrawLine(p,x-d,y+d,x+d,y+d);
        else if(b==bExit){g.DrawLine(p,x-d,y-d,x+d,y+d);g.DrawLine(p,x-d,y+d,x+d,y-d);}
        else if(WindowState==FormWindowState.Maximized){
          g.DrawRectangle(p,x-d,y-d+3,2*d-2,2*d-2);g.DrawLines(p,new[]{new PointF(x-d+2,y-d+1),new PointF(x-d+2,y-d),new PointF(x+d,y-d),new PointF(x+d,y+d-2),new PointF(x+d-1,y+d-2)});
        }else g.DrawRectangle(p,x-d,y-d,d*2,d*2);
      }
    }else if(b.Kind==4){
      bool home=b==(activePage??bHome);
      float t=home?.84f+.16f*a:a;
      if(t>0){
        Fade(g,new Rectangle(0,0,w,h),Color.FromArgb(0,Sand),Color.FromArgb((int)((down?78:47)*t),Sand),90);
        int pad=home?S(5):(int)((1-a)*w*.43f+4);
        Fill(g,new Rectangle(pad,h-S(2),w-2*pad,S(2)),Color.FromArgb((int)(248*t),Sand));
        if(b.Enabled)ink=Design.Mix(ink,Sand,t);
      }
      float sz=S(26),lift=sink-(down?0:a*1.5f);
      if(b==bCommunity){
        int chip=S(44),gap=S(5),start=(w-(int)sz-chip-gap)/2;
        Ui.Glyph(g,icon,start,S(22)+lift,sz,ink);
        int x=start+(int)sz+gap,y=S(24)+(int)lift;
        bool known=countBadge.EndsWith("명",StringComparison.Ordinal);
        var tone=known?Ui.Teal:ink;
        Design.Shape(g,new RectangleF(x,y,chip,S(22)),Color.FromArgb(32,tone),Color.FromArgb(100,tone),S(10));
        Ui.T(g,countBadge,x,y,chip,S(22),Math.Max(10,12*factor),tone,true,Center);
      }else Ui.Glyph(g,icon,(w-sz)/2,S(22)+lift,sz,ink);
      Ui.T(g,b.Text,0,S(50)+sink,w,S(26),Math.Max(12,15*factor),ink,home,Center);
    }else if(b==bUpdates||b==bGuide){
      Design.Shape(g,new RectangleF(.7f,S(4)+.5f,w-1.5f,h-S(8)-1f),
                   Design.Mix(Color.FromArgb(141,42,53,60),Color.FromArgb(210,79,85,84),down?1:a),
                   Design.Mix(Color.FromArgb(84,142,157,160),Sand,a),S(12));
      if(b==activePage)Ui.Rule(g,5,h-4,w-5,h-4,Sand);
      bool refresh=b==bUpdates;
      if(refresh){
        if(releasePolling||releaseWriting)VisualMotion.Spinner(g,S(11),(h-S(14))/2,S(14),Ui.Accent);
        else Ui.Glyph(g,icon,S(11),(h-S(15))/2+sink,S(15),ink);
        Ui.T(g,b.Text,S(32),sink,S(94),h,Math.Max(11.5f,13.2f*factor),updateNotice.Update?Sand:ink,true);
        Ui.Rule(g,S(125),S(12),S(125),h-S(12),Mist);
        var status=releaseWriting?"적용 중":releasePolling?"확인 중":updateNotice.Update?"새 버전":updateNotice.Caution?"확인 필요":
          updateNotice.Text.Contains("확인 중")?"확인 중":"점검 완료";
        Ui.T(g,status,S(128),sink,w-S(133),h,Math.Max(10.5f,12.2f*factor),updateNotice.Caution?Ui.Gold:ink,false,Center);
      }else Ui.T(g,b.Text,0,sink,w,h,Math.Max(11.5f,13.2f*factor),ink,true,Center);
    }else if(b==bGame||b==bServer||b==bStop||b==bTuning||b==bRealm){
      bool play=b==bGame,chief=b.Enabled&&(play||b==bServer&&!runtime.Busy&&!GameOnline),stop=b==bStop;
      Color tone=stop?Color.FromArgb(247,160,144):Sand;
      if(chief){
        var top=Design.Mix(Color.FromArgb(244,219,171),Color.FromArgb(255,235,203),a);
        var mid=Design.Mix(Color.FromArgb(229,197,140),Color.FromArgb(248,219,166),a);
        var bottom=Design.Mix(Color.FromArgb(190,152,95),Color.FromArgb(218,179,118),a);
        var panel=new RectangleF(2,2,w-4.8f,h-5f);
        using(var p=Pal.Round(panel,S(19)))
        using(var brush=new LinearGradientBrush(panel,top,bottom,90))
        using(var edge=new Pen(Color.FromArgb(246,214,157),Math.Max(1f,factor*1.4f))){
          brush.InterpolationColors=new ColorBlend{Positions=new[]{0f,.09f,.55f,.94f,1f},
            Colors=new[]{Color.FromArgb(255,239,199),top,mid,bottom,top}};
          g.FillPath(brush,p);
          var clip=g.Save();g.SetClip(p);
          using(var shine=new LinearGradientBrush(new Rectangle(0,0,w+1,h),Color.Transparent,Color.Transparent,0f)){
            shine.InterpolationColors=new ColorBlend{Positions=new[]{0f,.44f,.6f,1f},Colors=new[]{Color.FromArgb(47,89,55,17),Color.FromArgb(41,255,239,200),Color.FromArgb(32,255,234,178),Color.FromArgb(47,89,55,17)}};
            g.FillRectangle(shine,0,0,w,h);
          }
          if(down)Fill(g,b.ClientRectangle,Color.FromArgb(54,77,52,19));
          g.Restore(clip);g.DrawPath(edge,p);
        }
        using(var p=Pal.Round(new RectangleF(5,5,w-11,h-11),S(12)))
        using(var edge=new Pen(Color.FromArgb(136,133,91,43)))g.DrawPath(edge,p);
      }else{
        var face=Design.Mix(Color.FromArgb(213,40,49,53),stop?Color.FromArgb(112,62,54):Color.FromArgb(66,73,74),down?.48f:a);
        Design.Shape(g,rect,face,Design.Mix(Color.FromArgb(109,150,161,162),tone,a),S(14));
      }
      ink=chief?Color.FromArgb(58,37,15):!b.Enabled?(working?Sand:Ui.Quiet):Design.Mix(stop?tone:Ivory,tone,a);
      bool small=w<S(190);
      float size=Math.Max(12f,(play?24:b==bTuning||b==bRealm?15:small?15:18)*factor);
      int sw;
      using(var f=Ui.F(size,true))sw=TextRenderer.MeasureText(g,b.Text,f,Size.Empty,TextFormatFlags.NoPadding|TextFormatFlags.SingleLine).Width;
      int iconSize=S(play?26:small?18:21),pad=S(small?6:10),left=Math.Max(S(5),(w-sw-iconSize-pad)/2);
      if(working)VisualMotion.Spinner(g,left,(h-iconSize)/2,iconSize,ink);
      else Ui.Glyph(g,icon,left,(h-iconSize)/2+sink,iconSize,ink);
      Ui.T(g,b.Text,left+iconSize+pad,sink,w-left-iconSize-pad,h,size,ink,true);
    }else return false;
    if(focus&&b.Enabled)Design.FocusRing(g,new RectangleF(3,3,w-7,h-7),b==bGame);
    return true;
  }

  void PaintHome(Graphics g){
    var note=updateNotice;
    var accent=note.Caution?Ui.Gold:note.Text.Contains("확인 중")?Dim:Ui.Teal;
    LabelAt(g,note.Text,885,45,326,27,13,accent,true,Center);
    bool pending=savedState.Pending(fields[0])||savedState.Pending(fields[1]);
    LabelAt(g,runtime.Info[0]+(factor<.75f?" · ":"  ·  최고 ")+runtime.Info[1],57,287,180,39,15,pending?Ui.Gold:Dim);
    if(pending)LabelAt(g,savedState.Unknown?"저장값 · 적용 미확인":"저장값 · 재실행 대기",58,313,187,19,12,Ui.Gold);
    Ui.Rule(g,X(239),Y(300),X(239),Y(314),Mist);
    string bots=OnlineBots;
    LabelAt(g,bots,1110,563,170,25,13,bots.EndsWith("명")?Ui.Teal:Dim,true,End);
    string people=OnlineText;
    bool on=GameOnline&&!playGate.NeedsConsent;
    string elapsed=on?Clock(DateTime.Now-runtime.World.Since):"준비 "+runtime.All.Count(s=>s.Ready&&(s!=runtime.World||on))+"/3";
    LabelAt(g,people,1104,133,95,31,12.5f,on&&people.EndsWith("명")?Ui.Teal:Dim,true,Center);
    LabelAt(g,elapsed,1194,133,88,31,12.5f,Dim,false,End);
    for(int i=0;i<3;i++){
      var s=runtime.All[i];int y=183+37*i;
      bool waiting=starting&&i==phase-1&&s.Off||stopping&&i==12-phase&&s.Pid!=0;
      Color ink=s.Blocked?Ui.Red:waiting||s.State==ServiceState.Starting?Ui.Gold:s.Ready?Ui.Teal:Sand;
      string state=waiting?(stopping?"종료 중":"시작 중"):s.Label;
      if(!stopping&&s==runtime.World&&runtime.Ready&&!on){
        state=playGate.Unavailable||playGate.NeedsConsent?"미확인":"확인 중";ink=playGate.Unavailable?Ui.Red:Ui.Gold;
      }
      if(i==0)Ui.Glyph(g,"db",X(1034),Y(y-8),S(17),ink);else Ui.Dot(g,X(1042),Y(y),ink);
      LabelAt(g,s.Name,1057,y-14,79,28,i==0?12.5f:13.5f,Ivory);
      if(runtime.Problem==null&&s.Port>0)LabelAt(g,s.Port.ToString(),1138,y-14,44,28,13,Dim,false,TextFormatFlags.Left,"Segoe UI");
      if(s.Pid!=0)LabelAt(g,"#"+s.Pid,1182,y-14,49,28,11.3f,Dim,false,Center,"Segoe UI");
      PanelAt(g,1231,y-11,46,22,Color.FromArgb(20,ink),Color.FromArgb(58,ink),17);
      LabelAt(g,state,1231,y-12,46,24,state.Length>3?11:12,ink,true,Center);
    }
    bool good=runtime.WorldProblem==null;
    var fileTint=good?Ui.Teal:Ui.Red;
    PanelAt(g,1213,292,69,24,Color.FromArgb(24,fileTint),Color.FromArgb(80,fileTint),10);
    LabelAt(g,good?"파일 확인":"확인 필요",1213,291,69,26,12.5f,fileTint,true,Center);
  }

  void ActionMessage(Graphics g,string title,string text,Color tone){
    if(tone==Ui.Quiet)tone=Sand;
    float size=title.Length>20?14:title.Length>16?15:18;
    int width;
    using(var f=Ui.F(size*factor,true))width=Math.Min(285,(int)(TextRenderer.MeasureText(title,f,Size.Empty,TextFormatFlags.NoPadding).Width/factor)+50);
    int x=213-width/2;
    PanelAt(g,x,352,width,35,Color.FromArgb(26,tone),Color.FromArgb(86,tone),33);
    Ui.Dot(g,X(x+17),Y(369),tone);
    LabelAt(g,title,x+27,351,width-38,36,size,tone,true,Center);
    var flags=TextFormatFlags.NoPadding|TextFormatFlags.WordBreak|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|Center|TextFormatFlags.VerticalCenter;
    using(var f=Ui.F(Math.Max(11.5f,13.5f*factor)))
      TextRenderer.DrawText(g,text??"",f,BoxAt(70,389,285,40),tone==Ui.Red?Color.FromArgb(255,189,178):Dim,flags);
    bool preparing=!RemoteChosen&&(starting||runtime.Ready&&!GameOnline&&!stopping&&!playGate.Unavailable);
    LabelAt(g,preparing?"준비가 끝나면 게임을 시작할 수 있습니다.":view.Evidence,67,683,290,26,12.8f,
      preparing?Sand:view.Overall==Level.Medium||view.Overall==Level.High?Health.Ink(view.Overall):Dim,false,Center);
    if(lastHelp!=text){
      lastHelp=text;
      AccessibleDescription=title+"   "+text;
      bServer.AccessibleDescription=bStop.AccessibleDescription=AccessibleDescription;
      tips.SetToolTip(bServer,tone==Ui.Red?text:"DB, 로그인 서버, 월드 서버를 차례로 시작합니다.");
      tips.SetToolTip(bStop,tone==Ui.Red?text:"저장을 요청하고 월드, 로그인 서버, DB 순으로 종료합니다.");
    }
  }
  string lastHelp;
}
