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
  internal static int PhysicalCores(){
    if(IntPtr.Size!=8)return 0;
    try{
      int size=0;
      if(GetLogicalProcessorInformationEx(ProcessorCore,null,ref size)||Marshal.GetLastWin32Error()!=122||
         size<=0||size>4*1024*1024)return 0;
      var cores=new byte[size];
      if(!GetLogicalProcessorInformationEx(ProcessorCore,cores,ref size))return 0;
      return Count(cores,size);
    }catch(EntryPointNotFoundException){}catch(DllNotFoundException){}
    return 0;
  }
  // The 8.1 distribution suggests roughly half of the CPU cores for the
  // local model. This is an optional comparison point, not a speed guarantee.
  internal static int ForAI(int cores){return cores<=0?0:Math.Max(1,cores/2);}
  // We have evidence for 1 with bots, no basis for increasing map workers
  // according to a hardware tier alone. Zero means "no recommendation".
  internal static int ForMaps(int bots,int now){return bots>0&&now>0?1:0;}
}
