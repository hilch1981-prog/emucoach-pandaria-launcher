using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed class RealmDialog : Form {
  readonly string root,game;
  readonly ServerRuntime rt;
  readonly Panel join,invite;
  readonly RadioButton mine,other;
  readonly TextBox address,host;
  readonly Label joinNote,hostNote,ports,active;
  readonly Btn joinTab,hostTab,save,lookup,queue,restore,copy,refresh;
  string original,prior;
  bool busy,loaded;
  Label Line(Control parent,string s,int x,int y,int w,int h,int size,Color color,bool bold=false){
    var l=new Label{Text=s,Bounds=new Rectangle(x,y,w,h),Font=Ui.F(size,bold),ForeColor=color,
      UseMnemonic=false,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft};
    parent.Controls.Add(l);return l;
  }
  Btn Command(Control p,string name,string glyph,int x,int y,int width,int kind,Action click){
    var b=new Btn(name,glyph,kind,new Rectangle(x,y,width,40),14,(s,e)=>click());
    b.AccessibleName=name;p.Controls.Add(b);return b;
  }
  RadioButton Radio(string name,int x,int width){
    var b=new RadioButton{Text=name,AccessibleName=name,Font=Ui.F(16,true),ForeColor=Ui.White,Bounds=new Rectangle(x,49,width,36)};
    join.Controls.Add(b);return b;
  }
  TextBox Entry(Control parent,string title,int y,int w){
    var t=new TextBox{AccessibleName=title,MaxLength=260,Font=Ui.F(18,false),ForeColor=Ui.White,
      BackColor=Color.FromArgb(39,55,61),BorderStyle=BorderStyle.FixedSingle,Bounds=new Rectangle(0,y,w,34)};
    parent.Controls.Add(t);return t;
  }
  internal RealmDialog(string folder,string file):this(folder,file,false){}
  internal RealmDialog(string folder,string file,bool guest){
    root=folder;game=file;rt=new ServerRuntime(root);
    AutoScaleMode=AutoScaleMode.None;Text="판다리아  ·  접속 서버";BackColor=Ui.Dark;
    ClientSize=new Size(608,492);StartPosition=FormStartPosition.CenterParent;
    FormBorderStyle=FormBorderStyle.FixedDialog;MinimizeBox=MaximizeBox=ShowInTaskbar=false;
    Line(this,"접속 서버",26,13,343,44,25,Ui.Gold,true);
    var close=Command(this,"닫기","back",471,17,111,1,()=>Close());
    CancelButton=close;
    joinTab=Command(this,"접속할 서버","world",26,68,272,0,()=>Tab(false));
    hostTab=Command(this,"내 서버 초대","people",310,68,272,1,()=>Tab(true));
    join=new Panel{Bounds=new Rectangle(27,120,554,353)};
    invite=new Panel{Bounds=join.Bounds,Visible=false};
    Controls.Add(join);Controls.Add(invite);
    active=Line(join,"",0,0,550,41,14,Ui.Teal,true);
    mine=Radio("내 서버  ·  이 PC",0,228);other=Radio("다른 서버",246,236);
    Line(join,"로그인 주소  ·  IP 또는 도메인과 포트",0,97,552,25,14,Ui.Gold,true);
    address=Entry(join,"다른 서버의 로그인 주소",130,550);
    Line(join,"예시  play.example.org:3724     /     포트를 생략하면 3724를 사용합니다.",0,163,552,32,13,Design.Clear);
    Line(join,"다른 서버에서는 그 서버에서 만든 계정을 사용하세요.\n내 PC의 계정과 비밀번호는 공유하지 마세요.",0,200,552,55,14,Ui.White);
    joinNote=Line(join,"",0,255,552,48,13,Ui.Gold);
    save=Command(join,"접속 주소 저장","check",354,308,196,0,SaveRoute);
    mine.CheckedChanged+=(s,e)=>Toggle();other.CheckedChanged+=(s,e)=>Toggle();
    ports=Line(invite,"",0,0,551,31,15,Ui.White,true);
    Line(invite,"초대용 IPv4  ·  외부 IP 확인 시 api.ipify.org에 연결합니다.",0,39,548,27,14,Ui.Gold);
    host=Entry(invite,"내 서버의 외부 또는 내부 IPv4 주소",75,361);
    lookup=Command(invite,"외부 IP 확인","world",374,69,176,1,Lookup);
    queue=Command(invite,"초대 적용 예약","check",0,120,180,1,()=>Plan(false));
    restore=Command(invite,"로컬로 복원","back",189,120,164,1,()=>Plan(true));
    refresh=Command(invite,"상태 확인","check",362,120,188,1,CheckHost);
    Line(invite,"공유기는 로그인·월드 TCP 두 포트만 이 PC로 전달하고 방화벽에서도 확인하세요.\nDB 포트는 공유하지 마세요. 외부 접속 가능 여부는 별도 확인이 필요합니다.\n공유기가 외부 IP로의 내부 접속을 지원하지 않으면 내 PC 접속이 제한될 수 있습니다.",0,168,552,74,13,Design.Clear);
    hostNote=Line(invite,"",0,241,553,64,14,Ui.Teal);
    copy=Command(invite,"초대 주소 복사","chain",354,308,196,0,CopyInvite);
    Line(invite,"복사한 주소를 ‘다른 서버’에 붙여넣으세요.",0,308,345,40,14,Ui.White);
    LoadRoute();Tab(false);
    if(guest){
      hostTab.Visible=mine.Visible=other.Visible=false;
      joinTab.Visible=false;
      Line(this,"다른 서버 접속  ·  내 PC에 서버를 설치할 필요가 없습니다.",27,67,552,40,16,Ui.White,true);
      Line(join,Path.GetFileName(game)+"   ·   "+Path.GetDirectoryName(game),0,49,550,36,13,Design.Clear);
      other.Checked=true;Toggle();
      joinNote.Text="주소 저장 후 게임 시작 여부를 선택할 수 있습니다.";
      save.Text=save.AccessibleName="접속 주소 저장";
    }
  }
  void Tab(bool hosting){
    if(busy)return;
    join.Visible=!hosting;invite.Visible=hosting;
    joinTab.Kind=hosting?1:0;hostTab.Kind=hosting?0:1;
    joinTab.Invalidate();hostTab.Invalidate();
    AcceptButton=hosting?null:save;
    if(hosting&&!loaded){
      loaded=true;
      try{var ip=RealmRoute.Requested(root);if(ServerChoice.V4(ip))host.Text=ip;}catch{HostMessage("저장된 주소를 확인할 수 없습니다.",true);}
      CheckHost();
    }
  }
  void LoadRoute(){
    save.Enabled=mine.Enabled=other.Enabled=Discovery.ValidExe(game);
    if(!save.Enabled){address.Enabled=false;active.Text="간편 설치에서 게임 폴더를 먼저 연결하세요.";return;}
    try{
      original=TuningKeys.ClientText(game);
      prior=ServerChoice.Read(root,ServerChoice.Key(root,game));
      var route=GameConnection.Parse(original);
      string ext="";
      try{ext=ServerChoice.Normalize(route.Address);}catch(InvalidDataException){}
      if(prior!=""&&prior!="local")ext=ServerChoice.Normalize(prior);
      other.Checked=ext!=""&&(prior!=""&&prior!="local"||!route.CanRepair);mine.Checked=!other.Checked;
      address.Text=ext;Toggle();
      active.Text=route.Local(rt.Auth.Port)?"현재 설정   ·   내 서버  "+ServerChoice.Local(rt.Auth.Port):
        ext!=""&&ServerChoice.Matches(original,ext)?"현재 파일   ·   "+ext:"현재 설정   ·   "+route.Summary(rt.Auth.Port);
    }catch{save.Enabled=false;active.Text="게임 설정을 읽지 못했습니다. 파일과 접근 권한을 확인하세요.";}
  }
  void Toggle(){
    address.Enabled=other.Checked;
    joinNote.Text=other.Checked?"저장하면 내 서버를 켜지 않고 게임만 실행합니다.":"게임 시작 전 내 서버의 준비 상태를 확인합니다.";
  }
  bool Confirm(string message){
    return MessageBox.Show(this,message,Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
  }
  void SaveRoute(){
    if(!save.Enabled||busy||(!mine.Checked&&!other.Checked))return;
    try{
      rt.Reload(false);
      if(mine.Checked&&rt.Problem!=null)throw new IOException("내 서버의 로그인 포트 설정을 확인하세요.");
      string value=mine.Checked?"":ServerChoice.Normalize(address.Text);
      string actual=mine.Checked?ServerChoice.Local(rt.Auth.Port):value;
      ServerChoice.Change(original,value,rt.Auth.Port);
      if(!Confirm("접속 주소를 저장할까요?\n\n"+actual+"\n\nWTF\\Config.wtf를 백업한 뒤 realmlist를 변경합니다."+
        (GameConnection.Parse(original).HasPortal?"\n충돌할 수 있는 portal 설정도 이 파일에서 지웁니다.":"")+
        (mine.Checked?"":"\n이 서버를 신뢰할 때만 접속하세요.")))return;
      ServerChoice.Save(root,game,original,prior,value,rt.Auth.Port);
      DialogResult=DialogResult.OK;
    }catch(Exception x){joinNote.Text=x is IOException||x is InvalidDataException?x.Message:"저장하지 못했습니다. 게임 폴더와 쓰기 권한을 확인하세요.";}
  }
  void SetBusy(bool value){
    busy=value;
    foreach(var b in new Control[]{joinTab,hostTab,host,lookup,copy,queue,restore,refresh})b.Enabled=!value;
    UseWaitCursor=value;
  }
  void HostMessage(string msg,bool bad=false){hostNote.Text=msg;hostNote.ForeColor=bad?Ui.Gold:Ui.Teal;}
  async void Lookup(){
    if(busy)return;
    SetBusy(true);HostMessage("외부 IPv4를 확인하고 있습니다…");
    try{
      string ip=await Task.Run(()=>RealmRoute.PublicAddress());
      if(IsDisposed)return;
      host.Text=ip;HostMessage("이 인터넷 연결에서 확인한 외부 IPv4입니다. 공유기의 WAN 주소와 비교하세요. 아직 적용하지 않았습니다.");
    }catch{if(!IsDisposed)HostMessage("외부 IP 확인 실패 · IPv4를 직접 입력할 수 있습니다.",true);}
    finally{if(!IsDisposed)SetBusy(false);}
  }
  string StatusText(){
    var current=new ServerRuntime(root);current.Poll();
    int p;
    var desired=RealmRoute.Requested(root);
    string info=desired==""?"":(desired=="127.0.0.1"?"로컬 복원":"초대 설정")+"  "+desired+"   ·   ";
    if(!current.Sql.Ready)return info+"DB가 꺼져 있거나 준비 중입니다. 서버를 켠 뒤 다시 확인하세요.";
    string actual=RealmRoute.CurrentHost(current,out p);
    return info+"DB 월드 주소  "+actual+":"+p+"\n"+(!RealmRoute.Wildcard(current)?"수신 주소 확인 필요 · 전체 IPv4 수신이 아닙니다.":
      desired!=""&&(desired!=actual||p!=current.World.Port)?"서버를 다시 켤 때 변경을 확인하세요.":"외부에서의 접속은 아직 확인되지 않았습니다.");
  }
  async void CheckHost(){
    if(busy)return;
    SetBusy(true);HostMessage("서버 설정을 확인하는 중…");
    try{
      rt.Reload(false);
      ports.Text=rt.Problem==null?"TCP 로그인  "+rt.Auth.Port+"     /     월드  "+rt.World.Port+"     ·     외부와 내부 포트 동일":"서버 포트를 확인할 수 없습니다.";
      string status=await Task.Run(()=>StatusText());
      if(!IsDisposed)HostMessage(status);
    }catch{if(!IsDisposed)HostMessage("월드 주소 확인 실패 · 서버 상태와 설정을 확인하세요.",true);}
    finally{if(!IsDisposed)SetBusy(false);}
  }
  void Plan(bool local){
    if(busy)return;
    try{
      rt.Reload(false);
      string ip=local?"127.0.0.1":host.Text.Trim();
      if(!local){RealmRoute.CheckShare(rt);RealmRoute.Invitation(ip,rt.Auth.Port);}
      if(!Confirm("다음 서버 시작 때 월드 주소를 "+ip+"로 변경할까요?\n\n서버를 자동으로 종료하거나 방화벽을 변경하지 않습니다. 로그인 서버가 시작되기 전 DB 값을 다시 확인하고 백업합니다."+
        (local?"\n로컬 주소 복원만으로 외부 포트가 닫히지는 않습니다.":"\n외부에 공개하기 전 기본 계정과 GM 권한을 점검하세요.")))return;
      RealmRoute.Queue(root,ip);
      if(local)host.Clear();
      HostMessage("변경 예약  ·  "+ip+"\n서버를 완전히 끈 뒤 ‘서버 켜기’에서 변경을 확인하세요.");
    }catch(Exception x){HostMessage(x is IOException||x is InvalidDataException?x.Message:"저장 실패 · 설정과 권한을 확인하세요.",true);}
  }
  async void CopyInvite(){
    if(busy)return;
    string ip=host.Text.Trim();
    SetBusy(true);HostMessage("DB 주소와 두 서버의 수신 상태를 확인합니다…");
    try{
      string text=await Task.Run(()=>RealmRoute.VerifiedInvite(new ServerRuntime(root),ip));
      if(IsDisposed)return;
      Clipboard.SetText(text);
      HostMessage("로그인 주소 복사 완료  ·  "+text+"\n외부 통신과 실제 게임 접속 여부는 확인되지 않았습니다.");
    }catch(Exception x){if(!IsDisposed)HostMessage(x is IOException||x is InvalidDataException?x.Message:"복사 실패 · 주소와 클립보드를 확인하세요.",true);}
    finally{if(!IsDisposed)SetBusy(false);}
  }
}