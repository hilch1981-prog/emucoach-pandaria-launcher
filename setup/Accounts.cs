using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Main {
  async void ManageAccount(){
    if(prompting||hubOpen||opening||switching||phase!=0||releaseWriting||!Enabled)return;
    CancelAudit();
    bool ownsDialog=false;
    try{
      runtime.Reload(true);RefreshStatus();
      if(!runtime.Sql.Ready){
        if(runtime.Issue!=null){Say("간편 설치에서 서버를 먼저 준비해 주세요.",true);OpenHub(0);return;}
        if(!Ask("계정을 관리하려면 서버 연결이 필요합니다.\n서버를 켜고 계정 생성 화면을 열까요?",false))return;
        OpenAfterCheck(false);
        while(!IsDisposed&&(opening||starting))await Task.Delay(180);
        if(IsDisposed||switching||hubOpen||phase!=0||!runtime.Sql.Ready)return;
      }
      hubOpen=ownsDialog=true;
      using(var dialog=new AccountDialog(root)){
        dialog.ShowDialog(this);
        if(dialog.Saved)Say("계정 설정을 저장했습니다. 다음 로그인부터 적용됩니다.");
      }
    }catch(Exception x){if(!IsDisposed)Say(x.Message,true);}
    finally{if(ownsDialog&&!IsDisposed){hubOpen=false;RefreshStatus();nextReleaseAttempt=DateTime.MinValue;}}
  }
}

