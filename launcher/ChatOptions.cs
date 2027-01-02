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
        readonly TextBox nick=new TextBox(),muted=new TextBox();
        readonly GoldCheck yes=new GoldCheck(),count=new GoldCheck();
        readonly Label error=new Label();
        readonly Panel fields=new Panel(),privacy=new Panel();
        readonly Btn cancel,save,open,back;
        readonly LinkLabel details;
        readonly bool forGame;
        internal bool OpenNow;

        T Put<T>(Control parent,T c,int x,int y,int w,int h) where T:Control {
            c.SetBounds(x,y,w,h);
            parent.Controls.Add(c);
            return c;
        }
        Label Line(Control parent,string text,int x,int y,int w,int h,Color color,int size=14,bool bold=false,bool right=false){
            return Put(parent,new Label{Text=text,UseMnemonic=false,ForeColor=color,Font=Ui.F(size,bold),
                TextAlign=right?ContentAlignment.MiddleRight:ContentAlignment.MiddleLeft},x,y,w,h);
        }
        Btn Command(Control parent,string text,string glyph,int x,int w,int kind,Action action){
            var b=new Btn(text,glyph,kind,new Rectangle(x,346,w,44),15,(s,e)=>action());
            b.BackColor=Design.Canvas;b.AccessibleName=text;parent.Controls.Add(b);return b;
        }
        LinkLabel Link(Control parent,string text,int x,int y,int w,Action action){
            var l=new LinkLabel{Text=text,AccessibleName=text,TextAlign=ContentAlignment.MiddleLeft,Font=Ui.F(14),
                LinkColor=Ui.Gold,VisitedLinkColor=Ui.Gold,ActiveLinkColor=Ui.White,LinkBehavior=LinkBehavior.HoverUnderline};
            l.LinkClicked+=delegate{action();};
            return Put(parent,l,x,y,w,26);
        }
        void Policy(string path){
            try{Process.Start(new ProcessStartInfo("https://firebase.google.com/"+path){UseShellExecute=true});}
            catch{MessageBox.Show(this,"브라우저를 열 수 없습니다.","통합 채팅",MessageBoxButtons.OK,MessageBoxIcon.Information);}
        }
        void Field(TextBox box,string label,string hint,string text,int limit,int y){
            Line(fields,label,0,y,150,24,Ui.White,15,true);
            Line(fields,hint,152,y,368,24,Ui.Quiet,13,false,true);
            var frame=Put(fields,new Panel{BackColor=Design.Canvas},0,y+30,520,42);
            box.AccessibleName=label;box.AccessibleDescription=hint;
            box.Font=Ui.F(16);box.ForeColor=Ui.White;box.BackColor=Design.Bar;
            box.BorderStyle=BorderStyle.None;box.MaxLength=limit;box.Text=text;
            Put(frame,box,14,(frame.Height-box.PreferredHeight)/2,492,box.PreferredHeight);
            frame.Paint+=(s,e)=>{
                var g=e.Graphics;
                g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using(var path=Pal.Round(new RectangleF(1,1,517,39),8))
                using(var brush=new SolidBrush(Design.Bar))
                using(var pen=new Pen(box.Focused?Ui.Gold:Design.Line,1)){
                    g.FillPath(brush,path);g.DrawPath(pen,path);
                }
            };
            frame.Click+=delegate{box.Focus();};
            box.GotFocus+=delegate{frame.Invalidate();};
            box.LostFocus+=delegate{frame.Invalidate();};
            box.TextChanged+=delegate{error.Text="";};
        }
        void Option(GoldCheck box,string text,bool value,int y){
            box.Text=box.AccessibleName=text;box.Font=Ui.F(15);box.ForeColor=Ui.White;
            box.Checked=value;Put(fields,box,0,y,520,31);
        }
        internal ChatSettings(bool forGame=false,bool hasGame=false){
            this.forGame=forGame;
            var config=ChatOptions.Load();
            Text="통합 채팅 설정";BackColor=Design.Canvas;ForeColor=Ui.White;
            StartPosition=FormStartPosition.CenterParent;
            FormBorderStyle=FormBorderStyle.None;MinimizeBox=MaximizeBox=ShowInTaskbar=false;
            DoubleBuffered=true;AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(576,484);
            Font=Ui.F(14);
            Put(this,fields,28,70,520,393);
            Put(this,privacy,28,70,520,393);privacy.Visible=false;
            var close=Put(this,new Button{Text="×",AccessibleName="닫기",Font=Ui.F(25),BackColor=Design.Bar,
                ForeColor=Ui.Quiet,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand},512,11,40,38);
            close.FlatAppearance.BorderSize=0;close.FlatAppearance.MouseOverBackColor=Design.Shade;
            close.Click+=delegate{if(privacy.Visible)ShowDetails(false);else DialogResult=DialogResult.Cancel;};
            Field(nick,"채팅 닉네임","한글 또는 영문으로 시작 · 1~12자",config.Nick,12,5);
            Field(muted,"숨길 닉네임","여러 명은 쉼표로 구분 · 접속 인원에는 포함",string.Join(", ",config.Muted),895,94);
            Option(yes,"안내와 약관에 동의하고 게임 시작 시 통합 채팅에 접속",Cloud.Ready&&config.Enabled,184);
            Option(count,"런처에 통합 채팅 접속 인원 표시",config.LauncherCount,217);
            bool preference=config.LauncherCount||!config.Enabled;
            count.CheckedChanged+=delegate{if(count.Enabled)preference=count.Checked;};
            yes.Enabled=Cloud.Ready;
            Link(fields,"이용약관",0,257,69,()=>Policy("terms"));
            details=Link(fields,"개인정보 안내",79,257,105,()=>ShowDetails(true));
            Line(fields,"채팅창은 게임 화면에서만 표시됩니다.",187,257,333,26,Ui.Quiet,13,false,true);
            error.ForeColor=Ui.Red;error.TextAlign=ContentAlignment.MiddleLeft;
            Put(fields,error,0,287,520,36);
            fields.Paint+=(s,e)=>{
                Ui.Rule(e.Graphics,0,332,519,332,Design.Line);
                Ui.Rule(e.Graphics,67,265,67,276,Design.Line);
            };
            cancel=Command(fields,"취소","back",0,103,2,()=>{DialogResult=DialogResult.Cancel;});
            cancel.DialogResult=DialogResult.Cancel;
            CancelButton=cancel;
            if(!forGame){
                save=Command(fields,"설정 저장","ok",hasGame?187:372,hasGame?136:148,hasGame?1:0,()=>Apply(false));
                save.Enabled=Cloud.Ready;
            }else{
                var skip=Command(fields,"채팅 없이 시작","play",157,159,1,()=>{DialogResult=DialogResult.No;});
                skip.DialogResult=DialogResult.No;
            }
            if(forGame||hasGame)open=Command(fields,forGame?"저장 후 게임 시작":"게임에서 채팅 열기",forGame?"play":"chat",forGame?325:332,forGame?195:188,0,()=>Apply(true));
            Action refresh=delegate{
                count.Enabled=yes.Checked&&Cloud.Ready;
                count.Checked=count.Enabled&&preference;
                if(open!=null)open.Enabled=Cloud.Ready&&yes.Checked;
                AcceptButton=forGame?(yes.Checked?open:null):save;
            };
            yes.CheckedChanged+=delegate{refresh();};
            refresh();
            if(!Cloud.Ready)error.Text="이 빌드에서는 통합 채팅을 사용할 수 없습니다.";
            Line(privacy,"공용 채팅과 귓속말",0,0,520,30,Ui.Gold,17,true);
            Line(privacy,"참여자는 닉네임과 메시지를 보거나 저장할 수 있습니다.\n귓속말 내용은 암호화하며 상대의 PC에서만 풀 수 있습니다.\n개인정보는 채팅에 입력하지 마세요.",0,31,520,74,Ui.White,15);
            Line(privacy,"연결 정보",0,113,520,30,Ui.Gold,17,true);
            Line(privacy,"채팅에 접속하거나 런처에서 인원을 조회할 때 Google Firebase에\nIP 주소와 익명 ID가 전달됩니다. 귓속말은 시각과 상대 ID도 전달됩니다.",0,146,520,55,Ui.White,15);
            Line(privacy,"메시지와 접속 인원",0,217,520,30,Ui.Gold,17,true);
            Line(privacy,"연결이 갑자기 끊기면 마지막 글이 남을 수 있습니다.\n닉네임을 숨겨도 해당 사용자는 접속 인원에 포함됩니다.",0,250,520,52,Ui.White,15);
            Link(privacy,"Firebase 개인정보 보호 정책 열기",0,309,280,()=>Policy("support/privacy"));
            back=Command(privacy,"설정으로 돌아가기","back",324,196,0,()=>ShowDetails(false));
            Shown+=delegate{nick.Focus();nick.SelectAll();};
        }
        void ShowDetails(bool show){
            fields.Visible=!show;privacy.Visible=show;
            Text=show?"통합 채팅 · 개인정보 안내":"통합 채팅 설정";
            CancelButton=show?back:cancel;
            if(show)back.DialogResult=DialogResult.None;
            AcceptButton=show?back:forGame?(yes.Checked?open:null):save;
            if(show)back.Focus();else details.Focus();
            Invalidate();
        }
        protected override bool ProcessDialogKey(Keys keyData){
            if(privacy.Visible&&keyData==Keys.Escape){ShowDetails(false);return true;}
            return base.ProcessDialogKey(keyData);
        }
        protected override void WndProc(ref Message m){
            base.WndProc(ref m);
            if(m.Msg==0x84&&m.Result==(IntPtr)1){
                var pt=PointToClient(new Point(unchecked((int)m.LParam.ToInt64())));
                if(pt.Y<60&&pt.X<508)m.Result=(IntPtr)2;
            }
        }
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);
            var g=e.Graphics;
            using(var brush=new SolidBrush(Design.Bar))g.FillRectangle(brush,0,0,Width,60);
            using(var border=new Pen(Design.Line))g.DrawRectangle(border,0,0,Width-1,Height-1);
            Ui.Rule(g,1,60,Width-2,60,Design.Line);
            Ui.Glyph(g,"chat",27,17,26,Ui.Gold);
            Ui.T(g,"통합 채팅",65,0,118,60,23,Ui.Gold,true);
            Ui.Rule(g,180,21,180,39,Design.Line);
            Ui.T(g,privacy!=null&&privacy.Visible?"개인정보 안내":ChatOptions.Channel,199,0,285,60,15,Ui.Quiet);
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
