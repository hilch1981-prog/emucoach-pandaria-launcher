using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Collections.Generic;

// A verified copy of the running launcher takes over only after its parent's normal exit.
// No external scripting host is required for end users.
static class LauncherUpdate {
  internal const string Exe="판다리아 통합 런처.exe",Alias="판다리아 한글판 런처.exe",Guide="사용 안내.html";
  internal static Version Current {get{var v=Assembly.GetExecutingAssembly().GetName().Version;return new Version(v.Major,v.Minor,v.Build);}}
  internal static string Label {get{return Current.ToString(Current.Build==0?2:3);}}
  static readonly E81Channel Channel=E81Channel.For("launcher");
  static string Evt(string id,string purpose){return @"Local\Pandaria81_"+id+"_"+purpose;}
  static string Quote(string s){
    if(string.IsNullOrWhiteSpace(s)||s.Contains("\"")||s.EndsWith("\\"))throw new InvalidDataException("설치 위치를 확인하세요.");
    return "\""+s+"\"";
  }
  static void Log(string root,string msg) {
    try { File.AppendAllText(E81Feed.Local(root,"launcher-update.log"),DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"  "+msg.Replace("\r"," ").Replace("\n"," ")+Environment.NewLine,Encoding.UTF8); }catch{}
  }
  internal static bool Blocked(string root,E81Info info) {
    string p=E81Feed.Local(root,"launcher.failed");
    return File.Exists(p) && new FileInfo(p).Length<1024 && File.ReadAllText(p).Trim()==info.Hash;
  }
  static Process Start(string file,string args,bool minimized){
    var si=new ProcessStartInfo(file,args){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(file)};
    if(minimized)si.WindowStyle=ProcessWindowStyle.Minimized;
    return Process.Start(si);
  }
  static void CheckName(string target){
    if(!new[]{Exe,Alias}.Contains(Path.GetFileName(target),StringComparer.OrdinalIgnoreCase))
      throw new IOException("자동 갱신에는 원래 런처 파일 이름이 필요합니다. "+Exe);
    SafeFiles.NoLinks(Path.GetPathRoot(target),target);
  }
  internal static void Begin(string root,E81Info info,bool minimized,bool setup=false){
    BeginSwap(root,info,minimized,setup,false);
  }
  // The welcome screen has no server root. Only cache a newer signed
  // launcher, in a private directory bound to this exact launcher path.
  internal static string SetupCache(string target){
    CheckName(target);
    string home=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    if(string.IsNullOrEmpty(home))throw new IOException("사용자 저장 위치를 확인할 수 없습니다.");
    string id=E81Bundle.Digest(Encoding.UTF8.GetBytes(SafeFiles.Full(target).ToUpperInvariant())).Substring(0,24);
    string cache=SafeFiles.Under(home,@"PandariaLauncher\Setup\"+id);
    SafeFiles.NoLinks(home,cache);
    return cache;
  }
  internal static E81Info CheckSetup(WorkReport w){
    return E81Info.Parse(Channel,E81Feed.Fetch(Channel.Releases+"/latest/download/EmuCoach-8.1.update",0,w,Channel.Title));
  }
  internal static E81Info PrepareSetup(E81Info first,WorkReport w){
    if(first==null||first.Channel!=Channel||first.Version<=Current)throw new InvalidDataException("런처 업데이트 버전을 확인하세요.");
    string cache=SetupCache(Application.ExecutablePath);
    if(Blocked(cache,first))throw new IOException("이전 갱신 실패로 새 런처가 필요합니다.");
    var bundle=E81Feed.Get(cache,Channel,w);
    if(bundle==null||!bundle.Origin.StartsWith("정식 배포"))throw new IOException("최신 런처를 다시 확인할 수 없습니다.");
    E81Feed.Compare(first,bundle.Info);
    if(Blocked(cache,bundle.Info))throw new IOException("이전 갱신 실패로 새 런처가 필요합니다.");
    return bundle.Info;
  }
  internal static void BeginSetup(E81Info info){
    Swap(SetupCache(Application.ExecutablePath),info,false,false,false,true);
  }
  internal static void BeginSwap(string root,E81Info info,bool minimized,bool setup,bool resume) {
    Swap(root,info,minimized,setup,resume,false);
  }
  static void Swap(string root,E81Info info,bool minimized,bool setup,bool resume,bool welcome) {
    if(info==null||info.Channel.Id!="launcher"||info.Version<=Current)throw new InvalidDataException("더 높은 정식 버전이 있어야 갱신할 수 있습니다.");
    CheckName(Application.ExecutablePath);
    if(!welcome)ServerFiles.RequireBase(root,false);
    var present=E81Feed.Known(root,Channel);
    if(present==null||present.Hash!=info.Hash)throw new IOException("런처 배포 정보를 다시 확인하세요.");
    string id=Guid.NewGuid().ToString("N");
    // The relay is a byte-for-byte copy of the running version, never an arbitrary downloaded helper.
    string helper=E81Feed.Local(root,"LauncherRelay.exe");
    string previous=ServerFiles.Hash(Application.ExecutablePath);
    SafeFiles.Space(root,100L*1024*1024);
    SafeFiles.Atomic(helper,File.ReadAllBytes(Application.ExecutablePath));
    if(ServerFiles.Hash(helper)!=previous)throw new IOException("런처 교체 도구를 확인하지 못했습니다.");
    using(var parent=Process.GetCurrentProcess())
    using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,Evt(id,"ready")))
    using(var allow=new EventWaitHandle(false,EventResetMode.ManualReset,Evt(id,"go")))
    using(var proc=Start(helper,"--release-relay "+Quote(root)+" "+parent.Id+" "+parent.StartTime.ToUniversalTime().Ticks+
       " "+id+" "+info.Hash+" "+(welcome?"4":resume?"3":setup?"2":minimized?"1":"0"),true)){
      var timer=Stopwatch.StartNew();
      while(!ready.WaitOne(120)){
        if(proc.HasExited ||timer.Elapsed.TotalSeconds>25)throw new IOException("런처 교체 준비를 마치지 못했습니다. 백업 폴더 쓰기 권한과 업데이트 기록을 확인하세요.");
      }
      allow.Set();
    }
  }
  internal static bool Restarted {
    get {var args=Environment.GetCommandLineArgs();return args.Length==6&&args[1]=="--update-open"&&Regex.IsMatch(args[2],"^[a-f0-9]{32}$")&&args[4]=="--root";}
  }
  internal static bool ContinueStart{get;private set;}
  internal static bool Returning {get{return Restarted&&(Environment.GetCommandLineArgs()[3]=="2"||ContinueStart);}}
  internal static bool Minimized {get{ return Restarted&&Environment.GetCommandLineArgs()[3]=="1"; }}
  internal static void SetupOpened(){
    var args=Environment.GetCommandLineArgs();
    if(args.Length==5&&args[1]=="--update-open"&&Regex.IsMatch(args[2],"^[a-f0-9]{32}$")&&args[3]=="4"&&args[4]=="--choose")
      SignalOpen();
  }
  internal static void Opened(){
    if(Restarted)SignalOpen();
  }
  static void SignalOpen(){
    try {
      using(var done=EventWaitHandle.OpenExisting(Evt(Environment.GetCommandLineArgs()[2],"opened"))){
        ContinueStart=done.Set()&&Environment.GetCommandLineArgs()[3]=="3";
      }
    }catch(WaitHandleCannotBeOpenedException){}
  }
  static Process Reopen(string path,string root,string id,bool small,bool setup=false,bool resume=false,bool welcome=false){
    if(welcome)return Start(path,"--update-open "+id+" 4 --choose",false);
    return Start(path,"--update-open "+id+" "+(resume?"3":setup?"2":small?"1":"0")+" --root "+Quote(root),small);
  }
  internal static int Relay(string[] a) {
    int pid;long ticks;
    if(a.Length!=8||!int.TryParse(a[3],out pid)||!long.TryParse(a[4],out ticks)||
      !Regex.IsMatch(a[5],"^[a-f0-9]{32}$")||!Regex.IsMatch(a[6],"^[A-F0-9]{64}$")||(a[7]!="0"&&a[7]!="1"&&a[7]!="2"&&a[7]!="3"&&a[7]!="4"))return 20;
    string root=SafeFiles.Full(a[2]),id=a[5],target=null,backup=null,oldHash=null,staged=null,guide=null;
    bool welcome=a[7]=="4",small=a[7]=="1",exited=false,changed=false,guideWas=false,guideChanged=false;
    var copies=new List<string>();
    var updated=new List<string>();
    Process child=null;
    try {
      if(!ServerFiles.SamePath(Application.ExecutablePath,E81Feed.Local(root,"LauncherRelay.exe")))return 21;
      if(!welcome){
        if(!Discovery.IsServer(root))return 21;
        ServerFiles.RequireBase(root,false);
      }
      E81Info info;
      E81Bundle payload;
      using(var caller=Process.GetProcessById(pid))
      using(var ready=EventWaitHandle.OpenExisting(Evt(id,"ready")))
      using(var allow=EventWaitHandle.OpenExisting(Evt(id,"go"))){
        if(caller.StartTime.ToUniversalTime().Ticks!=ticks||caller.SessionId!=Process.GetCurrentProcess().SessionId)return 22;
        target=caller.MainModule.FileName;
        CheckName(target);
        if(welcome&&!ServerFiles.SamePath(root,SetupCache(target)))return 21;
        oldHash=ServerFiles.Hash(target);
        if(ServerFiles.Hash(Application.ExecutablePath)!=oldHash)return 23;
        info=E81Feed.Known(root,Channel);
        if(info==null||info.Hash!=a[6]||info.Version<=Current)return 24;
        payload=E81Feed.Cached(root,info,new WorkReport());
        string folder=Path.GetDirectoryName(target);
        SafeFiles.Space(folder,100L*1024*1024);
        staged=E81Feed.Local(root,"candidate-"+id+".bin");
        SafeFiles.Atomic(staged,payload.Files[Exe]);
        var asm=AssemblyName.GetAssemblyName(staged);
        if(asm.Version.ToString(3)!=info.Version.ToString()||asm.Name!="launcher"||
           FileVersionInfo.GetVersionInfo(staged).FileVersion!=info.Version+".0" ||
           ServerFiles.Hash(staged)!=E81Bundle.Digest(payload.Files[Exe]))throw new InvalidDataException("배포한 런처의 내부 버전이 일치하지 않습니다.");
        copies.Add(target);
        string other=Path.Combine(folder,Path.GetFileName(target).Equals(Exe,SafeFiles.Ci)?Alias:Exe);
        SafeFiles.NoLinks(folder,other);
        if(File.Exists(other)&&ServerFiles.Hash(other)==oldHash)copies.Add(other);
        guide=Path.Combine(folder,Guide);
        SafeFiles.NoLinks(folder,guide);
        guideWas=File.Exists(guide);
        if(guideWas&&(new FileInfo(guide).Length>2097152||!File.ReadAllText(guide,Encoding.UTF8).Contains("판다리아 통합 런처")))guide=null;
        backup=Path.Combine(root,@"KO_Patch\backup",DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-launcher-"+id.Substring(0,6));
        SafeFiles.NoLinks(root,backup);
        Directory.CreateDirectory(backup);
        foreach(string dest in copies){
          string keep=Path.Combine(backup,Path.GetFileName(dest));
          File.Copy(dest,keep,false);
          if(ServerFiles.Hash(keep)!=oldHash)throw new IOException("런처 원본 백업에 실패했습니다.");
        }
        if(guide!=null&&guideWas)File.Copy(guide,Path.Combine(backup,Guide),false);
        File.WriteAllText(Path.Combine(backup,"복구 목록.txt"),"런처    "+Current+"   →   "+info.Version+"\r\n대상    "+folder+
           "\r\n"+string.Join("\r\n",copies)+"\r\n문제가 생기면 런처를 닫고 같은 파일명으로 되돌리세요.",Encoding.UTF8);
        Log(root,"교체 준비   "+Current+" -> "+info.Version+"   "+backup);
        ready.Set();
        if(!allow.WaitOne(10000)||!caller.WaitForExit(30000)){
          Log(root,"교체 보류   기존 런처가 제한 시간 안에 닫히지 않았습니다. 원본을 유지했습니다. 런처를 다시 실행하세요.");
          return 25;
        }
        exited=true;
      }
      foreach(string dest in copies){
        CheckName(dest);
        if(ServerFiles.Hash(dest)!=oldHash)throw new IOException("기존 파일이 변경되어 교체하지 않습니다.");
        SafeFiles.Atomic(dest,payload.Files[Exe]);
        changed=true;updated.Add(dest);
        if(ServerFiles.Hash(dest)!=E81Bundle.Digest(payload.Files[Exe]))throw new InvalidDataException("저장 후 확인값 오류");
      }
      if(guide!=null){
        if(guideWas ? (!File.Exists(guide)||ServerFiles.Hash(guide)!=ServerFiles.Hash(Path.Combine(backup,Guide))):File.Exists(guide))throw new IOException("안내서가 변경되었습니다.");
        SafeFiles.Atomic(guide,payload.Files[Guide]);guideChanged=true;
      }
      using(var done=new EventWaitHandle(false,EventResetMode.ManualReset,Evt(id,"opened"))){
        child=Reopen(target,root,id,small,a[7]=="2",a[7]=="3",welcome);
        var sw=Stopwatch.StartNew();
        while(!done.WaitOne(250)){
          if(child.HasExited||sw.Elapsed.TotalSeconds>45)throw new IOException("새 런처의 정상 실행을 확인할 수 없습니다.");
        }
        if(child.WaitForExit(1600))throw new IOException("새 런처가 시작 직후 닫혔습니다.");
      }
      Log(root,"교체 및 시작 확인   "+info.Version+"   "+info.Hash);
      return 0;
    }catch(Exception ex) {
      Log(root,"교체 실패   "+ex.Message);
      try{
        if(exited){
          SafeFiles.Atomic(E81Feed.Local(root,"launcher.failed"),Encoding.ASCII.GetBytes(a[6]));
          if(child!=null&&!child.HasExited){child.CloseMainWindow();if(!child.WaitForExit(10000))throw new IOException("새 창이 실행 중입니다. 백업 위치 "+backup);}
          if(changed)foreach(string dest in updated){
            var old=File.ReadAllBytes(Path.Combine(backup,Path.GetFileName(dest)));
            if(E81Bundle.Digest(old)!=oldHash)throw new IOException("원본 백업의 확인값이 달라졌습니다.");
            SafeFiles.Atomic(dest,old);
          }
          if(guideChanged&&guideWas)SafeFiles.Atomic(guide,File.ReadAllBytes(Path.Combine(backup,Guide)));
          if(guideChanged&&!guideWas&&File.Exists(guide))File.Delete(guide);
          if(ServerFiles.Hash(target)==oldHash){
            using(var previous=Reopen(target,root,Guid.NewGuid().ToString("N"),small,false,false,welcome)){}
            Log(root,"이전 버전 복구   "+Current);
          }
        }
      }catch(Exception rollback){Log(root,"수동 복구 필요   "+backup+"   "+rollback.Message);}
      return 26;
    }finally{
      if(child!=null)child.Dispose();
      if(staged!=null)try{if(File.Exists(staged))File.Delete(staged);}catch{}
    }
  }
}
