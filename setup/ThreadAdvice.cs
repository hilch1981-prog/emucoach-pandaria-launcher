using System;
using System.Runtime.InteropServices;

// A physical processor core is one RelationProcessorCore entry, including
// all of its SMT siblings. Never infer physical cores by halving logical CPUs.
// https://learn.microsoft.com/windows/win32/api/sysinfoapi/nf-sysinfoapi-getlogicalprocessorinformationex
static class ThreadAdvice {
  internal const string AI="PlayerBots.AI.ThreadCount";
  const int ProcessorCore=0;
  [DllImport("kernel32.dll",SetLastError=true)]
  [return:MarshalAs(UnmanagedType.Bool)]
  static extern bool GetLogicalProcessorInformationEx(int kind,[Out]byte[] data,ref int size);

  internal static int Count(byte[] data,int size){
    if(data==null||size<=0||size>data.Length)return 0;
    int count=0;
    for(int offset=0;offset<size;){
      if(size-offset<8||BitConverter.ToInt32(data,offset)!=ProcessorCore)return 0;
      int bytes=BitConverter.ToInt32(data,offset+4);
      if(bytes<48||bytes>size-offset)return 0;
      count++;offset+=bytes;
    }
    return count;
  }
  // x64 SYSTEM_LOGICAL_PROCESSOR_INFORMATION_EX. Each processor core has
  // exactly one GROUP_AFFINITY. Restrict a processor mask to its own group.
  internal static int Usable(byte[] data,int size,ulong mask){
    if(mask==0||Count(data,size)==0)return 0;
    int count=0;
    ulong seen=0;
    for(int offset=0;offset<size;offset+=BitConverter.ToInt32(data,offset+4)){
      if(BitConverter.ToUInt16(data,offset+30)!=1||BitConverter.ToUInt16(data,offset+40)!=0)return 0;
      ulong core=BitConverter.ToUInt64(data,offset+32);
      if(core==0||(seen&core)!=0)return 0;
      if((mask&core)!=0)count++;
      seen|=core;
    }
    return count;
  }
  internal static int PhysicalCores(){return PhysicalCores(null);}
  static int PhysicalCores(ulong? mask){
    if(IntPtr.Size!=8)return 0;
    try{
      int size=0;
      if(GetLogicalProcessorInformationEx(ProcessorCore,null,ref size)||Marshal.GetLastWin32Error()!=122||
         size<=0||size>4*1024*1024)return 0;
      var cores=new byte[size];
      if(!GetLogicalProcessorInformationEx(ProcessorCore,cores,ref size))return 0;
      return mask.HasValue?Usable(cores,size,mask.Value):Count(cores,size);
    }catch(EntryPointNotFoundException){}catch(DllNotFoundException){}
    return 0;
  }
  // The 8.1 distribution suggests roughly half of the CPU cores for the
  // local model. This is an optional comparison point, not a speed guarantee.
  internal static int ForAI(int cores){return cores<=0?0:Math.Max(1,cores/2);}
  // A process mask or explicit world affinity may only reduce the budget.
  internal static int Available(string configured){
    try{
      ulong limit;
      if(!ulong.TryParse(configured,System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out limit))return 0;
      using(var p=System.Diagnostics.Process.GetCurrentProcess()){
        ulong mask=unchecked((ulong)p.ProcessorAffinity.ToInt64());
        if(limit!=0)mask&=limit;
        return PhysicalCores(mask);
      }
    }catch(Exception){return 0;}
  }
  // The original server uses one map worker by default, the repack ships
  // four. CPU size alone cannot prevent contention on shared bot paths.
  internal static int ForMaps(int cores,int logical,int available,int bots,int now){
    if(cores<1||cores>logical||available<1||available>logical||bots<0||bots>5000||now<=0)return 0;
    int budget=Math.Min(cores,available);
    if(bots>0||budget<4)return 1;
    return budget<8?2:4;
  }
}
