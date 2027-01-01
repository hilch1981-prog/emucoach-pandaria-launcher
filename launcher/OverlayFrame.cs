using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.InteropServices;

namespace ChatOverlay {
    sealed partial class Overlay {
        static readonly Color ink=Color.FromArgb(23,30,33),bar=Color.FromArgb(44,43,39),
            jade=Color.FromArgb(82,63,39),mint=Color.FromArgb(119,223,110),
            gold=Color.FromArgb(251,204,103),muted=Color.FromArgb(197,191,172);
        BronzeScroll scroll;
        readonly Font smallText=new Font("Malgun Gothic",9),heading=new Font("Malgun Gothic",12.5f,FontStyle.Bold);
        readonly Panel field=new Panel(),grip=new BronzeGrip(),settings=new Panel(),people=new Panel();
        readonly BronzeLabel title=new BronzeLabel(),selfName=new BronzeLabel();
        readonly Label alphaLabel=new Label();
        readonly JadeButton options=new JadeButton("설정","settings"),
            close=new JadeButton("×","close"),alerts=new JadeButton(""),reset=new JadeButton("기본값 복원");
        readonly JadeScale scale=new JadeScale();
        readonly ToolTip hints=new ToolTip();
        readonly JadeButton[] sizes={new JadeButton("작게"),new JadeButton("기본"),new JadeButton("크게")};
        readonly Size[] presets={new Size(380,250),new Size(432,286),new Size(526,350)};
        readonly System.Windows.Forms.Timer saveLater=new System.Windows.Forms.Timer{Interval=320};
        Appearance view;
        LayoutBox box;
        bool placed,dirty,dragging;
        Rectangle previousArea;
        int page;
        const int Header=58;
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr h,int message,IntPtr flag,string text);
        void Put(Control host,Control child,int x,int y,int w,int h,string tooltip=null){
            child.SetBounds(x,y,w,h);
            host.Controls.Add(child);
            if(tooltip!=null)hints.SetToolTip(child,tooltip);
        }
        void Cap(Panel host,string text,int top){
            var l=new Label{Text=text,ForeColor=muted,Font=smallText,TextAlign=ContentAlignment.MiddleLeft};
            Put(host,l,0,top,90,30);
        }
        void Tool(JadeButton b,string hint){
            b.BackColor=Color.Transparent;b.ForeColor=gold;b.AccessibleName=hint;
            Put(this,b,0,13,30,35,hint);
        }
        void BuildView(){
            DoubleBuffered=true;ResizeRedraw=true;
            view=Appearance.Load(nick);
            box=game==null?view.Desktop:view.Game;
            saveLater.Tick+=delegate{SaveView();};
            BackColor=ink;ForeColor=Color.FromArgb(248,232,197);
            Opacity=view.Opacity/100.0;
            title.Text="통합 채팅";title.Font=heading;title.ForeColor=gold;
            title.BackColor=selfName.BackColor=count.BackColor=Color.Transparent;
            count.Font=selfName.Font=bold;count.Cursor=Cursors.Hand;
            selfName.Text=nick;selfName.ForeColor=gold;
            Put(this,title,22,11,88,39,"끌어서 위치 이동");
            Put(this,count,115,11,94,39,"참여자 및 차단 관리");
            Put(this,selfName,211,11,55,39,nick);
            Tool(options,"채팅창 설정");Tool(fold,"접기 / 펼치기");Tool(close,"아이콘으로 줄이기");
            count.Click+=delegate{ShowPage(page==1?0:1);};
            options.Click+=delegate{ShowPage(page==2?0:2);};
            fold.Click+=delegate{Collapse(!collapsed);};
            close.Click+=delegate{SetIconMode(true);};
            BuildIcon();
            log.ReadOnly=true;log.TabStop=false;log.BorderStyle=BorderStyle.None;
            log.BackColor=ink;log.ForeColor=ForeColor;log.DetectUrls=false;
            log.ScrollBars=RichTextBoxScrollBars.None;log.HideSelection=true;
            Put(this,log,14,55,350,130);
            scroll=new BronzeScroll(log);Put(this,scroll,0,0,22,130);
            field.BackColor=Color.FromArgb(34,31,25);
            entry.BorderStyle=BorderStyle.None;entry.BackColor=field.BackColor;entry.ForeColor=Color.White;
            entry.MaxLength=200;entry.ImeMode=ImeMode.NoControl;
            entry.HandleCreated+=delegate{SendMessage(entry.Handle,0x1501,new IntPtr(1),"메시지 입력   ·   Enter로 전송");};
            Put(field,entry,8,5,240,24);Put(this,field,13,0,250,38);
            send.Font=bold;Put(this,send,0,0,70,38,"Enter로 전송");
            Put(this,grip,0,0,20,20,"끌어서 크기 조절");grip.BringToFront();
            InstallDrag(title,false);InstallDrag(selfName,false);InstallDrag(grip,true);InstallDrag(this,false);
            settings.BackColor=people.BackColor=ink;
            Put(this,settings,16,53,348,180);Put(this,people,16,53,348,180);
            BuildOptions();BuildPeople();
            KeyPreview=true;
            KeyDown+=delegate(object s,KeyEventArgs e){
                if(e.KeyCode==Keys.Escape && page!=0){ShowPage(0);e.Handled=e.SuppressKeyPress=true;}
            };
            Position();
            ShowPage(0);
        }
        void BuildOptions(){
            Cap(settings,"창 크기",0);Cap(settings,"불투명도",41);Cap(settings,"접속 알림",81);
            for(int i=0;i<sizes.Length;i++){
                int k=i;var b=sizes[k];b.Font=smallText;
                b.Click+=delegate{box.Width=presets[k].Width;box.Height=presets[k].Height;Position();Changed();};
                Put(settings,b,0,0,68,31);
            }
            scale.BackColor=ink;
            scale.Changed=delegate(int v){
                view.Opacity=Clamp(v,55,100);Opacity=view.Opacity/100.0;Changed();SyncOptions();
            };
            Put(settings,scale,91,40,120,32,"55~100% · 좌우 방향키로도 조절");
            alphaLabel.TextAlign=ContentAlignment.MiddleCenter;alphaLabel.ForeColor=mint;alphaLabel.Font=bold;
            Put(settings,alphaLabel,0,40,64,32);
            alerts.Font=smallText;
            alerts.Click+=delegate{view.Notices=!view.Notices;pendingLeaves.Clear();SyncOptions();Changed();};
            Put(settings,alerts,91,80,200,32,"차단한 사용자의 알림은 표시하지 않습니다.");
            reset.Font=smallText;
            reset.Click+=delegate{
                box.Width=432;box.Height=286;box.X=box.Y=-1;
                view.Opacity=95;Opacity=.95;view.Notices=true;pendingLeaves.Clear();Position();SyncOptions();Changed();
            };
            Put(settings,reset,0,0,106,31,"위치, 크기, 불투명도와 알림 초기화 · 차단 목록 유지");
            var hint=new Label{Text="제목줄 이동 · 모서리 크기 조절",Font=smallText,ForeColor=muted,TextAlign=ContentAlignment.MiddleLeft};
            Put(settings,hint,0,127,216,31);
        }
        void SyncOptions(){
            int w=settings.Width;
            int bw=(w-105)/3;
            for(int i=0;i<sizes.Length;i++){
                sizes[i].SetBounds(91+(bw+6)*i,0,bw,32);
                sizes[i].Active=box.Width==presets[i].Width&&box.Height==presets[i].Height;
                sizes[i].Invalidate();
            }
            scale.Width=w-158;scale.Percent=view.Opacity;scale.Invalidate();
            alphaLabel.Left=w-64;alphaLabel.Text=view.Opacity+"%";
            alerts.Width=w-93;alerts.Text=view.Notices?"접속 · 퇴장 알림 켜짐":"접속 · 퇴장 알림 꺼짐";
            alerts.Active=view.Notices;alerts.Invalidate();
            reset.Left=w-108;reset.Top=127;
        }
        void ShowPage(int value){
            if(collapsed&&value!=0){collapsed=false;fold.Text="−";Position();}
            page=value;bool show=value==0&&!collapsed;
            AcceptButton=show?send:null;
            scroll.Visible=log.Visible=field.Visible=send.Visible=show;
            people.Visible=value==1;settings.Visible=value==2;
            options.Active=value==2;options.Invalidate();Invalidate();
            if(value==1)RefreshPeople();
            if(value==2)SyncOptions();
            if(show){unread=0;fold.Text="−";log.SelectionStart=log.TextLength;log.ScrollToCaret();}
        }
        void Arrange(){
            int w=ClientSize.Width,h=ClientSize.Height;
            if(iconOnly){grip.Visible=false;return;}
            close.Left=w-53;fold.Left=w-84;options.Left=w-115;
            selfName.Width=Math.Max(0,w-327);
            grip.Visible=!collapsed;
            if(collapsed)return;
            log.SetBounds(25,66,w-69,h-141);
            scroll.SetBounds(w-38,58,22,h-128);
            field.SetBounds(27,h-53,w-142,31);entry.Width=field.Width-16;
            send.SetBounds(w-104,h-59,84,43);
            grip.Location=new Point(w-22,h-22);
            settings.SetBounds(22,65,w-44,h-85);
            people.SetBounds(22,65,w-44,h-85);
            SyncOptions();LayoutPeople();Invalidate();
        }
        static int Clamp(int n,int min,int max){return Math.Max(min,Math.Min(max,n));}
        Rectangle Viewport(){
            if(game==null)return Screen.PrimaryScreen.WorkingArea;
            Rectangle r;Point pt=Point.Empty;
            if(IsIconic(target)||!GetClientRect(target,out r)||!ClientToScreen(target,ref pt)||r.Width<1||r.Height<1)return Rectangle.Empty;
            return new Rectangle(pt,r.Size);
        }
        void Position(){
            if(game!=null&&!TargetExists()){Close();return;}
            if(dragging)return;
            var area=Viewport();if(area.IsEmpty)return;
            int w=Math.Min(box.Width,area.Width),h=Math.Min(box.Height,area.Height);
            int dx=area.Width-w,dy=area.Height-h;
            int x=box.X<0?Math.Max(0,dx-20):(int)Math.Round(dx*box.X/10000.0);
            int y=box.Y<0?(game==null?Math.Max(0,dy-24):dy/2):(int)Math.Round(dy*box.Y/10000.0);
            var bounds=new Rectangle(area.X+x,area.Y+y,w,collapsed?Header:h);
            if(iconOnly){
                // Anchor at the former close button without changing the saved expanded bounds.
                int side=Math.Min(ChatIcon.Side,Math.Min(w,h));
                bounds=new Rectangle(area.X+x+Math.Max(0,w-side-14),area.Y+y+Math.Min(5,h-side),side,side);
            }
            bool layout=!placed || bounds.Size!=Size || previousArea.Size!=area.Size;
            if(bounds!=Bounds)Bounds=bounds;
            placed=true;previousArea=area;
            if(layout)Arrange();
        }
        void InstallDrag(Control c,bool resize){
            c.Cursor=resize?Cursors.SizeNWSE:Cursors.SizeAll;
            Point start=Point.Empty;
            Rectangle initial=Rectangle.Empty;
            c.MouseDown+=delegate(object sender,MouseEventArgs e){
                if(iconOnly||e.Button!=MouseButtons.Left||dragging||(!resize&&c==this&&e.Y>Header))return;
                start=c.PointToScreen(e.Location);initial=Bounds;dragging=true;c.Capture=true;
            };
            c.MouseMove+=delegate(object sender,MouseEventArgs e){
                if(!c.Capture||!dragging)return;
                var area=Viewport();if(area.IsEmpty)return;
                Point p=c.PointToScreen(e.Location);int dx=p.X-start.X,dy=p.Y-start.Y;
                if(resize){
                    box.Width=Clamp(initial.Width+dx,380,Math.Min(760,area.Right-initial.Left));
                    box.Height=Clamp(initial.Height+dy,250,Math.Min(580,area.Bottom-initial.Top));
                    Size=new Size(Math.Min(box.Width,area.Width),Math.Min(box.Height,area.Height));Arrange();
                }else{
                    Location=new Point(Clamp(initial.X+dx,area.Left,area.Right-Width),
                        Clamp(initial.Y+dy,area.Top,area.Bottom-Math.Min(box.Height,area.Height)));
                }
                box.X=Clamp((int)Math.Round((Left-area.Left)*10000.0/Math.Max(1,area.Width-Width)),0,10000);
                box.Y=Clamp((int)Math.Round((Top-area.Top)*10000.0/Math.Max(1,area.Height-box.Height)),0,10000);
                Changed();
            };
            c.MouseUp+=delegate{if(c.Capture)c.Capture=false;};
            c.MouseCaptureChanged+=delegate{
                if(dragging&&!c.Capture){dragging=false;Position();SaveView();}
            };
        }
        void Collapse(bool small){
            collapsed=small;fold.Text=small?"+":"−";Position();ShowPage(0);
            if(small)ReturnFocus();
        }
        void Changed(){
            dirty=true;saveLater.Stop();saveLater.Start();
        }
        void SaveView(){
            saveLater.Stop();
            if(!dirty)return;
            dirty=!view.Save(nick);
            if(dirty&&!ended)Add("","설정을 저장하지 못했습니다. 폴더 권한을 확인해 주세요.");
        }
        void DisposeView(){
            SaveView();saveLater.Dispose();presenceTimer.Dispose();hints.Dispose();iconMenu.Dispose();
            smallText.Dispose();heading.Dispose();
        }
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);
            if(iconOnly)return;
            Bronze.Frame(e.Graphics,Width,Height,collapsed);
            if(!collapsed){
                if(page==0)Bronze.Input(e.Graphics,Width,Height);
                else using(var b=new SolidBrush(ink))e.Graphics.FillRectangle(b,14,Height-70,Width-28,55);
            }
        }
    }
}
