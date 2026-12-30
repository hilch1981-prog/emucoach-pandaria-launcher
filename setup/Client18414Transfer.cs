using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

// One fixed helper release. Do not consult the PATH or a neighbouring
// installation. Open every verified program and DLL read-only through exit.
static partial class Client18414 {
  internal static string ReloadLabel(string action,long bytes,long total){
    return action+"  ·  "+(int)Math.Min(100,100d*bytes/Math.Max(1L,total))+"%";
  }
  // The same tool can print a rounded percent and then a final byte count.
  // Count only the pinned data paths, once. The final SHA pass is separate.
  static readonly Regex ItemProgress=new Regex(
    @"^\s*(?<name>(?:Data|Updates)/[A-Za-z0-9_./-]+\.MPQ)\s+(?:(?<percent>\d{1,3})%|(?<done>\d{1,12}) bytes(?:\s|$))",RegexOptions.CultureInvariant);
  internal static bool ProgressLine(string line,out Entry item,out long bytes){
    bytes=0;item=null;
    if(string.IsNullOrWhiteSpace(line)||line.Length>1024)return false;
    var m=ItemProgress.Match(line);
    if(!m.Success)return false;
    item=Media.FirstOrDefault(x=>x.Path==m.Groups["name"].Value);
    if(item==null)return false;
    if(m.Groups["done"].Success)return long.TryParse(m.Groups["done"].Value,out bytes)&&bytes==item.Length;
    int pc;
    if(!int.TryParse(m.Groups["percent"].Value,out pc)||pc>100)return false;
    bytes=item.Length*pc/100;
    return true;
  }
  sealed class Transfer {
    readonly object sync=new object();
    readonly Dictionary<string,long> seen=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
    readonly Stopwatch idle=Stopwatch.StartNew();
    string step="게임 실행 파일과 필수 구성 준비 중";
    internal Transfer(string folder){
      foreach(var item in Media){
        if(File.Exists(item.FileIn(folder)))seen[item.Path]=item.Length;
      }
    }
    // Ignore arbitrary network text and never display an external URL.
    internal void Read(object sender,DataReceivedEventArgs e){
      string line=e.Data;
      if(string.IsNullOrWhiteSpace(line)||line.Length>1024)return;
      lock(sync){
        idle.Restart();
        Entry item;long bytes;
        if(!ProgressLine(line,out item,out bytes))return;
        seen[item.Path]=bytes;
        step=ReloadLabel(Path.GetFileName(item.Path),bytes,item.Length);
      }
    }
    internal void Update(WorkReport work){
      string label;long total;
      lock(sync){
        if(idle.Elapsed.TotalMinutes>=15)throw new IOException("게임 파일 전송이 15분 동안 멈췄습니다. 같은 위치에서 다시 시도하세요.");
        label=step;total=seen.Values.Sum();
      }
      if(total>=DataBytes)work.Send("게임 실행 파일과 필수 구성 마무리 중  ·  원본 검사 대기",-1);
      else work.Send(label,total,DataBytes);
    }
  }
  static void Execute(string stage,WorkReport work){
    var locks=new List<FileStream>();
    try{
      foreach(var pin in Tools){
        work.Check();
        string path=pin.FileIn(stage);
        SafeFiles.NoLinks(stage,path);
        var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        locks.Add(stream);
        if(stream.Length!=pin.Length||ServerFiles.Hash(stream)!=pin.Hash)
          throw new InvalidDataException("설치 도구 검증에 실패해 실행하지 않았습니다.");
      }
      string exe=Path.Combine(stage,"wowrebuild.exe");
      string dataDir=Path.Combine(stage,"payload");
      if(Directory.EnumerateFileSystemEntries(stage).Count()!=Tools.Length+1)
        throw new InvalidDataException("설치 작업 폴더에 알 수 없는 파일이 있습니다.");
      SafeFiles.NoLinks(stage,dataDir);
      var progress=new Transfer(dataDir);
      work.Check();
      work.Send("한국어판 본체 준비  ·  WoWClientRebuilder "+ToolVersion,-1);
      var start=new ProcessStartInfo(exe,Arguments){
        WorkingDirectory=stage,UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,
        RedirectStandardOutput=true,RedirectStandardError=true,RedirectStandardInput=true
      };
      using(var p=new Process{StartInfo=start}){
        p.OutputDataReceived+=progress.Read;p.ErrorDataReceived+=progress.Read;
        if(!p.Start())throw new IOException("게임 설치 도구를 시작할 수 없습니다.");
        try{
          p.StandardInput.Close();
          p.BeginOutputReadLine();p.BeginErrorReadLine();
          while(!p.WaitForExit(400)){work.Check();progress.Update(work);}
          p.WaitForExit();work.Check();
          if(p.ExitCode!=0)throw new IOException("한국어판 파일을 모두 받지 못했습니다. 연결과 여유 공간을 확인하고 같은 위치에서 다시 시도하세요. (도구 종료 코드 "+p.ExitCode+")");
        }finally{
          // This is only the just-created installer, never the game or server.
          if(!p.HasExited){
            try{p.Kill();}catch(InvalidOperationException){}
            p.WaitForExit();
          }
        }
      }
    }finally{foreach(var stream in locks)stream.Dispose();}
  }
  internal static void FetchTool(string stage,WorkReport work){
    work.Check();
    string status="설치 도구 확인  ·  WoWClientRebuilder "+ToolVersion;
    work.Send(status,-1);
    byte[] zip;
    try{zip=E81Feed.Fetch(ToolUrl,ArchiveBytes,work,status);}
    catch(System.Net.WebException e){throw new IOException("게임 설치 도구를 받지 못했습니다. 인터넷 연결을 확인하고 다시 시도하세요.",e);}
    UnpackTool(stage,zip,work);
  }
}
