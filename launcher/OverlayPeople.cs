using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace ChatOverlay {
    sealed partial class Overlay {
        sealed class Person {
            internal string Id,Label,Nick,Raw;
            internal bool Here,Blocked;
            public override string ToString(){return Label;}
        }
        sealed class Line {
            internal string Key,Sender,Body;
            internal int Kind;
        }
        sealed class ExitNotice {
            internal long Due;
            internal string Name;
        }
        readonly List<Line> history=new List<Line>();
        readonly Dictionary<string,ExitNotice> pendingLeaves=new Dictionary<string,ExitNotice>();
        readonly System.Windows.Forms.Timer presenceTimer=new System.Windows.Forms.Timer{Interval=250};
        readonly ListBox roster=new ListBox();
        readonly Label rosterTitle=new Label(),rosterHint=new Label();
        readonly JadeButton action=new JadeButton("차단"),talk=new JadeButton("귓속말");
        Dictionary<string,string> lastMembers;
        int historySize;
        string LabelFor(string id,string name){
            return id==""?name:name+" #"+id.Substring(0,Math.Min(id.Length,5));
        }
        void BuildPeople(){
            rosterTitle.Font=bold;rosterTitle.ForeColor=gold;
            Put(people,rosterTitle,1,0,300,24);
            roster.IntegralHeight=false;roster.BorderStyle=BorderStyle.None;
            roster.BackColor=ink;roster.ForeColor=ForeColor;roster.DrawMode=DrawMode.OwnerDrawFixed;
            roster.ItemHeight=33;roster.AccessibleName="참여자 및 차단 목록";
            roster.DrawItem+=DrawPerson;
            roster.SelectedIndexChanged+=delegate{SelectPerson();};
            Put(people,roster,0,25,300,100);
            rosterHint.ForeColor=muted;rosterHint.Font=smallText;rosterHint.TextAlign=ContentAlignment.MiddleLeft;
            Put(people,rosterHint,0,0,240,32);
            action.Click+=delegate{ToggleBlock();};
            Put(people,action,0,0,78,32);
            talk.Click+=delegate{WhisperSelected();};
            roster.DoubleClick+=delegate{WhisperSelected();};
            Put(people,talk,0,0,78,32,"선택한 사람에게만 보내기");
            presenceTimer.Tick+=delegate{
                long now=notices.ElapsedMilliseconds;
                foreach(var x in pendingLeaves.Where(pair=>pair.Value.Due<=now).ToArray()){
                    pendingLeaves.Remove(x.Key);
                    if(online&&view.Notices&&!Hidden(x.Key,x.Value.Name))
                        Notice(x.Key,x.Value.Name,false);
                }
            };
            presenceTimer.Start();
        }
        void LayoutPeople(){
            int w=people.Width,h=people.Height;
            roster.Width=w;roster.Height=Math.Max(40,h-65);
            rosterHint.SetBounds(1,h-33,w-170,32);talk.SetBounds(w-164,h-33,79,32);action.SetBounds(w-80,h-33,79,32);
        }
        void DrawPerson(object sender,DrawItemEventArgs e){
            if(e.Index<0 || e.Index>=roster.Items.Count)return;
            var item=(Person)roster.Items[e.Index];
            bool active=(e.State&DrawItemState.Selected)!=0;
            var r=e.Bounds;
            using(var b=new SolidBrush(active?jade:e.Index%2==0?bar:ink))e.Graphics.FillRectangle(b,r);
            var color=item.Blocked?Color.FromArgb(249,171,139):item.Here?mint:muted;
            using(var b=new SolidBrush(color))e.Graphics.FillEllipse(b,r.Left+10,r.Top+13,7,7);
            string status=item.Id==""?"나":item.Blocked?(item.Here?"차단 중":"차단 · 오프라인"):"접속 중";
            TextRenderer.DrawText(e.Graphics,item.Label,Font,new Rectangle(22,r.Top,r.Width-130,r.Height),item.Id==""?mint:ForeColor,
                TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(e.Graphics,status,smallText,new Rectangle(r.Right-110,r.Top,102,r.Height),color,TextFormatFlags.Right|TextFormatFlags.VerticalCenter);
        }
        void SelectPerson(){
            var selected=roster.SelectedItem as Person;
            action.Enabled=selected!=null && selected.Id!="";
            action.Text=selected!=null && selected.Blocked?"차단 해제":"차단";
            action.Active=selected!=null&&selected.Blocked;action.Invalidate();
            var chat=session;
            talk.Enabled=online && chat!=null && chat.CanWhisper && selected!=null && selected.Raw!=null && selected.Here && !selected.Blocked;
            talk.Invalidate();
            rosterHint.Text=action.Enabled?"차단하면 글과 알림을 숨깁니다.":"다른 참여자를 선택하세요.";
        }
        void RefreshPeople(){
            var old=roster.SelectedItem as Person;
            var entries=new List<Person>();
            var present=new HashSet<string>();
            if(lastMembers!=null)foreach(var row in lastMembers){
                string key=row.Key==""?"":Appearance.Key(row.Key);
                entries.Add(new Person{Id=key,Raw=row.Key==""?null:row.Key,Nick=row.Value,Label=LabelFor(row.Key,row.Value),
                    Blocked=view.Blocked.ContainsKey(key),Here=true});
                present.Add(key);
            }
            foreach(var item in view.Blocked)
                if(!present.Contains(item.Key))entries.Add(new Person{Id=item.Key,Label=item.Value,Blocked=true});
            roster.BeginUpdate();
            try{
                roster.Items.Clear();
                foreach(var row in entries.OrderBy(x=>x.Id!="").ThenByDescending(x=>x.Here).ThenBy(x=>x.Label))
                    roster.Items.Add(row);
                roster.SelectedItem=entries.FirstOrDefault(x=>old!=null&&x.Id==old.Id);
            }finally{roster.EndUpdate();}
            rosterTitle.Text="참여자 "+present.Count+"명    ·    차단 "+view.Blocked.Count+"명";
            SelectPerson();
        }
        void ToggleBlock(){
            var row=roster.SelectedItem as Person;
            if(row==null||row.Id=="")return;
            if(row.Blocked)view.Blocked.Remove(row.Id);
            else {
                if(view.Blocked.Count>=256){rosterHint.Text="차단은 최대 256명까지 가능합니다.";return;}
                view.Blocked[row.Id]=row.Label;
                history.RemoveAll(x=>x.Key==row.Id);
                historySize=history.Sum(x=>x.Body.Length+x.Sender.Length+12);
                log.Clear();foreach(var line in history)Render(line);
                foreach(var id in pendingLeaves.Keys.Where(id=>Appearance.Key(id)==row.Id).ToArray())pendingLeaves.Remove(id);
            }
            Changed();SaveView();RefreshPeople();SyncGuards();
            if(!row.Blocked && whisperId!=null && Appearance.Key(whisperId)==row.Id)SetWhisper(null,null);
            if(dirty)rosterHint.Text="저장 실패 · 이번 실행에만 적용됩니다.";
            else rosterHint.Text=row.Blocked?"차단을 해제했습니다.":"이 사용자를 차단했습니다.";
        }
        bool Hidden(string id,string name){
            return id!=""&&(view.Blocked.ContainsKey(Appearance.Key(id)) ||
                ChatOptions.Load().Muted.Contains(name,StringComparer.OrdinalIgnoreCase));
        }
        void ClearPresence(){
            peopleRequest++;lastMembers=null;pendingLeaves.Clear();
            if(page==1)RefreshPeople();
        }
        int peopleRequest;
        void LoadPeople(){
            int request=++peopleRequest;
            var chat=session;
            lastMembers=null;RefreshPeople();
            if(!online||chat==null)return;
            rosterTitle.Text="참여자 확인 중";
            System.Threading.ThreadPool.QueueUserWorkItem(delegate{
                Dictionary<string,string> rows=null;
                try{rows=chat.GetRoster();}catch(Exception e){Cloud.TraceEvent("people",e);}
                Post(delegate{
                    if(request!=peopleRequest||session!=chat||page!=1)return;
                    if(rows==null){rosterTitle.Text="참여자 조회 실패 · 다시 열어 주세요";return;}
                    lastMembers=rows;RefreshPeople();
                });
            });
        }
        void ChangePresence(string id,string name,bool joined){
            if(view.Notices && id!="" && !Hidden(id,name)){
                if(!joined)pendingLeaves[id]=new ExitNotice{Name=name,Due=notices.ElapsedMilliseconds+Cloud.GraceMs};
                else if(!pendingLeaves.Remove(id))Notice(id,name,true);
            }
            if(page!=1)return;
            if(lastMembers==null){LoadPeople();return;}
            if(joined)lastMembers[id]=name;else lastMembers.Remove(id);
            RefreshPeople();
        }
        void Notice(string id,string name,bool joined){
            WriteLine(Appearance.Key(id),"",name+(joined?"님이 접속했습니다.":"님이 퇴장했습니다."),joined?2:3);
        }
        void Receive(string id,string sender,string text){
            if(Hidden(id,sender))return;
            WriteLine(id==""?"":Appearance.Key(id),LabelFor(id,sender),text,id==""?1:4);
        }
        void Add(string sender,string text){WriteLine("",sender,text,0);}
        void WriteLine(string key,string sender,string text,int kind){
            var row=new Line{Key=key,Sender=sender,Body=text,Kind=kind};
            history.Add(row);historySize+=text.Length+sender.Length+12;
            if(history.Count>240 || historySize>15000){
                history.RemoveRange(0,Math.Min(48,history.Count));
                historySize=history.Sum(x=>x.Body.Length+x.Sender.Length+12);
                log.Clear();foreach(var item in history)Render(item);
            }else Render(row);
            if((collapsed||page!=0)&&(kind==4||kind==5)){
                unread=Math.Min(unread+1,100);fold.Text=unread==100?"99+":unread.ToString();
                if(iconOnly)chatIcon.UpdateBadge(unread,online);
            }
        }
        void Render(Line line){
            if(line.Kind==1||line.Kind==4)
                log.Append("[통합 채팅] ["+line.Sender+"]: "+line.Body,ChannelLog.Channel);
            else if(line.Kind==5)log.Append("["+line.Sender+"]님의 귓속말: "+line.Body,ChannelLog.Whisper);
            else if(line.Kind==6)log.Append("["+line.Sender+"]님에게 귓속말: "+line.Body,ChannelLog.Whisper);
            else log.Append(line.Body,line.Kind==0?Color.Yellow:ChannelLog.Presence);
        }
    }
}
