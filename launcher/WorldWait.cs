using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

// Progress only affects the deadline. Readiness always requires the original
// process to be listening on its configured world port.
sealed class WorldWait {
  [StructLayout(LayoutKind.Sequential)]
  struct Counters {
    internal ulong ReadOperations,WriteOperations,OtherOperations;
    internal ulong ReadBytes,WriteBytes,OtherBytes;
  }
  [DllImport("kernel32.dll")]
  static extern bool GetProcessIoCounters(IntPtr process,out Counters counters);
  internal static ulong? ReadBytes(Process process){
    if(process==null)return null;
    try{
      Counters counters;
      if(GetProcessIoCounters(process.Handle,out counters))return counters.ReadBytes;
    }catch(InvalidOperationException){}catch(Win32Exception){}catch(NotSupportedException){}
    return null;
  }
  ulong? lastRead;
  int sampleAt,lastProgress;
  bool closing,portObserved,markerObserved;

  internal void Reset(bool shutdown=false){
    closing=shutdown;
    portObserved=markerObserved=false;
    lastRead=null;
    sampleAt=lastProgress=0;
  }
  // Only sample a process the caller has matched to the original PID and start time.
  // For shutdown, a closed port and a fresh log marker buy time once each.
  // Neither proves process exit, which is checked separately in Main.Advance.
  internal bool StillWaiting(int seconds,Process process,bool closed=false,bool halted=false){
    if(process==null){
      lastRead=null;
      return WithinLimit(seconds);
    }
    if(seconds<sampleAt)return Wait(seconds,null,closed,halted);
    sampleAt=seconds+5;
    return Wait(seconds,ReadBytes(process),closed,halted);
  }
  internal bool Wait(int seconds,ulong? bytes,bool closed=false,bool halted=false){
    if(closing){
      if((closed&&!portObserved)||(halted&&!markerObserved))lastProgress=seconds;
      portObserved|=closed;
      markerObserved|=halted;
    }
    if(bytes.HasValue){
      if(lastRead.HasValue&&bytes.Value>=lastRead.Value&&bytes.Value-lastRead.Value>=16384)
        lastProgress=seconds;
      lastRead=bytes;
    }
    return WithinLimit(seconds);
  }
  bool WithinLimit(int seconds){
    return seconds<=(closing?180:600)||(seconds<=1800&&lastProgress>0&&seconds-lastProgress<=180);
  }
}
