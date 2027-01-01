using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace ChatOverlay {
    internal sealed class ChatOptions {
        internal const string Service="Firebase";
        internal const string Channel="공용 라운지";
        internal static readonly string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PandariaLauncher\\Lounge");
        static string SettingsPath {get{return Path.Combine(Folder,"chat-v1.txt");}}
        static string Consent {get{return Service+" "+Cloud.Project+" v3";}}
        internal bool Enabled,LauncherCount;
        internal string Nick="Panda"+Guid.NewGuid().ToString("N").Substring(0,6);
        internal string[] Muted=new string[0];
        internal static bool Valid(string value){return Regex.IsMatch(value,@"\A[가-힣A-Za-z][가-힣A-Za-z0-9_]{0,11}\z");}
        internal static ChatOptions Load(){
            var defaults=new ChatOptions();
            try {
                if(!File.Exists(SettingsPath)||new FileInfo(SettingsPath).Length>4096)return defaults;
                string[] rows=File.ReadAllLines(SettingsPath);
                if(rows.Length<2||!Valid(rows[1]))return defaults;
                defaults.Nick=rows[1];
                defaults.Muted=rows.Skip(2).Where(Valid).Take(64).ToArray();
                defaults.LauncherCount=Cloud.Ready && rows[0]==Consent+" count";
                defaults.Enabled=Cloud.Ready && (defaults.LauncherCount||rows[0]==Consent);
            }catch(IOException){}catch(UnauthorizedAccessException){}
            return defaults;
        }
        internal void Save(){
            if(!Valid(Nick)||Muted.Length>64||Muted.Any(x=>!Valid(x)))throw new InvalidDataException();
            Directory.CreateDirectory(Folder);
            string tmp=Path.Combine(Folder,Guid.NewGuid().ToString("N")+".tmp");
            try {
                File.WriteAllLines(tmp,new[]{Enabled?Consent+(LauncherCount?" count":""):"off",Nick}.Concat(Muted),new UTF8Encoding(false));
                if(File.Exists(SettingsPath))File.Replace(tmp,SettingsPath,null);else File.Move(tmp,SettingsPath);
            } finally {if(File.Exists(tmp))File.Delete(tmp);}
        }
    }
    internal sealed class ChatSettings : Form {
        readonly Color bg=Color.FromArgb(18,28,42),light=Color.FromArgb(163,187,209),accent=Color.FromArgb(103,235,197);
        readonly TextBox nick=new TextBox(),muted=new TextBox();
        readonly CheckBox yes=new CheckBox(),count=new CheckBox();
        readonly Label error=new Label();
        readonly Button open;
        internal bool OpenNow;
        T Put<T>(T c,int x,int y,int w,int h) where T:Control {
            c.SetBounds(x,y,w,h);Controls.Add(c);return c;
        }
        void LabelText(string text,int x,int y,int w,int h,Color color,float size,bool bold=false){
            Put(new Label{Text=text,ForeColor=color,Font=new Font("Malgun Gothic",size,bold?FontStyle.Bold:FontStyle.Regular)},x,y,w,h);
        }
        Button Command(string text,int x,int w,Color fill,Color ink){
            var b=Put(new Button{Text=text,FlatStyle=FlatStyle.Flat,BackColor=fill,ForeColor=ink,Cursor=Cursors.Hand},x,433,w,39);
            b.FlatAppearance.BorderSize=0;return b;
        }
        void Link(string label,string path,int x,int w) {
            var l=Put(new LinkLabel{Text=label,LinkColor=accent,VisitedLinkColor=accent},x,304,w,26);
            l.LinkClicked+=delegate{try{Process.Start(new ProcessStartInfo("https://firebase.google.com/"+path){UseShellExecute=true});}catch{error.Text="브라우저를 열 수 없습니다.";}};
        }
        internal ChatSettings(bool forGame=false,bool hasGame=false){
            var config=ChatOptions.Load();
            Text="통합 채팅 설정";BackColor=bg;ForeColor=Color.White;
            StartPosition=forGame?FormStartPosition.CenterParent:FormStartPosition.CenterScreen;
            FormBorderStyle=FormBorderStyle.FixedDialog;MinimizeBox=MaximizeBox=false;
            Font=new Font("Malgun Gothic",10);AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(564,496);
            LabelText("통합 채팅",24,18,208,40,ForeColor,17,true);
            LabelText(ChatOptions.Service+"    "+ChatOptions.Channel,253,28,300,25,accent,10,true);
            LabelText("채팅 닉네임",26,76,126,30,ForeColor,10,true);
            nick.Text=config.Nick;nick.MaxLength=12;Put(nick,157,72,198,30);
            LabelText("한글·영문으로 시작 · 1~12자",367,77,192,24,light,9);
            LabelText("숨길 닉네임",26,124,126,30,ForeColor,10,true);
            muted.Text=string.Join(", ",config.Muted);muted.MaxLength=895;Put(muted,157,120,380,30);
            LabelText("쉼표로 구분하세요. 숨긴 사용자는 접속 인원에 포함됩니다.",157,151,396,26,light,9);
            Put(new Panel{BackColor=Color.FromArgb(53,73,91)},26,186,511,1);
            string info="공용 채팅입니다. Google Firebase에 IP와 익명 ID가 전달됩니다.\n참여자도 닉네임과 메시지를 보거나 저장할 수 있습니다.\n종료 실패 시 마지막 글이 남을 수 있습니다. 개인정보를 입력하지 마세요.";
            LabelText(info,26,207,520,96,ForeColor,10);
            Link("이용약관","terms",26,86); Link("개인정보 안내","support/privacy",119,140);
            if(!Cloud.Ready){
                error.Text="이 빌드에는 채팅 설정이 없습니다. 정식 런처로 업데이트하세요.";
                yes.Visible=false;
            }
            yes.Text="안내와 약관에 동의하고 게임 시작 시 채팅에 자동 접속";yes.Checked=Cloud.Ready&&config.Enabled;
            Put(yes,26,333,517,27);
            count.Text="런처에 통합 채팅 접속 인원 표시 (Firebase 공용 방 조회)";
            count.Visible=Cloud.Ready;count.Enabled=yes.Checked;
            count.Checked=config.LauncherCount||!config.Enabled;
            yes.CheckedChanged+=delegate{count.Enabled=yes.Checked;};
            Put(count,26,360,517,27);
            error.ForeColor=Color.FromArgb(255,184,128);Put(error,26,390,526,39);
            nick.TextChanged+=delegate{error.Text="";};
            muted.TextChanged+=delegate{error.Text="";};
            var cancel=Command("취소",26,88,Color.FromArgb(41,55,73),ForeColor);
            cancel.DialogResult=DialogResult.Cancel;CancelButton=cancel;
            if(!forGame && !hasGame){
                var onlySave=Command("설정 저장",372,165,accent,bg);
                onlySave.Click+=delegate{Apply(false);};
                AcceptButton=onlySave;
                if(Cloud.Ready)LabelText("채팅창은 게임 화면에서만 표시됩니다.",26,387,500,21,light,9);
                error.SetBounds(26,408,526,23);
                return;
            }
            if(forGame){
                var skip=Command("채팅 없이 시작",215,145,Color.FromArgb(41,55,73),ForeColor);
                skip.DialogResult=DialogResult.No;
                Shown+=delegate{nick.Focus();nick.SelectAll();};
            }else{
                var save=Command("설정 저장",234,128,Color.FromArgb(41,55,73),ForeColor);
                save.Click+=delegate{Apply(false);};
            }
            open=Command(forGame?"저장 후 게임 시작":"게임에서 채팅 열기",372,165,accent,bg);
            Action refresh=delegate{
                open.Enabled=Cloud.Ready&&yes.Checked;
                if(forGame)AcceptButton=open.Enabled?open:null;
                open.BackColor=open.Enabled?accent:Color.FromArgb(94,112,129);
            };
            refresh();yes.CheckedChanged+=delegate{refresh();};
            open.Click+=delegate{Apply(true);};
        }
        void Apply(bool connect){
            string n=nick.Text.Trim();
            if(!ChatOptions.Valid(n)){error.Text="한글·영문으로 시작하고 한글, 영문, 숫자, 밑줄만 입력하세요.";return;}
            var list=muted.Text.Split(',').Select(x=>x.Trim()).Where(x=>x!="").Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if(list.Length>64||list.Any(x=>!ChatOptions.Valid(x))){error.Text="숨길 닉네임을 확인하세요. 최대 64명까지 가능합니다.";return;}
            if(connect&&(!Cloud.Ready||!yes.Checked))return;
            try{new ChatOptions{Enabled=yes.Checked,LauncherCount=yes.Checked&&count.Checked,Nick=n,Muted=list}.Save();}
            catch(Exception){error.Text="설정을 저장하지 못했습니다. 폴더 권한을 확인하세요.";return;}
            OpenNow=connect;DialogResult=DialogResult.OK;
        }
    }
}
