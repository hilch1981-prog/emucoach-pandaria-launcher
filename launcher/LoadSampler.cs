using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

enum ModelState { Checking, Off, Stopped, Unknown, Loaded, Error, MemoryError, VideoMemoryError, Changed }

sealed class LiveWorld {
  internal readonly int Pid;
  internal readonly DateTime Since;
  internal readonly string File,Log,Model,Enabled;
  internal readonly bool Stopped,Starting,Reload,FreshLog;
  internal LiveWorld(ServerRuntime rt,SavedWorldState saved=null){
    var w=rt.World;
    Pid=w.Ready&&rt.WorldProblem==null?w.Pid:0;
    Since=w.Since;File=w.PathName;Log=Path.Combine(rt.Repack,"Server.log");
    Stopped=w.Off;Starting=w.State==ServiceState.Starting;
    Enabled=rt.Problem==null?rt.Get(Kanana.Flag):"";
    Model=rt.Get("PlayerBots.AI.Model");
    FreshLog=rt.Get("Appender.Server").Trim().EndsWith("Server.log,w",StringComparison.OrdinalIgnoreCase);
    if(saved==null){saved=new SavedWorldState();saved.Refresh(rt);}
    Reload=Pid>0&&saved.AiPending;
  }
  internal bool Same(LiveWorld other){
    return other!=null&&other.Pid==Pid&&other.Since==Since&&other.File==File&&other.Model==Model&&
      other.Enabled==Enabled&&other.Reload==Reload&&other.Stopped==Stopped&&other.Starting==Starting;
  }
  internal ModelState InspectModel(){
    if(Reload)return ModelState.Changed;
    if(Enabled=="0")return ModelState.Off;
    if(Enabled!="1")return ModelState.Unknown;
    if(Stopped)return ModelState.Stopped;
    if(Starting)return ModelState.Checking;
    if(Pid==0||!FreshLog||!string.Equals(Model,Core.Model,StringComparison.OrdinalIgnoreCase))return ModelState.Unknown;
    return ModelLog.Read(Log,Since);
  }
}

sealed class LoadSample {
  internal LiveWorld World;
  internal double At;
  internal double? Cpu,Ram,Gpu,Vram,WorldCpu,WorldRam;
  internal double VramTotal,SharedLimit,RamTotal;
  internal double? VramUsed,SharedUsed,RamUsed;
  internal bool CpuPending,GpuPending,WorldPending;
  internal string Card,Luid;
  internal ModelState Model;
}

sealed class LoadSampler:IDisposable {
  [StructLayout(LayoutKind.Sequential)]
  struct Memory {
    internal uint Size,Percent;
    internal ulong Total,Free,TotalPage,FreePage,TotalVirtual,FreeVirtual,Extended;
  }
  [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out ulong idle,out ulong kernel,out ulong user);
  [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Memory info);
  [DllImport("kernel32.dll")] static extern ushort GetActiveProcessorGroupCount();
  readonly GpuCounters gpu=new GpuCounters();
  ulong previous,previousIdle;
  long? processTime;
  LiveWorld last;
  double at;
  static readonly Stopwatch clock=Stopwatch.StartNew();
  internal static double Now {get{return clock.Elapsed.TotalSeconds;}}
  internal LoadSample Measure(LiveWorld world){
    var s=new LoadSample{At=Now,World=world,Model=ModelState.Unknown};
    if(s.At-at>7){previous=0;processTime=null;}
    at=s.At;
    var m=new Memory{Size=(uint)Marshal.SizeOf(typeof(Memory))};
    if(GlobalMemoryStatusEx(ref m)&&m.Total>0&&m.Total>=m.Free){
      s.RamTotal=m.Total;s.RamUsed=m.Total-m.Free;s.Ram=s.RamUsed*100.0/m.Total;
    }
    ulong idle,kernel,user,delta=0;
    if(GetActiveProcessorGroupCount()==1&&GetSystemTimes(out idle,out kernel,out user)){
      ulong total=kernel+user;
      if(previous!=0&&total>previous&&idle>=previousIdle&&idle-previousIdle<=total-previous){
        delta=total-previous;
        s.Cpu=100.0*(delta-(idle-previousIdle))/delta;
      }else s.CpuPending=previous==0;
      previous=total;previousIdle=idle;
    }else previous=0;
    long? used=null;
    if(world!=null){
      if(world.Pid>0){
        try{
          using(var p=Process.GetProcessById(world.Pid)){
            if(!p.HasExited&&p.StartTime==world.Since&&ServerFiles.SamePath(p.MainModule.FileName,world.File)){
              used=p.TotalProcessorTime.Ticks;
              if(delta!=0&&world.Same(last)&&processTime.HasValue&&used>=processTime)
                s.WorldCpu=Math.Min(100.0,(used.Value-processTime.Value)*100.0/delta);
              else s.WorldPending=!world.Same(last)||s.CpuPending;
              long resident=p.WorkingSet64;
              if(s.RamTotal>0&&resident>0&&resident<=s.RamTotal)s.WorldRam=resident*100.0/s.RamTotal;
            }
          }
        }catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
      }
      if(world.Pid==0||used.HasValue)s.Model=world.InspectModel();
    }
    processTime=used;last=world;
    gpu.Sample(s);
    return s;
  }
  public void Dispose(){gpu.Dispose();}
}

// All measurements run off the UI thread. Disposal never waits for a driver.
sealed class MonitorLoop:IDisposable {
  readonly ManualResetEvent finish=new ManualResetEvent(false);
  internal volatile MeterPoint Context;
  internal readonly PerformanceJournal Journal=new PerformanceJournal();
  internal volatile Health Last;
  internal MonitorLoop(){
    new Thread(Watch){IsBackground=true,Name="Pandaria resource monitor"}.Start();
  }
  void Watch(){
    using(var sampler=new LoadSampler()){
      var history=new LoadHistory();
      while(!finish.WaitOne(0)){
        var point=Context;
        try{Last=history.Add(sampler.Measure(point==null?null:point.World));Journal.Write(point,Last);}
        catch{history=new LoadHistory();Last=new Health(new LoadSample{At=LoadSampler.Now,Model=ModelState.Unknown});}
        if(finish.WaitOne(2000))break;
      }
    }
    finish.Dispose();
  }
  int closed;
  public void Dispose(){if(Interlocked.Exchange(ref closed,1)==0)finish.Set();}
}
