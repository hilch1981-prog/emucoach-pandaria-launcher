using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using ChatOverlay;

partial class Main {
    Btn bCommunity;
    // A per-launch choice, never shared with the next click or a server start.
    bool ConfirmGameChat(out bool withChat){
        withChat=false;
        if(!Cloud.Ready)return true;
        using(var dialog=new ChatSettings(true)){
            var result=dialog.ShowDialog(this);
            if(result==DialogResult.No)return true;
            if(result==DialogResult.OK && dialog.OpenNow){withChat=true;return true;}
        }
        Say("게임 시작을 취소했습니다.");
        return false;
    }

    void ChatDialog(){
        var previous=activePage;
        try{
            AccentPage(bCommunity);
            using(var dialog=new ChatSettings()){
                if(dialog.ShowDialog(this)!=DialogResult.OK || !dialog.OpenNow)return;
                // Only the game started by this launcher may own the chat window.
                if(gamePid>0 && launchedGame!=null){
                    try{
                        using(var p=Process.GetProcessById(gamePid)){
                            if(!p.HasExited && ServerFiles.SamePath(p.MainModule.FileName,launchedGame) &&
                               p.StartTime>=gameRequested.AddSeconds(-1)){
                                StartChat(p,launchedGame);return;
                            }
                        }
                    }catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
                }
                LaunchChat("--community-window",client);
            }
        }catch(Exception){Say("통합 채팅을 열지 못했습니다. 게임은 계속 실행할 수 있습니다.",true);}
        finally{if(!IsDisposed && activePage==bCommunity)AccentPage(previous);}
    }

    static void LaunchChat(string args,string selected=null){
        var start=new ProcessStartInfo(Application.ExecutablePath,args){
            UseShellExecute=false,WorkingDirectory=Discovery.AppBase
        };
        if(!string.IsNullOrEmpty(selected))start.EnvironmentVariables[GameChatFont.ClientVariable]=selected;
        using(Process.Start(start)){}
    }
    void StartChat(Process game,string path){
        try{
            if(game==null || !ChatOptions.Load().Enabled || !Discovery.ValidExe(path))return;
            LaunchChat("--overlay "+game.Id+" "+game.StartTime.ToUniversalTime().Ticks,path);
        }catch(Exception){Say("통합 채팅 실행 실패 · 게임은 계속 실행됩니다.",true);}
    }

    // Leave setup, login, update relay and normal startup entirely with the original entry point.
    static bool HandleChatArgs(){
        var args=Environment.GetCommandLineArgs().Skip(1).ToArray();
        if(args.Length==0 || (args[0]!="--overlay" && args[0]!="--community-window" && args[0]!="--chat-settings"))return false;
        try{
            if(args.Length==1 && args[0]=="--chat-settings"){
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using(var dialog=new ChatSettings()){
                    if(dialog.ShowDialog()==DialogResult.OK && dialog.OpenNow)LaunchChat("--community-window");
                }
                return true;
            }
            var profile=ChatOptions.Load();
            if(!profile.Enabled)Environment.ExitCode=2;
            else if(args.Length==1 && args[0]=="--community-window")Environment.ExitCode=Overlay.RunChat(profile.Nick,null);
            else Environment.ExitCode=OverlayEntry(args,profile.Nick);
        }catch(Exception){Environment.ExitCode=3;}
        return true;
    }

    static int OverlayEntry(string[] args,string nick){
        int pid;long ticks;
        if(args.Length!=3 || args[0]!="--overlay" || !int.TryParse(args[1],out pid) || !long.TryParse(args[2],out ticks))return 2;
        using(var game=Process.GetProcessById(pid)){
            if(!Discovery.ValidExe(game.MainModule.FileName)||game.StartTime.ToUniversalTime().Ticks!=ticks)return 2;
            var start=Stopwatch.StartNew();
            while(!game.HasExited && start.Elapsed.TotalMinutes<6){
                game.Refresh();
                if(game.MainWindowHandle!=IntPtr.Zero && !game.HasExited && game.Responding){
                    var profile=ChatOptions.Load();
                    if(!profile.Enabled || profile.Nick!=nick)return 2;
                    int result=Overlay.RunChat(nick,game);
                    if(result!=2)return result;
                }
                Thread.Sleep(500);
            }
        }
        return 2;
    }
}
