using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using System.Drawing;

// Korean 101-key input adapter for the configured 5.4.8 game client.
// No keyboard hook, no text capture, no global hotkey or simulated keystrokes.
sealed class GameIme : IDisposable {
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
    [DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(uint tid);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("imm32.dll")] static extern IntPtr ImmGetDefaultIMEWnd(IntPtr hwnd);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr hwnd,uint msg,IntPtr w,IntPtr l,uint flags,uint timeout,out IntPtr result);
    const int VK_HANGUL=0x15, VK_RMENU=0xA5;
    const uint WM_IME_CONTROL=0x283,WM_IME_NOTIFY=0x282;
    const int IMC_GETCONVERSIONMODE=1,IMC_SETCONVERSIONMODE=2,IMN_SETCONVERSIONMODE=6;
    readonly Process target;
    readonly NotifyIcon tray=new NotifyIcon();
    readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
    readonly Mutex owner;
    bool disposed;

    GameIme(Process game,Mutex gate){target=game;owner=gate;}

    // The launcher owns this session on its UI thread. Never attach to an
    // unrelated copy of the game or compete with the old desktop helper.
    internal static GameIme Attach(Process launched,string client){
        if(launched==null || !Discovery.ValidExe(client))return null;
        Process game=Process.GetProcessById(launched.Id);
        Mutex gate=null;
        try{
            if(game.HasExited || game.StartTime!=launched.StartTime ||
               !ServerFiles.SamePath(client,game.MainModule.FileName))return null;
            bool created;
            gate=new Mutex(false,@"Local\Panda81ImeHotkey",out created);
            if(!created)return null;
            var session=new GameIme(game,gate);
            game=null;gate=null;
            try{
                session.tray.Icon=SystemIcons.Application;
                session.Status("오른쪽 Alt");
                session.tray.ContextMenu=new ContextMenu(new[]{
                    new MenuItem("이번 게임에서 한영 도우미 끄기",delegate{session.Dispose();})
                });
                session.tray.Visible=true;
                session.timer.Interval=100;
                session.timer.Tick+=session.OnTick;
                session.timer.Start();
                return session;
            }catch{session.Dispose();throw;}
        }finally{
            if(game!=null)game.Dispose();
            if(gate!=null)gate.Dispose();
        }
    }
    public void Dispose(){
        if(disposed)return;
        disposed=true;
        timer.Stop();timer.Dispose();
        tray.Visible=false;
        if(tray.ContextMenu!=null)tray.ContextMenu.Dispose();
        tray.Dispose();target.Dispose();owner.Dispose();
    }
    void OnTick(object sender,EventArgs args){
        try{Tick();}catch(Exception){Dispose();}
    }
    IntPtr previous;
    int baseline=-1, lastSample, downAt;
    bool held, armed;
    int taps, switched, handled;
    // Korean 101-key layouts can report a short VK_HANGUL pulse between
    // samples. Consume both keys every time. The recent-press bit is only
    // a fallback, since other programs can clear it before our next tick.
    const int HeldBit=0x8000, PressBit=1;
    static int State(int key) {return GetAsyncKeyState(key)&(HeldBit|PressBit);}
    static bool Modified() {
        return (State(0xA4)|State(0x10)|State(0x11)|State(0x5B)|State(0x5C))!=0;
    }
    internal static bool Pulse(int flags,bool wasDown){return !wasDown && flags==PressBit;}
    IntPtr Game() {
        IntPtr hwnd=GetForegroundWindow();
        uint pid; uint tid=GetWindowThreadProcessId(hwnd,out pid);
        if(pid!=target.Id || ((long)GetKeyboardLayout(tid)&65535)!=0x412) return IntPtr.Zero;
        return hwnd;
    }
    static int Request(IntPtr w,uint m,int p,int q){
        IntPtr r;
        if(w==IntPtr.Zero || SendMessageTimeout(w,m,(IntPtr)p,(IntPtr)q,2,50,out r)==IntPtr.Zero)return -1;
        return unchecked((int)r.ToInt64());
    }
    static int Mode(IntPtr w){return Request(w,WM_IME_CONTROL,IMC_GETCONVERSIONMODE,0);}
    void Status(string s) {
        tray.Text=String.Format("판다리아 한/영  ·  {0}  ({1}/{2}/{3})",s,taps,switched,handled);
    }
    internal static int Desired(int before,int current){
        if(before<0 || current<0 || ((before^current)&1)!=0)return -1;
        return current^1;
    }
    void Change(IntPtr hwnd) {
        if(Game()!=hwnd)return;
        taps++;
        IntPtr ime=ImmGetDefaultIMEWnd(hwnd);
        int m=Mode(ime), next=Desired(baseline,m);
        if(m<0||baseline<0){Status("입력기 미연결");return;}
        if(next<0){handled++;Status("기본 전환");return;}
        if(Game()!=hwnd)return;
        Request(ime,WM_IME_CONTROL,IMC_SETCONVERSIONMODE,next);
        int after=Mode(ime);
        if(after<0 || (after&1)!=(next&1)){Status("전환 미확인");return;}
        if(Game()==hwnd)Request(hwnd,WM_IME_NOTIFY,IMN_SETCONVERSIONMODE,0);
        switched++;Status((after&1)==1?"한":"영");
    }
    void Tick() {
        if(target.HasExited){Dispose();return;}
        var w=Game();int now=Environment.TickCount;
        if(w==IntPtr.Zero){
            previous=w;held=armed=false;baseline=-1;
            if(timer.Interval!=100)timer.Interval=100;
            return;
        }
        if(timer.Interval!=10)timer.Interval=10;
        int flags=State(VK_HANGUL)|State(VK_RMENU);
        bool down=(flags&HeldBit)!=0;
        bool chord=Modified();
        if(previous!=w){
            // Discard recent-press bits accumulated outside this game.
            previous=w;armed=false;held=down;lastSample=now;baseline=Mode(ImmGetDefaultIMEWnd(w));return;
        }
        bool pulse=Pulse(flags,held);
        if((down && !held)||pulse){downAt=now;armed=!chord;}
        if(down && chord)armed=false;
        if((!down && held)||pulse){
            if(armed && !chord && unchecked((uint)(now-downAt))<550)Change(w);
            armed=false;lastSample=now;baseline=Mode(ImmGetDefaultIMEWnd(w));
        }
        held=down;
        if(!held && unchecked((uint)(now-lastSample))>=125){
            lastSample=now;baseline=Mode(ImmGetDefaultIMEWnd(w));
        }
    }
}
