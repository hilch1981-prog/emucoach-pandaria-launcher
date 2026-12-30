using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

// Only a whitelist of numeric options may cross this boundary. Never copy
// paths, game account data, raw console lines, player names or model prompts.
static class TuningKeys {
  internal static readonly string[] Graphics={"farclip","particleDensity","environmentDetail","shadowTextureSize"};
  internal static readonly string[] Labels={"시야 거리","입자 밀도","환경 세부 묘사","그림자 해상도"};
  internal const string Whisper="PlayerBots.Chat.WhisperResponse",Chat="PlayerBots.Chat.Enable";
  internal static readonly string[] Server={MapWorkers.Bots,Kanana.Flag,Chat,Whisper,"PlayerBots.DynamicManagement","PlayerBots.ForceActive","PlayerBots.PlayerbotEnableWorld",
    MapWorkers.Key,"PlayerBots.GearScale","PlayerBots.AI.ThreadCount","PlayerBots.AI.ContextSize","GameType","MaxPlayerLevel","Rate.XP.Kill"};
  static readonly Regex DecimalOnly=new Regex(@"\A[0-9]{1,10}(?:\.[0-9]{1,9})?\z",RegexOptions.CultureInvariant);
  internal static string Number(string s){return s!=null&&DecimalOnly.IsMatch(s)?s:"—";}
  internal static string ConfigPath(string file){return Path.Combine(Path.GetDirectoryName(file),@"WTF\Config.wtf");}
  internal static string ClientText(string file){
    var path=ConfigPath(file);
    SafeFiles.NoLinks(Path.GetDirectoryName(file),path);
    if(!File.Exists(path))return "";
    if(new FileInfo(path).Length>1024*1024)throw new IOException("Config.wtf 파일이 너무 큽니다.");
    return WorldOptions.Read(path);
  }
  internal static string[] Options(string text){return Graphics.Select(k=>TuningState.CanSet(text,k)?Number(Language.Setting(text,k)):"—").ToArray();}
}

// Immutable per-sample context captured on the UI thread. The sampler
// handles disk reads and output in the background, away from button events.
sealed class MeterPoint {
  internal readonly LiveWorld World;
  internal readonly string Game,Root,Phase,SettingState,Bots,Users,Values,Distribution;
  internal readonly bool Lite;
  internal MeterPoint(ServerRuntime rt,LiveWorld world,SavedWorldState state,Snap snapshot,string file,bool light,string distribution,BotBudget budget=null){
    World=world;Game=file;Root=rt.Root;Lite=light;
    Phase=rt.Issue!=null?"확인 불가":world.Stopped?"꺼짐":world.Starting?"시작 중":
      snapshot!=null&&snapshot.Unverified?"응답 미확인":snapshot==null||snapshot.Checking?"확인 중":
      world.Pid>0&&FieldReport.Fresh(snapshot,DateTime.UtcNow)?"가동":"확인 불가";
    SettingState=rt.Problem!=null?"확인 불가":state.Unknown?"적용 미확인":TuningKeys.Server.Any(state.Pending)?"재실행 대기":"파일 저장값";
    Values=String.Join("\t",TuningKeys.Server.Select(k=>rt.Problem==null?TuningKeys.Number(rt.Get(k)):"—"));
    bool ok=Phase=="가동"&&FieldReport.Fresh(snapshot,DateTime.UtcNow);
    Bots=ok?snapshot.All.Count(e=>e.Bot).ToString(CultureInfo.InvariantCulture):"—";
    Users=ok?snapshot.Players.ToString(CultureInfo.InvariantCulture):"—";
    Distribution=budget!=null?budget.Summary:BotLayout.Known.Any(l=>l.Name==distribution)?distribution:"미확인";
  }
}

