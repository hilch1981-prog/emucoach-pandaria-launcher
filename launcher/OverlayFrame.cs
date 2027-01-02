using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.InteropServices;

namespace ChatOverlay {
    sealed partial class Overlay {
        static readonly Color ink=Color.Black,bar=Color.FromArgb(44,43,39),
            jade=Color.FromArgb(82,63,39),mint=Color.FromArgb(104,232,83),
            gold=Color.FromArgb(255,194,47),muted=Color.FromArgb(197,191,172);
        readonly JadeButton up=new JadeButton("위로","up"),down=new JadeButton("아래로","down"),latest=new JadeButton("맨 아래로","latest");
        readonly Label prefix=new Label();
        GameChatFont chatFace;
        Font channelFont,headerFont;
        int channelPixels,headerPixels;
        static readonly Color clearKey=Color.FromArgb(1,0,2);
        void ScaleChat(int viewportHeight){
            float factor=game==null?1f:Math.Max(.85f,Math.Min(1.45f,viewportHeight/768f));
            int head=Math.Min(ClientSize.Width<450?13:18,(int)Math.Round(Appearance.DefaultSize*factor));
            if(headerPixels!=head){
                headerPixels=head;
                var oldHeader=headerFont;
                headerFont=new Font("Malgun Gothic",head,FontStyle.Bold,GraphicsUnit.Pixel);
                title.Font=count.Font=selfName.Font=headerFont;
                if(oldHeader!=null)oldHeader.Dispose();
            }
            int pixels=(int)Math.Round(view.FontSize*factor);
            int step=(int)Math.Round(view.FontSize*factor*16/Appearance.DefaultSize);
            if(channelPixels==pixels&&log.LineHeight==step)return;
            channelPixels=pixels;
            var old=channelFont;
            channelFont=chatFace.Create(pixels);
            log.SetMetrics(channelFont,step,chatFace.Loaded);
            prefix.Font=entry.Font=channelFont;
            if(old!=null)old.Dispose();
        }
        readonly Font smallText=new Font("Malgun Gothic",9);
        readonly Panel field=new Panel(),grip=new BronzeGrip(),settings=new Panel(),people=new Panel();
        readonly BronzeLabel title=new BronzeLabel(),selfName=new BronzeLabel();
        readonly Label alphaLabel=new Label();
        readonly JadeButton options=new JadeButton("설정","settings"),
            close=new JadeButton("×","close"),alerts=new JadeButton(""),reset=new JadeButton("기본값 복원");
        readonly JadeButton positionLock=new JadeButton("위치 고정","lock"),
            smaller=new JadeButton("−"),larger=new JadeButton("+"),defaultFont=new JadeButton("기본 13");
        readonly Label fontValue=new Label();
        readonly JadeScale scale=new JadeScale(),fontScale=new JadeScale{
            Minimum=Appearance.MinSize,Maximum=Appearance.MaxSize,Step=1,AccessibleName="글자 크기"};
        readonly Label hint=new Label();
        readonly ToolTip hints=new ToolTip();
        readonly JadeButton[] sizes={new JadeButton("작게"),new JadeButton("기본"),new JadeButton("크게")};
        readonly Size[] presets={new Size(380,250),new Size(568,256),new Size(690,318)};
        readonly System.Windows.Forms.Timer saveLater=new System.Windows.Forms.Timer{Interval=320};
        Appearance view;
        LayoutBox box;
        bool placed,dirty,dragging;
        Rectangle previousArea;
        int page;
        const int Header=31;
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
            Put(this,b,0,2,27,32,hint);
        }
        void BuildView(){
            DoubleBuffered=true;ResizeRedraw=true;
            string exe=Environment.GetEnvironmentVariable(GameChatFont.ClientVariable);
            if(game!=null)try{exe=game.MainModule.FileName;}catch(System.ComponentModel.Win32Exception){}
            chatFace=GameChatFont.Load(exe);
            view=Appearance.Load(nick);
            PickBox();
            saveLater.Tick+=delegate{SaveView();};
            if(game!=null)TransparencyKey=clearKey;
            BackColor=Surface;ForeColor=Color.FromArgb(248,232,197);
            Opacity=view.Opacity/100.0;
            title.Text="통합 채팅";title.ForeColor=gold;
            title.BackColor=selfName.BackColor=count.BackColor=Color.Transparent;
            count.Font=selfName.Font=bold;count.Cursor=Cursors.Hand;
            selfName.Text=nick;selfName.ForeColor=gold;
            Put(this,title,22,11,88,39,"끌어서 위치 이동");
            Put(this,count,115,11,94,39,"참여자 및 차단 관리");
            Put(this,selfName,211,11,55,39,nick);
            Tool(positionLock,"위치 고정");
            positionLock.Click+=delegate{
                box.Locked=!box.Locked;
                SyncLock();SyncOptions();Changed();SaveView();
            };
            Tool(options,"채팅창 설정");Tool(fold,"접기 / 펼치기");Tool(close,"아이콘으로 줄이기");
            title.Click+=delegate{
                if(dragged)return;
                if(page!=0)ShowPage(0);else if(Docked)Collapse(!collapsed);
            };
            count.Click+=delegate{ShowPage(page==1?0:1);};
            options.Click+=delegate{ShowPage(page==2?0:2);};
            fold.Click+=delegate{Collapse(!collapsed);};
            close.Click+=delegate{SetIconMode(true);};
            BuildIcon();
            log.BackColor=BackColor;
            Put(this,log,14,55,350,130);
            Put(this,up,0,0,34,34,"위로 스크롤");
            Put(this,down,0,0,34,34,"아래로 스크롤");
            Put(this,latest,0,0,34,34,"최신 메시지로 이동");
            up.Click+=delegate{log.ScrollBy(-3);};
            down.Click+=delegate{log.ScrollBy(3);};
            latest.Click+=delegate{log.Latest();};
            field.BackColor=Color.Black;
            prefix.Text="[통합 채팅]:";prefix.TextAlign=ContentAlignment.MiddleLeft;
            prefix.ForeColor=ChannelLog.Channel;prefix.Cursor=Cursors.IBeam;
            prefix.Click+=delegate{if(whisperId!=null)SetWhisper(null,null);entry.Focus();};
            Put(field,prefix,0,0,91,24);
            entry.BorderStyle=BorderStyle.None;entry.BackColor=field.BackColor;entry.ForeColor=ChannelLog.Channel;
            entry.MaxLength=200;entry.ImeMode=ImeMode.NoControl;
            entry.HandleCreated+=delegate{SendMessage(entry.Handle,0x1501,new IntPtr(1),"메시지 입력   ·   Enter로 전송");};
            Put(field,entry,92,1,240,24);Put(this,field,13,0,250,38);
            send.Font=bold;Put(this,send,0,0,34,34,"메시지 전송 · Enter");
            Put(this,grip,0,0,20,20,"끌어서 크기 조절");grip.BringToFront();
            InstallDrag(title,false);InstallDrag(selfName,false);InstallDrag(grip,true);InstallDrag(this,false);
            settings.BackColor=people.BackColor=ink;
            Put(this,settings,16,53,348,180);Put(this,people,16,53,348,180);
            BuildOptions();BuildPeople();SyncLock();
            KeyPreview=true;
            KeyDown+=delegate(object s,KeyEventArgs e){
                if(e.KeyCode==Keys.Escape && page!=0){ShowPage(0);e.Handled=e.SuppressKeyPress=true;}
            };
            Position();
            ShowPage(0);
        }
        void SyncLock(){
            bool locked=box.Locked;
            positionLock.Active=locked;
            positionLock.Text=positionLock.AccessibleName=locked?"위치 고정 해제":"위치 고정";
            hints.SetToolTip(positionLock,locked?"위치 고정 해제":"위치와 크기 고정");
            hints.SetToolTip(title,locked?"위치 고정 중":"끌어서 위치 이동");
            Cursor=selfName.Cursor=locked?Cursors.Default:Cursors.SizeAll;
            title.Cursor=locked?Cursors.Hand:Cursors.SizeAll;
            grip.Visible=!locked&&!collapsed&&!iconOnly;
            hint.Text=locked?"고정 해제 후 이동·크기 조절":"제목줄 이동 · 모서리 크기 조절";
            foreach(var b in sizes)b.Enabled=!locked&&!Docked;
            positionLock.Invalidate();
        }
        void ChangeFontSize(int size){
            view.FontSize=Clamp(size,Appearance.MinSize,Appearance.MaxSize);
            ScaleChat(previousArea.Height);
            Arrange();Changed();
        }
        void BuildOptions(){
            Cap(settings,"창 크기",0);Cap(settings,"글자 크기",30);Cap(settings,"불투명도",60);Cap(settings,"접속 알림",90);Cap(settings,"표시 방식",120);
            for(int i=0;i<sizes.Length;i++){
                int k=i;var b=sizes[k];b.Font=smallText;
                b.Click+=delegate{box.Width=presets[k].Width;box.Height=presets[k].Height;Position();Changed();};
                Put(settings,b,0,0,68,28);
            }
            fontScale.BackColor=ink; fontScale.Changed=ChangeFontSize;
            smaller.Font=larger.Font=fontValue.Font=bold;
            defaultFont.Font=smallText;
            fontValue.ForeColor=mint;fontValue.TextAlign=ContentAlignment.MiddleCenter;
            smaller.AccessibleName="글자 작게";larger.AccessibleName="글자 크게";
            smaller.Click+=delegate{ChangeFontSize(view.FontSize-1);};
            larger.Click+=delegate{ChangeFontSize(view.FontSize+1);};
            defaultFont.Click+=delegate{ChangeFontSize(Appearance.DefaultSize);};
            Put(settings,smaller,91,30,29,28,"글자 작게");
            Put(settings,fontScale,125,30,90,28,"10~24 · 좌우 방향키로도 조절");
            Put(settings,larger,0,30,29,28,"글자 크게");
            Put(settings,fontValue,0,30,36,28,chatFace.Loaded?"게임 기본 글꼴 · 2002L":"게임 기본 글꼴을 확인할 수 없어 맑은 고딕 사용 중");
            Put(settings,defaultFont,0,30,62,28,"게임 기본 채팅 크기로 복원");
            scale.BackColor=ink;
            scale.Changed=delegate(int v){
                view.Opacity=Clamp(v,55,100);Opacity=view.Opacity/100.0;Changed();SyncOptions();
            };
            Put(settings,scale,91,60,120,28,"55~100% · 좌우 방향키로도 조절");
            alphaLabel.TextAlign=ContentAlignment.MiddleCenter;alphaLabel.ForeColor=mint;alphaLabel.Font=bold;
            Put(settings,alphaLabel,0,60,64,28);
            alerts.Font=smallText;
            alerts.Click+=delegate{view.Notices=!view.Notices;pendingLeaves.Clear();SyncOptions();Changed();};
            Put(settings,alerts,91,90,200,28,"차단한 사용자의 알림은 표시하지 않습니다.");
            dock.Font=smallText;
            dock.Click+=delegate{SetDock(!view.Dock);};
            Put(settings,dock,91,120,200,28,"게임 기본 채팅창 위에 겹쳐 탭처럼 열고 접습니다.");
            dock.Enabled=game!=null;
            reset.Font=smallText;
            reset.Click+=delegate{
                if(view.Dock){view.Docked=new LayoutBox();SetDock(false);}
                box.Width=presets[1].Width;box.Height=presets[1].Height;box.X=box.Y=-1;
                box.Locked=false;view.FontSize=Appearance.DefaultSize;SyncLock();placed=false;
                view.Opacity=100;Opacity=1;view.Notices=true;pendingLeaves.Clear();Position();SyncOptions();Changed();
            };
            Put(settings,reset,0,0,106,28,"위치, 잠금, 크기, 글자, 불투명도와 알림 초기화 · 차단 목록 유지");
            hint.Font=smallText;hint.ForeColor=muted;hint.TextAlign=ContentAlignment.MiddleLeft;
            Put(settings,hint,0,151,216,28);
        }
        void SyncOptions(){
            int w=settings.Width;
            int bw=(w-105)/3;
            for(int i=0;i<sizes.Length;i++){
                sizes[i].SetBounds(91+(bw+6)*i,0,bw,28);
                sizes[i].Active=box.Width==presets[i].Width&&box.Height==presets[i].Height;
                sizes[i].Invalidate();
            }
            defaultFont.Left=w-64;fontValue.Left=defaultFont.Left-38;larger.Left=fontValue.Left-31;
            fontScale.Width=larger.Left-fontScale.Left-5;fontScale.Percent=view.FontSize;fontScale.Invalidate();
            fontValue.Text=view.FontSize.ToString();
            smaller.Enabled=view.FontSize>Appearance.MinSize;larger.Enabled=view.FontSize<Appearance.MaxSize;
            scale.Width=w-158;scale.Percent=view.Opacity;scale.Invalidate();
            alphaLabel.Left=w-64;alphaLabel.Text=view.Opacity+"%";
            alerts.Width=w-93;alerts.Text=view.Notices?"접속 · 퇴장 알림 켜짐":"접속 · 퇴장 알림 꺼짐";
            alerts.Active=view.Notices;alerts.Invalidate();
            dock.Width=w-93;dock.Text=view.Dock?"기본 채팅창에 합침":"따로 띄우기";
            dock.Active=view.Dock;dock.Invalidate();
            reset.Left=w-108;reset.Top=151;
        }
        void ShowPage(int value){
            if(collapsed&&value!=0){collapsed=false;fold.Text="−";Position();}
            page=value;bool show=value==0&&!collapsed;
            AcceptButton=show?send:null;
            up.Visible=down.Visible=latest.Visible=log.Visible=field.Visible=send.Visible=show;
            title.Selected=value==0;count.Selected=value==1;selfName.Selected=value==2;
            title.Invalidate();count.Invalidate();selfName.Invalidate();
            people.Visible=value==1;settings.Visible=value==2;
            options.Active=value==2;options.Invalidate();Invalidate();
            if(value==1)LoadPeople();else {peopleRequest++;lastMembers=null;}
            if(value==2)SyncOptions();
            if(show){unread=0;fold.Text="−";log.Latest();}
        }
        void Arrange(){
            int w=ClientSize.Width,h=ClientSize.Height;
            if(iconOnly){grip.Visible=false;return;}
            close.Left=w-29;fold.Left=w-57;options.Left=w-85;positionLock.Left=w-113;
            int start=w<450?16:32;
            int tab=w<450?80:Math.Max(71,headerPixels*6);
            int cap=Math.Min(31,headerPixels+12);
            positionLock.Height=options.Height=fold.Height=close.Height=cap-3;
            title.SetBounds(start,0,tab,cap);
            count.SetBounds(title.Right+3,0,Math.Max(86,Math.Min(w<450?97:130,headerPixels*6+10)),cap);
            selfName.SetBounds(count.Right+5,0,Math.Max(1,Math.Min(Math.Max(104,TextRenderer.MeasureText(nick,headerFont).Width+16),positionLock.Left-count.Right-8)),cap);
            grip.Visible=!collapsed&&!box.Locked;
            if(collapsed)return;
            int side=Math.Min(34,headerPixels*2);
            int inputHeight=Math.Max(channelPixels+6,entry.PreferredHeight);
            log.SetBounds(side+7,cap+2,w-side-15,h-cap-inputHeight-21);
            int step=Math.Min(side+7,Math.Max(side+2,(h-88-side)/3));
            send.SetBounds(1,h-48-side-3*step,side,side);
            up.SetBounds(1,h-48-side-2*step,side,side);
            down.SetBounds(1,h-48-side-step,side,side);
            latest.SetBounds(1,h-48-side,side,side);
            field.SetBounds(41,h-10-inputHeight,w-57,inputHeight);
            prefix.SetBounds(0,0,TextRenderer.MeasureText(prefix.Text,channelFont).Width+1,inputHeight);
            entry.Left=prefix.Right;entry.Top=Math.Max(0,(field.Height-entry.Height)/2);
            entry.Width=Math.Max(1,field.Width-entry.Left);
            grip.Location=new Point(w-16,h-16);
            settings.SetBounds(22,49,w-44,h-64);
            people.SetBounds(22,49,w-44,h-64);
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
            bool auto=Docked&&box.X<0;
            var frame=auto?DockBounds(area):Rectangle.Empty;
            int w=auto?frame.Width:Math.Min(box.Width,area.Width),h=auto?frame.Height:Math.Min(box.Height,area.Height);
            int dx=area.Width-w,dy=area.Height-h;
            int x=box.X<0?Math.Max(0,dx-20):(int)Math.Round(dx*box.X/10000.0);
            int y=box.Y<0?(game==null?Math.Max(0,dy-24):dy/2):(int)Math.Round(dy*box.Y/10000.0);
            if(auto){x=frame.X;y=frame.Y;}
            var bounds=new Rectangle(area.X+x,area.Y+y,w,collapsed?Header:h);
            if(iconOnly){
                // Anchor at the former close button without changing the saved expanded bounds.
                int side=Math.Min(ChatIcon.Side,Math.Min(w,h));
                bounds=new Rectangle(area.X+x+Math.Max(0,w-side-14),area.Y+y+Math.Min(5,h-side),side,side);
            }
            bool layout=!placed || bounds.Size!=Size || previousArea.Size!=area.Size;
            if(bounds!=Bounds)Bounds=bounds;
            placed=true;previousArea=area;
            if(layout){ScaleChat(area.Height);Arrange();}
        }
        void InstallDrag(Control c,bool resize){
            c.Cursor=resize?Cursors.SizeNWSE:Cursors.SizeAll;
            Point start=Point.Empty;
            Rectangle initial=Rectangle.Empty;
            c.MouseDown+=delegate(object sender,MouseEventArgs e){
                dragged=false;
                if(box.Locked||iconOnly||e.Button!=MouseButtons.Left||dragging||(!resize&&c==this&&e.Y>Header))return;
                start=c.PointToScreen(e.Location);initial=Bounds;dragging=true;c.Capture=true;
            };
            c.MouseMove+=delegate(object sender,MouseEventArgs e){
                if(box.Locked||!c.Capture||!dragging)return;
                var area=Viewport();if(area.IsEmpty)return;
                Point p=c.PointToScreen(e.Location);int dx=p.X-start.X,dy=p.Y-start.Y;
                if(!dragged&&Math.Abs(dx)+Math.Abs(dy)<4)return;
                if(!dragged&&Docked&&box.X<0){
                    // Take over from the measured chat frame only when the user really moves it.
                    var frame=DockBounds(area);
                    box.Width=Clamp(frame.Width,380,LayoutBox.MaxWidth);box.Height=Clamp(frame.Height,250,LayoutBox.MaxHeight);
                }
                dragged=true;
                if(resize){
                    box.Width=Clamp(initial.Width+dx,380,Math.Min(LayoutBox.MaxWidth,area.Right-initial.Left));
                    box.Height=Clamp(initial.Height+dy,250,Math.Min(LayoutBox.MaxHeight,area.Bottom-initial.Top));
                    Size=new Size(Math.Min(box.Width,area.Width),Math.Min(box.Height,area.Height));ScaleChat(area.Height);Arrange();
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
            smallText.Dispose();if(headerFont!=null)headerFont.Dispose();if(channelFont!=null)channelFont.Dispose();
            chatFace.Dispose();
        }
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);
            if(iconOnly)return;
            if(!collapsed && page!=0)e.Graphics.FillRectangle(Brushes.Black,0,36,Width,Height-36);
            if(!collapsed && page==0)Bronze.Input(e.Graphics,new Rectangle(33,field.Top-5,Width-39,field.Height+10));
        }
    }
}
