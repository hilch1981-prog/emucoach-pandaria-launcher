using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ChatOverlay {
    sealed partial class Overlay : Form {
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr w,out Rectangle r);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr w,ref Point pt);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr w);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr w);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr w);
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [DllImport("user32.dll", EntryPoint="SetWindowLongPtrW")] static extern IntPtr SetWindowLongPtr(IntPtr h,int index,IntPtr value);
        [DllImport("user32.dll", EntryPoint="SetWindowLongW")] static extern IntPtr SetWindowLong(IntPtr h,int index,IntPtr value);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,uint relation);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr w,out uint pid);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr w,System.Text.StringBuilder b,int size);
        readonly BronzeLabel count=new BronzeLabel{Lamp=true};
        readonly ChannelLog log=new ChannelLog();
        readonly TextBox entry=new TextBox();
        readonly JadeButton send=new JadeButton("전송","chat"),fold=new JadeButton("−","fold");
        readonly System.Windows.Forms.Timer follow=new System.Windows.Forms.Timer();
        readonly string nick;
        readonly System.Windows.Forms.Timer monitor=new System.Windows.Forms.Timer();
        readonly Process game;
        readonly IntPtr target;
        readonly Font bold=new Font("Malgun Gothic",11,FontStyle.Bold);
        volatile Cloud session;
        readonly RepeatGuard outgoing=new RepeatGuard(),incoming=new RepeatGuard();
        long lastNotice=-3000;
        readonly Stopwatch notices=Stopwatch.StartNew();
        volatile bool ended;
        bool collapsed,online,writing;
        int unread;
        protected override bool ShowWithoutActivation {get {return true;}}
        Overlay(string name,Process owner,EventWaitHandle reveal,EventWaitHandle attach) {
            nick=name; game=owner;
            if(game!=null) target=game.MainWindowHandle;
            Text="통합 채팅 · "+name;
            Font=new Font("Malgun Gothic",10);
            AutoScaleMode=AutoScaleMode.None;
            FormBorderStyle=FormBorderStyle.None;
            StartPosition=FormStartPosition.Manual;
            BuildView();
            send.Click+=delegate {Submit();};
            entry.KeyDown+=delegate(object s,KeyEventArgs e) {
                if(e.KeyCode==Keys.Enter) {e.SuppressKeyPress=true;Submit();}
                if(e.KeyCode==Keys.Escape && whisperId!=null) {e.SuppressKeyPress=true;SetWhisper(null,null);return;}
                if(e.KeyCode==Keys.Escape && game!=null) {e.SuppressKeyPress=true;ReturnFocus();}
            };
            if(game!=null){
                // Prevent the first frame flashing over the launcher while the game loads.
                Opacity=0;
                follow.Interval=80;
                follow.Tick+=delegate {FollowGame();};
            }
            if(Docked)Collapse(true);
            State(false,"연결 중");
            monitor.Interval=750;
            monitor.Tick+=delegate {
                var options=ChatOptions.Load();
                if(!options.Enabled) {Close();return;}
                if(options.Nick!=nick){Close();return;}
                bool opening=attach.WaitOne(0);
                if(opening && game==null){Close();return;}
                if(reveal.WaitOne(0)||opening){
                    if(iconOnly)SetIconMode(false);
                    else if(collapsed)Collapse(false);
                    else ShowPage(0);
                    if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
                    if(game==null || GameInFront())Activate();
                }
            };
            monitor.Start();
            Shown+=delegate {
                // Only our own top-level window receives an owner. No code runs in the game.
                if(game!=null) {
                    if(!TargetExists()) {Close();return;}
                    if(IntPtr.Size==8)SetWindowLongPtr(Handle,-8,target);
                    else SetWindowLong(Handle,-8,target);
                    if(GetWindow(Handle,4)!=target) {Close();return;}
                    FollowGame();
                    if(ended)return;
                    Opacity=view.Opacity/100.0;
                    follow.Start();
                }
                ThreadPool.QueueUserWorkItem(delegate {Listen();});
            };
            FormClosed+=delegate {
                ended=true;follow.Dispose();monitor.Dispose();DisposeView();
                var p=session;if(p!=null)p.Close();
                bold.Dispose();
            };
        }
        protected override CreateParams CreateParams {
            get {
                var cp=base.CreateParams;
                if(target!=IntPtr.Zero) {
                    cp.Parent=target;cp.ExStyle=(cp.ExStyle & ~0x40000)|0x80;
                }
                return cp;
            }
        }
        bool TargetExists() {
            uint pid;
            return game!=null && !game.HasExited && GetWindowThreadProcessId(target,out pid)!=0 && pid==game.Id;
        }
        bool GameInFront(){
            if(IsIconic(target)||!IsWindowVisible(target))return false;
            var front=GetForegroundWindow();
            // The editor and the icon menu may own focus while the user is typing.
            for(int depth=0;front!=IntPtr.Zero && depth<8;depth++){
                if(front==target || front==Handle)return true;
                front=GetWindow(front,4); // GW_OWNER
            }
            return false;
        }
        void FollowGame(){
            if(!TargetExists()){Close();return;}
            if(!GameInFront()){
                if(iconMenu.Visible)iconMenu.Close();
                if(Visible)Hide();
                return;
            }
            Position();
            if(!ended && !Visible)Show();
        }
        void ReturnFocus() {
            if(TargetExists() && ContainsFocus)SetForegroundWindow(target);
        }
        void State(bool ready,string status) {
            online=ready;count.Text=status;
            if(iconOnly)chatIcon.UpdateBadge(unread,ready);
            count.ForeColor=ready?mint:muted;
            entry.Enabled=ready;send.Enabled=ready&&!writing;
            if(!ready)ClearPresence();
            SelectPerson();
        }
        void Post(Action action) {
            if(!ended)try {BeginInvoke(action);} catch(InvalidOperationException){}
        }
        void Listen() {
            int delay=1;
            bool welcomed=false;
            var jitter=new Random(Guid.NewGuid().GetHashCode());
            while(!ended && ChatOptions.Load().Enabled) {
                var chat=new Cloud(nick,incoming);
                session=chat;
                if(ended)return;
                try {
                    bool first=true;
                    chat.Presence=(id,name,up)=>Post(delegate{if(session==chat)ChangePresence(id,name,up);});
                    chat.Whispered=(id,name,text)=>Post(delegate{if(session==chat)ReceiveWhisper(id,name,text);});
                    chat.WhisperReady=()=>Post(delegate{if(session==chat)WhisperChanged(chat);});
                    chat.Listen(n=>{
                        delay=1;
                        Post(delegate {
                            if(session!=chat)return;
                            State(true,"접속 "+n+"명");
                            if(first){
                                if(page==1)LoadPeople();
                                Cloud.TraceEvent(welcomed?"reconnected":"connected");
                                if(!welcomed)Add("",nick+"님, 공용 라운지에 연결됐습니다.");
                                welcomed=true;first=false;
                            }
                        });
                    },(id,sender,text)=>Post(delegate {Receive(id,sender,text);}));
                }
                catch(Exception e) {
                    if(!ended)Cloud.TraceEvent("retry",e);
                } finally {chat.Close(ended);session=null;}
                if(ended)return;
                Post(delegate {State(false,"재접속 중");});
                int ms=delay*1000+jitter.Next(80,410);
                for(int i=0;i<ms&&!ended;i+=100)Thread.Sleep(100);
                delay=Math.Min(6,delay*2);
            }
        }
        void Submit() {
            var p=session;
            string text=entry.Text.Trim();
            if(writing||!online||p==null||!Cloud.ValidText(text))return;
            if(WhisperCommand(p,ref text))return;
            string to=whisperId,toName=whisperName,slot=to==null?"":"dm "+to;
            int wait=outgoing.Check(slot,text,true,false);
            if(wait!=0){
                if(notices.ElapsedMilliseconds-lastNotice>=1500){
                    lastNotice=notices.ElapsedMilliseconds;
                    Add("",wait<0?"보이는 글자를 입력해 주세요.":"연속 전송 제한 · "+wait+"초 뒤 다시 보내세요.");
                }
                return;
            }
            writing=true;send.Enabled=false;
            ThreadPool.QueueUserWorkItem(delegate {
                bool ok=false;
                var result=WhisperResult.Failed;
                try { if(to==null)ok=p.Say(text);else ok=(result=p.Whisper(to,text))==WhisperResult.Sent; }
                catch(IOException){} catch(InvalidOperationException){}
                Post(delegate {
                    writing=false;send.Enabled=online;
                    if(ok){
                        outgoing.Check(slot,text,true,true);
                        if(to!=null)WriteLine(Appearance.Key(to),toName,text,6);
                        if(entry.Text.Trim()==text)entry.Clear();
                    }
                    if(!ok)Add("",result==WhisperResult.Refused?toName+"님에게 보낼 수 없습니다. 퇴장했거나 귓속말을 받지 않습니다.":
                        to!=null&&!p.CanWhisper?WhisperOff:"전송 실패 · 1초 뒤 다시 시도해 주세요.");
                    if(game!=null)ReturnFocus();else entry.Focus();
                });
            });
        }
        static string GateName { get {return @"Local\EC81-Lounge-"+Cloud.Project;} }
        internal static bool Running {
            get {
                try {using(var gate=Mutex.OpenExisting(GateName))return true;}
                catch(WaitHandleCannotBeOpenedException){return false;}
                catch(UnauthorizedAccessException){return true;}
            }
        }
        internal static int RunChat(string nick,Process game) {
            if(game==null)return 2;
            var name=new System.Text.StringBuilder(128);
            GetClassName(game.MainWindowHandle,name,128);
            if(name.ToString()!="GxWindowClass" || game.HasExited)return 2;
            SetProcessDPIAware();Application.EnableVisualStyles();
            if(!ChatOptions.Valid(nick)||!Cloud.Ready)return 2;
            string gateName=GateName;
            // Share a single connection across requests to open the in-game overlay.
            using(var gate=new Mutex(false,gateName))
            using(var reveal=new EventWaitHandle(false,EventResetMode.AutoReset,gateName+"-show"))
            using(var attach=new EventWaitHandle(false,EventResetMode.AutoReset,gateName+"-attach")){
                try{
                    if(!gate.WaitOne(0)){
                        attach.Set();
                        if(!gate.WaitOne(8000))return 0;
                    }
                }catch(AbandonedMutexException){}
                try{
                    reveal.Reset();attach.Reset();
                    Application.Run(new Overlay(nick,game,reveal,attach));
                }finally{gate.ReleaseMutex();}
            }
            return 0;
        }
    }
}