sealed class PerformanceJournal {
  internal const long Limit=4*1024*1024;
  internal const string NoData="—";
  internal static readonly string Header="측정 시각\tCPU %\tRAM %\tGPU %\t전용 VRAM %\t월드 CPU %\t월드 RAM %\t월드\t게임\t설정 기준\t접속 봇\t접속 유저\tAI 상태\t런처 절약\t논리 CPU\tRAM MiB\t전용 VRAM MiB\t공유 사용 MiB\t저장 배치\t"+
    String.Join("\t",TuningKeys.Server)+"\t"+String.Join("\t",TuningKeys.Graphics)+"\tPC 판정\t월드 판정";
  static readonly UTF8Encoding EncodingLog=new UTF8Encoding(true,true);
  internal static string Folder(string root){return Path.Combine(root,@"KO_Patch\diagnostics");}
  internal static string Target(string root){return Path.Combine(Folder(root),"system.tsv");}
  static string Old(string root){return Path.Combine(Folder(root),"system-previous.tsv");}
  internal volatile string Status="첫 측정 대기";
  internal volatile string Latest;
  string beforePath,lastClient;
  DateTime beforeWrite,nextGameCheck;
  string gameState="확인 중";
  long beforeLength=-1;
  string[] graphics;
  double lastAt=double.NegativeInfinity;
  readonly object sync=new object();
  readonly Queue<string> recent=new Queue<string>();
  internal string[] Window(){lock(sync)return recent.ToArray();}
  internal static string Percent(double? n,bool pending=false){
    return n.HasValue&&!double.IsNaN(n.Value)&&n>=0&&n<=100?n.Value.ToString("0.00",CultureInfo.InvariantCulture):pending?"확인 중":"확인 불가";
  }
  static string MB(double? n){return n.HasValue&&n.Value>=0&&n.Value<1024d*1024*1024*1024*128?(n.Value/1048576).ToString("0",CultureInfo.InvariantCulture):NoData;}
  void ReadGame(string game){
    try{
      if(String.IsNullOrWhiteSpace(game)||!File.Exists(game))throw new IOException();
      if(game!=lastClient||DateTime.UtcNow>=nextGameCheck){
        if(!Discovery.ValidExe(game))throw new IOException();
        gameState=Language.Running(Path.GetDirectoryName(game))?"실행":"꺼짐";
        lastClient=game;nextGameCheck=DateTime.UtcNow.AddSeconds(4);
      }
      string path=TuningKeys.ConfigPath(game);
      var file=new FileInfo(path);
      if(!file.Exists)throw new InvalidDataException();
      if(path!=beforePath||file.LastWriteTimeUtc!=beforeWrite||file.Length!=beforeLength){
        graphics=TuningKeys.Options(TuningKeys.ClientText(game));
        beforeWrite=file.LastWriteTimeUtc;beforeLength=file.Length;beforePath=path;
      }
    }catch{
      beforePath=null;graphics=Enumerable.Repeat(NoData,4).ToArray();
      if(game!=lastClient||DateTime.UtcNow>=nextGameCheck){lastClient=null;gameState="확인 불가";}
    }
  }
  internal static string Line(MeterPoint p,Health h,string game,string[] values,DateTime at){
    var d=h.Data;
    if(!p.World.Same(d.World))throw new IOException("측정 대상이 변경됐습니다.");
    return String.Join("\t",at.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture),Percent(d.Cpu,d.CpuPending),Percent(d.Ram),Percent(d.Gpu,d.GpuPending),Percent(d.Vram),
      Percent(d.WorldCpu,d.WorldPending),Percent(d.WorldRam,d.WorldPending),p.Phase,game,p.SettingState,p.Bots,p.Users,d.Model.ToString(),p.Lite?"켬":"끔",Environment.ProcessorCount.ToString(),
      MB(d.RamTotal>0?(double?)d.RamTotal:null),MB(d.VramTotal>0?(double?)d.VramTotal:null),MB(d.SharedUsed),p.Distribution,p.Values,String.Join("\t",values.Select(TuningKeys.Number)),
      Health.Label(h.Pc),Health.Label(h.Server));
  }
  static void Own(string root,string f){
    SafeFiles.NoLinks(root,f);
    if(!File.Exists(f))return;
    if(new FileInfo(f).Length>Limit+8192)throw new IOException("로그 크기를 확인하세요.");
    using(var r=new StreamReader(f,EncodingLog,true,1024)){
      if(r.ReadLine()!=Header)throw new IOException("기존 로그 형식이 다릅니다.");
    }
  }
  internal static void Append(string root,string row){
    string path=Target(root);
    if(!Directory.Exists(Path.Combine(root,"Repack")))throw new IOException("서버 폴더 미연결");
    Own(root,path);
    if(File.Exists(path)&&new FileInfo(path).Length>=Limit){
      string old=Old(root);Own(root,old);
      if(File.Exists(old))File.Replace(path,old,null);
      else File.Move(path,old);
    }
    if(!File.Exists(path))SafeFiles.Atomic(path,EncodingLog.GetPreamble().Concat(EncodingLog.GetBytes(Header+"\r\n")).ToArray());
    using(var stream=new FileStream(path,FileMode.Append,FileAccess.Write,FileShare.ReadWrite|FileShare.Delete)){
      byte[] bytes=EncodingLog.GetBytes(row+"\r\n");
      stream.Write(bytes,0,bytes.Length);
    }
  }
  internal static string[] Tail(string root,int want){
    var result=new Queue<string>();
    foreach(string path in new[]{Old(root),Target(root)}){
      Own(root,path);if(!File.Exists(path))continue;
      using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
      using(var r=new StreamReader(f,EncodingLog)){
        if(f.Length>512*1024){f.Seek(-512*1024,SeekOrigin.End);while(f.ReadByte()!=10&&f.Position<f.Length){}}
        string s;
        while((s=r.ReadLine())!=null){
          if(s==Header||s.Length>2048||s.Count(c=>c=='\t')!=Header.Count(c=>c=='\t'))continue;
          if(want>0){result.Enqueue(s);if(result.Count>want)result.Dequeue();}
        }
      }
    }
    return result.ToArray();
  }
  internal void Write(MeterPoint p,Health h){
    if(p==null||h==null||h.Data.At<=lastAt)return;
    lastAt=h.Data.At;
    try{
      var now=DateTime.Now;
      ReadGame(p.Game);
      string row=Line(p,h,gameState,graphics,now);
      lock(sync){
        recent.Enqueue(row);
        while(recent.Count>90)recent.Dequeue();
      }
      Latest=row;
      Append(p.Root,row);
      Status=now.ToString("HH:mm:ss")+" 기록";
    }catch{Status="기록 불가 · 저장 폴더 확인";}
  }
}
partial class Main {
  internal string ActiveLayout;
  internal Health Measures{get{return view;}}
  internal PerformanceJournal Journal{get{return monitor==null?null:monitor.Journal;}}
}
