using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Main {
  void ManageAccount(){
    if(!Navigate())return;
    CancelAudit();
    try{
      runtime.Reload(true);RefreshStatus();
      if(!runtime.Sql.Ready){
        if(runtime.Issue!=null){Say("간편 설치에서 서버를 먼저 준비해 주세요.",true);OpenHub(0);return;}
        var wait=new AccountConnection();
        ShowTab(wait,bAccount,()=>{if(wait.Accepted)BeginInvoke(new Action(StartForAccount));});
        return;
      }
      var dialog=new AccountDialog(root){GameFile=client};
      ShowTab(dialog,bAccount,()=>{
        RefreshStatus();
        if(dialog.Saved)Say("계정 저장 완료 · 7등급 시야 제한은 월드 재시작 후 적용됩니다.");
      });
    }catch(Exception x){if(!IsDisposed)Say(x.Message,true);}
  }
  async void StartForAccount(){
    if(IsDisposed||InTab||phase!=0||opening)return;
    if(!Ask("계정을 관리하려면 서버 연결이 필요합니다.\n서버를 켜고 계정 생성 화면을 열까요?",false)){
      if(!IsDisposed&&!InTab)ManageAccount();return;
    }
    OpenAfterCheck(false);
    while(!IsDisposed&&(opening||starting))await Task.Delay(180);
    if(!IsDisposed&&!switching&&!hubOpen&&phase==0&&runtime.Sql.Ready)ManageAccount();
  }
}

sealed class AccountConnection:Studio {
  internal bool Accepted;
  internal AccountConnection():base("계정 생성",664,333){
    L(this,"계정 생성",24,9,590,47,29,Ui.White,true);
    L(this,"계정을 만들거나 기존 계정의 GM 권한을 변경합니다.",26,58,606,34,16,Ui.Quiet);
    var pane=Box(this,26,114,612,98,Design.Card);
    L(pane,"서버 연결이 필요합니다",20,11,558,34,18,Interior.Gold,true);
    L(pane,"서버가 준비되면 계정 이름과 비밀번호를 입력할 수 있습니다.",20,48,573,34,15,Ui.White);
    AcceptButton=B(this,"서버 켜고 계속","power",0,295,246,210,50,()=>{Accepted=true;Close();},16);
    CloseButton=B(this,"닫기","back",2,519,246,119,50,Close);
    CancelButton=CloseButton;
  }
}

