using System;
using System.Linq;
using System.Drawing;
using System.Threading;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace ChatOverlay {
    sealed partial class Overlay {
        const string WhisperOff="지금은 귓속말을 쓸 수 없습니다.";
        readonly JadeButton dock=new JadeButton("따로 띄우기");
        // The full account ID is the address. Nicknames can repeat and only label it.
        string whisperId,whisperName,replyId,replyName;
        bool dragged;

        void SetWhisper(string id,string name){
            whisperId=id;whisperName=name;
            var color=id==null?ChannelLog.Channel:ChannelLog.Whisper;
            prefix.Text=id==null?"[통합 채팅]:":"["+name+"]에게:";
            prefix.ForeColor=entry.ForeColor=color;
            prefix.Cursor=id==null?Cursors.IBeam:Cursors.Hand;
            hints.SetToolTip(prefix,id==null?"":"누르거나 Esc를 누르면 통합 채팅으로 돌아갑니다.");
            Arrange();
        }
        void WhisperSelected(){
            var person=roster.SelectedItem as Person;
            if(person==null || !talk.Enabled)return;
            SetWhisper(person.Raw,person.Label);
            ShowPage(0);entry.Focus();
        }
        void WhisperChanged(Cloud chat){
            SelectPerson();SyncGuards();
        }
        void SyncGuards(){
            var chat=session;
            if(chat==null || !chat.CanWhisper)return;
            var blocked=new HashSet<string>(view.Blocked.Keys);
            ThreadPool.QueueUserWorkItem(delegate{chat.SyncGuards(blocked);});
        }
        void ReceiveWhisper(string id,string name,string text){
            if(Hidden(id,name))return;
            replyId=id;replyName=LabelFor(id,name);
            WriteLine(Appearance.Key(id),replyName,text,5);
        }
        // A mistyped whisper command must never fall through to the public room.
        internal static bool ParseWhisper(string text,out bool reply,out string name,out string body){
            reply=false;name=body="";
            var m=Regex.Match(text,@"\A/(귓속말|귓말|귓|ㅈ|whisper|w|답장|답|reply|r)(?=\s|\z)\s*(.*)\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
            if(!m.Success)return false;
            string verb=m.Groups[1].Value.ToLowerInvariant(),rest=m.Groups[2].Value.Trim();
            reply=verb=="답장"||verb=="답"||verb=="reply"||verb=="r";
            if(reply){body=rest;return true;}
            var parts=rest.Split(new[]{' '},2,StringSplitOptions.RemoveEmptyEntries);
            if(parts.Length>0)name=parts[0];
            if(parts.Length>1)body=parts[1].Trim();
            return true;
        }
        // "name" or "name#id" as printed in the chat log. Null means nobody or more than one person.
        internal static string FindPerson(Dictionary<string,string> people,string name,out bool several){
            several=false;
            int mark=name.IndexOf('#');
            string nick=mark<0?name:name.Substring(0,mark),tail=mark<0?"":name.Substring(mark+1);
            var hits=people.Where(x=>x.Key!="" && string.Equals(x.Value,nick,StringComparison.OrdinalIgnoreCase) &&
                x.Key.StartsWith(tail,StringComparison.Ordinal)).Select(x=>x.Key).Take(2).ToArray();
            several=hits.Length>1;
            return hits.Length==1?hits[0]:null;
        }
        // Returns true when the line was consumed here. Otherwise text holds the body to send.
        bool WhisperCommand(Cloud chat,ref string text){
            bool reply;string name,body;
            if(!ParseWhisper(text,out reply,out name,out body))return false;
            if(!chat.CanWhisper){Add("",WhisperOff);return true;}
            if(reply){
                if(replyId==null){Add("","답장할 귓속말이 없습니다.");return true;}
                SetWhisper(replyId,replyName);
                entry.Text=body;entry.SelectionStart=body.Length;
                if(body=="")return true;
                text=body;
                return false;
            }
            if(name==""){Add("","/귓 닉네임 내용 형식으로 입력하세요.");return true;}
            writing=true;send.Enabled=false;
            ThreadPool.QueueUserWorkItem(delegate{
                Dictionary<string,string> people=null;
                try{people=chat.GetRoster();}catch(Exception e){Cloud.TraceEvent("people",e);}
                Post(delegate{
                    writing=false;send.Enabled=online;
                    if(people==null){Add("","참여자를 확인하지 못했습니다. 다시 시도해 주세요.");return;}
                    bool several;
                    string id=FindPerson(people,name,out several);
                    if(id==null){
                        Add("",several?"같은 닉네임이 여러 명입니다. 접속 인원 목록에서 선택하세요.":name+"님은 접속 중이 아닙니다.");
                        return;
                    }
                    SetWhisper(id,LabelFor(id,people[id]));
                    entry.Text=body;entry.SelectionStart=body.Length;
                    if(body!="")Submit();
                });
            });
            return true;
        }

        bool Docked {get{return game!=null && view!=null && view.Dock;}}
        Color Surface {get{return game==null?ink:Docked?Color.FromArgb(14,18,19):clearKey;}}
        void PickBox(){box=game==null?view.Desktop:view.Dock?view.Docked:view.Game;}
        void SetDock(bool on){
            if(game==null)return;
            view.Dock=on;
            PickBox();placed=false;
            BackColor=log.BackColor=Surface;
            Position();SyncLock();SyncOptions();Changed();Invalidate(true);
        }
        // Measured in the Korean 18414 client. 1152x768: edit box ends at (467,667), stance bar at y=680.
        // 1920x1009: edit box ends at (780,877), stance bar at y=890. Width follows the screen width.
        internal static Rectangle DockFrame(Size area){
            double f=area.Height/768.0;
            int x=(int)Math.Round(3*f);
            int w=Math.Min(area.Width-x,Math.Max(380,(int)Math.Round(470*area.Width/1152.0)-x));
            int h=Math.Min(area.Height,Math.Max(250,(int)Math.Round(250*f)));
            return new Rectangle(x,Math.Max(0,area.Height-(int)Math.Round(97*f)-h),w,h);
        }
        static Rectangle DockBounds(Rectangle area){return DockFrame(area.Size);}
    }
}
