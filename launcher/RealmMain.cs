using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Main {
  Btn bRealm;
  string remoteRealm="",realmClient;
  DateTime realmRead;
  void ReadRealm(bool force){
    if(!force&&client==realmClient&&DateTime.UtcNow<realmRead)return;
    realmRead=DateTime.UtcNow.AddSeconds(4);
    realmClient=client;
    try{remoteRealm=ServerChoice.Selected(root,client);}catch{remoteRealm=null;}
    if(bRealm==null)return;
    bRealm.Text=remoteRealm==null?"접속 서버  ·  확인 필요":RemoteChosen?"접속 서버  ·  다른 서버":"접속 서버  ·  내 PC";
    bRealm.AccessibleName=bRealm.Text;
    tips.SetToolTip(bRealm,"접속 주소 변경  /  내 서버 초대");
    tips.SetToolTip(bGame,RemoteChosen?"저장한 주소로 게임만 실행합니다.":"DB, 로그인, 월드가 준비된 뒤 게임을 시작합니다.");
  }
  bool RemoteChosen {get{return !String.IsNullOrEmpty(remoteRealm);}}
  void RealmMenu(){
    if(phase!=0||opening||prompting||switching||hubOpen||releaseWriting)return;
    prompting=true;
    try{
      using(var dialog=new RealmDialog(root,client))dialog.ShowDialog(this);
    }catch(Exception){Say("접속 설정을 읽지 못했습니다. 게임 경로와 설정 파일을 확인하세요.",true);}
    finally{
      prompting=false;
      if(!IsDisposed){ReadRealm(true);nextClientRead=DateTime.MinValue;Buttons();Invalidate();}
    }
  }
  async Task PlayRemote(){
    string file=client,address=remoteRealm;
    checkingGame=opening=true;CancelAudit();
    try{
      Buttons();Say("다른 서버의 접속 설정을 확인합니다.");
      await Task.Run(()=>{
        if(InstallState.CheckGame(file)!=Present.Yes)throw new IOException("간편 설치에서 Wow.exe와 게임 자료를 확인하세요.");
        ServerChoice.Require(root,file,address);
        if(Language.Running(Path.GetDirectoryName(file)))throw new IOException("선택한 게임이 이미 실행 중입니다.");
      });
      if(IsDisposed||switching||releaseWriting||phase!=0||hubOpen||client!=file)return;
      bool chat;
      if(!ConfirmGameChat(out chat))return;
      if(IsDisposed||switching||releaseWriting||phase!=0||hubOpen||client!=file)return;
      ServerChoice.Require(root,file,address);
      if(Language.Running(Path.GetDirectoryName(file)))throw new IOException("이미 실행 중인 게임을 확인하세요.");
      var now=DateTime.Now;
      if(Run(file,Path.GetDirectoryName(file),game:true,withChat:chat)){
        launchedGame=file;gameRequested=now;
        if(coins!=null){coins.Dispose();coins=null;}
        Say("다른 서버 설정으로 게임을 실행했습니다.");
      }
    }catch(Exception e){
      if(!IsDisposed)Inform(e is IOException?e.Message:"접속 설정 확인에 실패했습니다. 게임을 시작하지 않았습니다.");
    }finally{checkingGame=opening=false;if(!IsDisposed){ReadRealm(true);Buttons();}}
  }
}