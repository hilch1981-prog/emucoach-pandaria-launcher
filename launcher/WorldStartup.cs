using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

// Progress only affects the deadline. Readiness always requires the original
// process to be listening on its configured world port.
sealed class WorldStartup {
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
  internal void Reset(){lastRead=null;sampleAt=0;lastProgress=0;}
  internal bool StillWaiting(int seconds,Process process){
    if(seconds<sampleAt)return WithinLimit(seconds);
    sampleAt=seconds+5;
    return Wait(seconds,ReadBytes(process));
  }
  internal bool Wait(int seconds,ulong? bytes){
    if(bytes.HasValue){
      if(lastRead.HasValue&&bytes.Value>=lastRead.Value&&bytes.Value-lastRead.Value>=16384)
        lastProgress=seconds;
      lastRead=bytes;
    }
    return WithinLimit(seconds);
  }
  bool WithinLimit(int seconds){
    return seconds<=600||seconds<=1800&&lastProgress>0&&seconds-lastProgress<=180;
  }
}