sealed class AccountDialog : Studio {
  readonly string root;
  readonly Timer delay=new Timer{Interval=340};
  readonly TextBox who,pass,again;
  readonly Panel credentials,existing,roleCard;
  readonly CheckBox role;
  readonly Label state,details,roleHelp,info;
  readonly Btn save,limitRole;
  readonly Button retry;
  int revision;
  AccountInfo current;
  internal bool Saved;
  internal string GameFile;
  internal void Conceal(){Reveal(false);}
  Btn eye;
  internal AccountDialog(string folder):base("판다리아  ·  계정 생성",640,594){
    root=folder;
    L(this,"계정 생성",24,15,388,46,31,Ui.White,true);
    L(this,"기존 계정 이름을 입력하면 로그인 점검과 GM 권한 변경이 가능합니다.",25,60,565,28,15,Design.Sub);
    var user=Box(this,25,103,590,110,Design.Card);
    user.Paint+=(s,e)=>{
      Ui.Glyph(e.Graphics,"account",15,13,21,Interior.Gold);
      Ui.Glyph(e.Graphics,"info",16,82,16,Interior.Light);
    };
    L(user,"계정 이름",41,6,245,32,17,Ui.White,true);
    who=Field(user,"계정 이름",15,41,560,false);
    state=L(user,"영문과 숫자로 1~16자까지 입력해 주세요.",36,76,505,27,14,Design.Sub);
    retry=Link(user,"다시 확인",472,75,103,()=>RefreshName());retry.Visible=false;
    credentials=Box(this,25,224,590,193,Design.Canvas);
    var login=Box(credentials,0,0,590,91,Design.Card);
    login.Paint+=(s,e)=>Ui.Glyph(e.Graphics,"lock",15,11,21,Interior.Gold);
    L(login,"비밀번호",41,5,407,32,17,Ui.White,true);
    pass=Field(login,"비밀번호",15,40,560,true);
    var repeat=Box(credentials,0,102,590,91,Design.Card);
    repeat.Paint+=(s,e)=>Ui.Glyph(e.Graphics,"lockok",15,11,21,Interior.Gold);
    L(repeat,"비밀번호 확인",41,5,367,32,17,Ui.White,true);
    again=Field(repeat,"비밀번호 확인",15,40,560,true);
    existing=Box(this,25,224,590,193,Design.Bar);
    existing.Paint+=(s,e)=>{Ui.Glyph(e.Graphics,"auth",21,24,24,Interior.Gold);
      Ui.Rule(e.Graphics,20,109,566,109,Interior.Edge);Ui.Glyph(e.Graphics,"info",24,137,17,Interior.Light);};
    L(existing,"현재 권한",52,15,481,40,17,Interior.Gold,true);
    details=L(existing,"",21,52,250,45,18,Ui.White,true);
    limitRole=B(existing,"7등급 전환","gm",1,277,29,141,49,()=>SaveRole(true),15);
    limitRole.Visible=false;
    B(existing,"로그인 점검","check",2,426,29,144,49,CheckLogin,15).AccessibleName="로그인 점검";
    info=L(existing,"",47,113,524,63,14,Design.Clear);
    roleCard=Box(this,25,428,590,73,Interior.Bronze);
    role=Put(roleCard,new GoldCheck{Text="GM 권한",Mark="crown",AccessibleName="GM 권한",ForeColor=Ui.White,Font=Ui.F(18,true),
      Checked=false},13,5,559,33);
    roleCard.Paint+=(s,e)=>Ui.Glyph(e.Graphics,"info",42,43,16,Interior.Gold);
    roleHelp=L(roleCard,"",62,35,518,31,14,Design.Sub);
    roleHelp.Cursor=Cursors.Hand;roleHelp.Click+=(s,e)=>{if(role.Enabled)role.CheckState=role.CheckState==CheckState.Checked?CheckState.Unchecked:CheckState.Checked;};
    Footer(25,504,591);
    save=B(this,"계정 생성","gm",0,292,533,194,47,SaveAccount,17);
    CloseButton=B(this,"닫기","back",2,496,533,120,47,Close,16);
    AcceptButton=save;CancelButton=CloseButton;
    delay.Tick+=async(s,e)=>{delay.Stop();await InspectName();};
    who.TextChanged+=(s,e)=>RefreshName();
    pass.TextChanged+=(s,e)=>ShowAction();again.TextChanged+=(s,e)=>ShowAction();
    role.CheckStateChanged+=(s,e)=>ShowAction();
    Shown+=(s,e)=>who.Focus();
    Deactivate+=(s,e)=>Reveal(false);
    FormClosing+=(s,e)=>Reveal(false);
    FormClosed+=(s,e)=>{revision++;delay.Stop();pass.Clear();again.Clear();};
    Disposed+=(s,e)=>delay.Dispose();
    RefreshName();
  }
  TextBox Field(Control parent,string label,int x,int y,int width,bool secret){
    var frame=Box(parent,x,y,width,35,Design.Line);
    var normal=Color.FromArgb(34,46,50);
    var focus=Color.FromArgb(43,51,51);
    var fill=Box(frame,1,1,width-2,33,normal);
    bool peek=secret&&eye==null;
    var input=Put(fill,new TextBox{AccessibleName=label,UseSystemPasswordChar=secret,BorderStyle=BorderStyle.None,MaxLength=64,
      BackColor=normal,ForeColor=Ui.White,Font=Ui.F(17),ImeMode=ImeMode.Disable},10,6,width-(peek?59:22),22);
    input.Enter+=(s,e)=>{frame.BackColor=Interior.Gold;fill.BackColor=input.BackColor=focus;};
    input.Leave+=(s,e)=>{frame.BackColor=Design.Line;fill.BackColor=input.BackColor=normal;};
    if(peek){
      eye=B(fill,"","hide",2,width-43,1,38,31,()=>{});
      eye.Bare=true;eye.Name="holdPassword";eye.AccessibleName="누르는 동안 비밀번호 보기";
      Tips.SetToolTip(eye,"마우스 또는 스페이스 키를 누르는 동안만 비밀번호가 보입니다.");
      eye.MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Left)Reveal(true);};
      eye.MouseUp+=(s,e)=>Reveal(false);
      eye.MouseCaptureChanged+=(s,e)=>{if(!eye.Capture)Reveal(false);};
      eye.MouseLeave+=(s,e)=>Reveal(false);
      eye.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Space)Reveal(true);};
      eye.KeyUp+=(s,e)=>Reveal(false);eye.LostFocus+=(s,e)=>Reveal(false);
      eye.EnabledChanged+=(s,e)=>{if(!eye.Enabled)Reveal(false);};
    }
    fill.Click+=(s,e)=>input.Focus();
    return input;
  }
  void Reveal(bool requested){
    if(pass==null||eye==null||pass.IsDisposed||eye.IsDisposed)return;
    bool show=requested&&pass.Enabled&&pass.Visible&&eye.Focused&&!Busy&&pass.TextLength>0;
    if(pass.UseSystemPasswordChar!=show)return;
    pass.ShortcutsEnabled=!show;
    pass.UseSystemPasswordChar=!show;
    eye.glyph=show?"eye":"hide";eye.Invalidate();
  }
  void RefreshName(){
    if(Busy)return;
    Reveal(false);revision++;delay.Stop();current=null;retry.Visible=false;state.Width=505;
    pass.Clear();again.Clear();role.Checked=false;
    credentials.Visible=true;existing.Visible=false;
    credentials.Enabled=role.Enabled=save.Enabled=false;
    state.ForeColor=Design.Sub;
    var text=who.Text;
    state.Text=text.Length==0?"영문과 숫자로 1~16자까지 입력해 주세요.":"계정 확인 중…";
    if(text.Length!=0){
      if(!AccountStore.Valid(text)){state.Text="영문과 숫자만 사용해 주세요. 최대 16자입니다.";state.ForeColor=Ui.Red;}
      else delay.Start();
    }
    ShowAction();
  }
  void OnDialog(Action update){
    if(!IsHandleCreated||IsDisposed||Disposing)return;
    try {BeginInvoke(new Action(()=>{if(!IsDisposed&&!Disposing)update();}));}
    catch(InvalidOperationException){if(IsHandleCreated&&!IsDisposed&&!Disposing)throw;}
  }
  async Task InspectName(){
    int token=revision;
    string name=who.Text;
    try{
      var result=await Task.Run(()=>AccountStore.Lookup(root,name)).ConfigureAwait(false);
      OnDialog(()=>{if(token==revision&&!Busy)Display(result);});
    }catch(Exception ex){
      string message=ex.Message;
      OnDialog(()=>{
        if(token!=revision||Busy)return;
        state.Width=413;state.Text="계정을 확인하지 못했습니다.";state.ForeColor=Ui.Red;
        retry.Visible=true;Status(message);MessageLine.ForeColor=Ui.Red;
      });
    }
  }
  async void CheckLogin(){
    if(Busy||current==null||!current.Exists)return;
    var account=current;
    string file=GameFile;
    Busy=true;who.Enabled=existing.Enabled=role.Enabled=save.Enabled=CloseButton.Enabled=false;
    Status("이 서버의 계정과 선택한 게임의 접속 기록을 확인합니다.",-1);
    string result;
    try{result=await Task.Run(()=>AccountStore.Diagnose(root,account,file));}
    catch(Exception){result="확인하지 못했습니다. 서버 상태와 계정 이름을 다시 확인하세요.";}
    if(IsDisposed||Disposing)return;
    Busy=false;who.Enabled=existing.Enabled=role.Enabled=CloseButton.Enabled=true;
    ShowAction();Info(result);
  }
  void Display(AccountInfo a){
    Reveal(false);current=a;
    credentials.Visible=credentials.Enabled=!a.Exists;
    existing.Visible=a.Exists;
    state.Text=a.Exists?"기존 계정  ·  "+a.Name:"새 계정  ·  "+a.Name;
    state.ForeColor=Ui.Teal;
    role.Enabled=true;
    role.CheckState=a.Level>=AccountStore.MiniBar?CheckState.Checked:a.Level>0?CheckState.Indeterminate:CheckState.Unchecked;
    limitRole.Visible=a.Exists&&a.Level>AccountStore.MiniBar&&a.Level<=9;
    limitRole.Enabled=!a.Online&&a.Worlds==1&&!(a.Global>=0&&a.Scope>=0);
    details.Text=a.Level==0?"일반 계정":"GM "+a.Level+"등급"+(a.Level<AccountStore.MiniBar?"  ·  일부 기능 제한":"");
    info.Text=a.Online?"접속 중입니다. 완전히 로그아웃한 뒤 다시 접속해 주세요.":"이 서버에 등록된 계정입니다. 접속이 안 되면 ‘로그인 점검’을 누르세요.";
    ShowAction();
  }
  void ShowAction(){
    if(Busy||save==null)return;
    var a=current;
    bool gm=role.CheckState==CheckState.Checked;
    bool has=a!=null&&a.Exists;
    roleHelp.Text="체크하면 GM 미니바의 기본 명령을 사용할 수 있습니다.";
    string text="";
    bool ready=false;
    save.Text="계정 생성";save.Kind=0;
    if(has){
      bool removing=role.CheckState==CheckState.Unchecked&&a.Level>0;
      bool raising=gm&&a.Level<AccountStore.MiniBar;
      ready=removing||raising;
      save.Text=removing?"GM 권한 회수":raising?"GM 권한 부여":"권한 저장";
      if(removing)roleHelp.Text="저장하면 GM 권한을 모두 회수하고 일반 계정으로 바꿉니다.";
      else if(raising)roleHelp.Text="이 월드의 7등급 · 월드 재시작 후 GM 시야·경로 표시 제한";
      else if(a.Level>AccountStore.MiniBar)roleHelp.Text="기존 관리자입니다. 제한하려면 로그아웃 후 ‘7등급 전환’을 누르세요.";
      else if(a.Level>=AccountStore.MiniBar)roleHelp.Text="미니바 7등급 · GM 시야·경로 표시 제한은 월드 재시작 후 적용";
      else if(a.Level>0)roleHelp.Text="체크 후 저장하면 7등급, 해제 후 저장하면 일반 계정이 됩니다.";
      text=ready?"변경한 권한은 다음 로그인부터 적용됩니다.":"변경할 권한을 선택하세요.";
    }else if(a!=null){
      save.Text=gm?"GM 계정 생성":"계정 생성";
      if(gm)roleHelp.Text="미니바 7등급 · 월드 재시작 후 GM 시야·경로 표시 제한";
      bool valid=AccountStore.Valid(pass.Text);
      ready=valid&&pass.Text==again.Text;
      text=!valid?"비밀번호도 영문과 숫자로 1~16자까지 입력해 주세요.":again.Text.Length==0?"비밀번호를 한 번 더 입력해 주세요.":
        !ready?"비밀번호가 일치하지 않습니다.":gm?"GM 권한이 있는 계정을 만듭니다.":"일반 계정으로 만듭니다.";
    }
    save.AccessibleName=save.Text;
    save.Enabled=ready;save.Invalidate();Status(text,0);
  }
  void SaveAccount(){SaveRole(false);}
  async void SaveRole(bool limit){
    if(Busy||current==null||(limit?!limitRole.Visible||!limitRole.Enabled:!save.Enabled))return;
    Reveal(false);var before=current;
    bool gm=limit||role.CheckState==CheckState.Checked;
    string action=limit?"의 GM "+before.Level+"등급을 이 월드의 7등급으로 낮출까요?":gm?"에 GM 7등급을 부여할까요?":"의 GM "+before.Level+"등급 권한을 회수할까요?";
    if((before.Exists||gm)&&!Confirm(before.Name+" 계정"+action+
      (before.Exists?"\n비밀번호와 캐릭터는 유지됩니다. 다음 로그인부터 적용됩니다.":"")+
      (limit?"\n현재 권한을 백업합니다. 전 월드 권한이 있으면 이 월드 권한으로 바꿉니다.":"")+
      (gm?"\n\n7등급은 아이템 지급·NPC 삭제·서버 종료 등 관리 권한도 있습니다.\n다음 월드 시작부터 서버 공통 gm, gm visible, wp show 명령은 8등급 이상만 사용합니다.\n7등급은 일반 시야로 시작하며, GM 모드를 이용한 던전 입장 우회는 제한됩니다.":"")))return;
    string secret=before.Exists?null:pass.Text;
    Busy=true;delay.Stop();revision++;save.Working=true;
    who.Enabled=credentials.Enabled=role.Enabled=save.Enabled=CloseButton.Enabled=false;
    Status("계정을 저장하고 있습니다.",-1);
    try{
      var updated=await Task.Run(()=>limit?AccountStore.Limit(root,before):AccountStore.Save(root,before,secret,gm)).ConfigureAwait(false);
      OnDialog(()=>{
        pass.Clear();again.Clear();
        Busy=false;save.Working=false;who.Enabled=CloseButton.Enabled=true;
        Display(updated);
        Status(gm?"7등급 저장 · 월드 재시작 후 다시 로그인하세요.":before.Exists?"GM 권한을 회수했습니다. 다시 로그인해 주세요.":"일반 계정을 만들었습니다. 게임에 계정 이름을 직접 입력하세요.",100);
        CloseButton.Focus();Saved=true;
      });
    }catch(Exception ex){
      Exception error=ex;
      OnDialog(()=>{
        Busy=false;save.Working=false;who.Enabled=CloseButton.Enabled=true;
        RefreshName();Error(error);
      });
    }finally{secret=null;}
  }
}