sealed class AccountDialog : Studio {
  readonly string root;
  readonly Timer delay=new Timer{Interval=340};
  readonly TextBox who,pass,again;
  readonly Panel credentials,existing,roleCard;
  readonly CheckBox role;
  readonly Label state,details,roleHelp,info;
  readonly Btn save;
  readonly Button retry;
  int revision;
  AccountInfo current;
  internal bool Saved;
  internal AccountDialog(string folder):base("판다리아  ·  계정 생성",548,498){
    root=folder;
    L(this,"계정 생성",28,17,470,42,28,Ui.White,true);
    L(this,"기존 계정 이름을 입력하면 GM 권한을 바꿀 수 있습니다.",30,60,495,25,15,Design.Sub);
    L(this,"계정 이름",30,107,107,30,16,Ui.White,true);
    who=Field(this,"계정 이름",146,100,372,false);
    state=L(this,"영문과 숫자로 1~16자까지 입력해 주세요.",148,145,367,26,14,Design.Sub);
    retry=Link(this,"다시 확인",430,143,89,()=>RefreshName());retry.Visible=false;
    credentials=Box(this,30,177,488,108,Design.Canvas);
    L(credentials,"비밀번호",0,6,109,32,16,Ui.White,true);
    pass=Field(credentials,"비밀번호",116,0,372,true);
    L(credentials,"비밀번호 확인",0,60,113,32,16,Ui.White,true);
    again=Field(credentials,"비밀번호 확인",116,54,372,true);
    existing=Box(this,30,177,488,99,Design.Bar);
    L(existing,"현재 권한",16,11,118,32,15,Ui.Gold,true);
    details=L(existing,"",132,11,341,32,18,Ui.White,true);
    info=L(existing,"",16,50,457,32,14,Design.Clear);
    roleCard=Box(this,30,292,488,78,Design.Card);
    role=Put(roleCard,new CheckBox{Text=" GM 권한",AccessibleName="GM 권한",ForeColor=Ui.White,Font=Ui.F(17,true),
      Cursor=Cursors.Hand,BackColor=Design.Card,Checked=false,AutoSize=false},17,8,453,30);
    roleHelp=L(roleCard,"",36,37,445,30,14,Design.Sub);
    roleHelp.Cursor=Cursors.Hand;roleHelp.Click+=(s,e)=>{if(role.Enabled)role.CheckState=role.CheckState==CheckState.Checked?CheckState.Unchecked:CheckState.Checked;};
    Footer(30,376,488);
    save=B(this,"계정 생성","gm",0,228,423,172,49,SaveAccount,16);
    CloseButton=B(this,"닫기","back",3,410,423,108,49,Close);
    AcceptButton=save;CancelButton=CloseButton;
    delay.Tick+=async(s,e)=>{delay.Stop();await InspectName();};
    who.TextChanged+=(s,e)=>RefreshName();
    pass.TextChanged+=(s,e)=>ShowAction();again.TextChanged+=(s,e)=>ShowAction();
    role.CheckStateChanged+=(s,e)=>ShowAction();
    Shown+=(s,e)=>who.Focus();
    FormClosed+=(s,e)=>{revision++;delay.Stop();};
    Disposed+=(s,e)=>delay.Dispose();
    RefreshName();
  }
  TextBox Field(Control parent,string label,int x,int y,int width,bool secret){
    var frame=Box(parent,x,y,width,44,Design.Line);
    var fill=Box(frame,1,1,width-2,42,Design.Bar);
    var input=Put(fill,new TextBox{AccessibleName=label,UseSystemPasswordChar=secret,BorderStyle=BorderStyle.None,MaxLength=64,
      BackColor=Design.Bar,ForeColor=Ui.White,Font=Ui.F(18),ImeMode=ImeMode.Disable},12,10,width-26,24);
    input.Enter+=(s,e)=>frame.BackColor=Ui.Teal;
    input.Leave+=(s,e)=>frame.BackColor=Design.Line;
    fill.Click+=(s,e)=>input.Focus();
    return input;
  }
  void RefreshName(){
    if(Busy)return;
    revision++;delay.Stop();current=null;retry.Visible=false;state.Width=367;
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
        state.Width=274;state.Text="계정을 확인하지 못했습니다.";state.ForeColor=Ui.Red;
        retry.Visible=true;Status(message);MessageLine.ForeColor=Ui.Red;
      });
    }
  }
  void Display(AccountInfo a){
    current=a;
    credentials.Visible=credentials.Enabled=!a.Exists;
    existing.Visible=a.Exists;
    state.Text=a.Exists?"기존 계정  ·  "+a.Name:"새 계정  ·  "+a.Name;
    state.ForeColor=Ui.Teal;
    role.Enabled=true;
    role.CheckState=a.Level>=AccountStore.MiniBar?CheckState.Checked:a.Level>0?CheckState.Indeterminate:CheckState.Unchecked;
    details.Text=a.Level==0?"일반 계정":"GM "+a.Level+"등급"+(a.Level<AccountStore.MiniBar?"  ·  일부 기능 제한":"");
    info.Text=a.Online?"접속 중입니다. 완전히 로그아웃한 뒤 다시 접속해 주세요.":"비밀번호와 캐릭터는 그대로 유지됩니다.";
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
      else if(raising)roleHelp.Text="저장하면 이 월드에서 GM 7등급을 부여합니다.";
      else if(a.Level>=AccountStore.MiniBar)roleHelp.Text="체크를 해제하고 저장하면 GM 권한을 회수합니다.";
      else if(a.Level>0)roleHelp.Text="체크 후 저장하면 7등급, 해제 후 저장하면 일반 계정이 됩니다.";
      text=ready?"변경한 권한은 다음 로그인부터 적용됩니다.":"변경할 권한을 선택하세요.";
    }else if(a!=null){
      save.Text=gm?"GM 계정 생성":"계정 생성";
      if(gm)roleHelp.Text="이 월드에서 GM 7등급으로 생성합니다. GM 미니바 사용 가능";
      bool valid=AccountStore.Valid(pass.Text);
      ready=valid&&pass.Text==again.Text;
      text=!valid?"비밀번호도 영문과 숫자로 1~16자까지 입력해 주세요.":again.Text.Length==0?"비밀번호를 한 번 더 입력해 주세요.":
        !ready?"비밀번호가 일치하지 않습니다.":gm?"GM 권한이 있는 계정을 만듭니다.":"일반 계정으로 만듭니다.";
    }
    save.AccessibleName=save.Text;
    save.Enabled=ready;save.Invalidate();Status(text,0);
  }
  async void SaveAccount(){
    if(Busy||current==null||!save.Enabled)return;
    var before=current;
    bool gm=role.CheckState==CheckState.Checked;
    if((before.Exists||gm)&&!Confirm(before.Name+" 계정"+(gm?"에 GM 7등급을 부여할까요?":"의 GM "+before.Level+"등급 권한을 회수할까요?")+
      (before.Exists?"\n비밀번호와 캐릭터는 유지됩니다. 다음 로그인부터 적용됩니다.":"\nGM 미니바를 사용할 수 있는 새 계정이 생성됩니다.")))return;
    string secret=before.Exists?null:pass.Text;
    Busy=true;delay.Stop();revision++;
    who.Enabled=credentials.Enabled=role.Enabled=save.Enabled=CloseButton.Enabled=false;
    Status("계정을 저장하고 있습니다.",-1);
    try{
      var updated=await Task.Run(()=>AccountStore.Save(root,before,secret,gm)).ConfigureAwait(false);
      OnDialog(()=>{
        pass.Clear();again.Clear();
        Busy=false;who.Enabled=CloseButton.Enabled=true;
        Display(updated);
        Status((before.Exists?gm?"GM 권한을 부여했습니다.":"GM 권한을 회수했습니다.":gm?"GM 계정을 만들었습니다.":"일반 계정을 만들었습니다.")+
          (before.Exists?" 다시 로그인해 주세요.":" 게임에서 로그인해 주세요."),100);
        CloseButton.Focus();Saved=true;
      });
    }catch(Exception ex){
      Exception error=ex;
      OnDialog(()=>{
        Busy=false;who.Enabled=CloseButton.Enabled=true;
        RefreshName();Error(error);
      });
    }finally{secret=null;}
  }
}
