using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

// DXGI capacities and WDDM counters are paired by adapter LUID. A laptop's
// system-memory allowance is never added to its dedicated video memory.
sealed class GpuCounters:IDisposable {
  [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
  struct Desc {
    [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] internal string Name;
    internal uint Vendor,Device,Sub,Revision;
    internal UIntPtr Dedicated,Reserved,Shared;
    internal uint Low,High,Flags;
  }
  [StructLayout(LayoutKind.Sequential)]
  struct Item {internal IntPtr Name; internal uint Status; internal double Value;}
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  [DllImport("dxgi.dll",ExactSpelling=true)] static extern int CreateDXGIFactory1(ref Guid id,out IntPtr factory);
  [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int EnumAdapters1(IntPtr self,uint index,out IntPtr adapter);
  [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int GetDesc1(IntPtr self,out Desc description);
  static Delegate Method(IntPtr self,int slot,Type type){
    return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(self),slot*IntPtr.Size),type);
  }
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  [DllImport("pdh.dll",ExactSpelling=true)] static extern int PdhOpenQueryW(IntPtr source,IntPtr data,out IntPtr query);
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  [DllImport("pdh.dll",ExactSpelling=true,CharSet=CharSet.Unicode)]
  static extern int PdhAddEnglishCounterW(IntPtr query,string path,IntPtr data,out IntPtr counter);
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  [DllImport("pdh.dll",ExactSpelling=true)] static extern int PdhCollectQueryData(IntPtr query);
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  [DllImport("pdh.dll",ExactSpelling=true)] static extern int PdhGetFormattedCounterArrayW(IntPtr counter,uint format,ref uint size,out uint count,IntPtr array);
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  [DllImport("pdh.dll",ExactSpelling=true)] static extern int PdhCloseQuery(IntPtr query);
  IntPtr query,busy,dedicated,shared;
  string luid;
  Desc adapter;
  bool first;
  int misses;
  double retry;
  internal string AdapterId {get{return luid;}}
  static bool Find(out Desc pick){
    pick=new Desc();
    Guid id=new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
    IntPtr factory;
    if(CreateDXGIFactory1(ref id,out factory)!=0||factory==IntPtr.Zero)return false;
    try{
      var next=(EnumAdapters1)Method(factory,12,typeof(EnumAdapters1));
      for(uint i=0;i<32;i++){
        IntPtr a;
        if(next(factory,i,out a)!=0||a==IntPtr.Zero)break;
        try {
          Desc d;
          if(((GetDesc1)Method(a,10,typeof(GetDesc1)))(a,out d)!=0||(d.Flags&3)!=0||string.IsNullOrWhiteSpace(d.Name))continue;
          if(pick.Name==null||d.Dedicated.ToUInt64()>pick.Dedicated.ToUInt64())pick=d;
        }finally{Marshal.Release(a);}
      }
    }finally{Marshal.Release(factory);}
    return pick.Name!=null;
  }
  IntPtr Add(string path){
    IntPtr c;
    return PdhAddEnglishCounterW(query,path,IntPtr.Zero,out c)==0?c:IntPtr.Zero;
  }
  bool Connect(){
    if(!Find(out adapter))return false;
    luid="luid_0x"+adapter.High.ToString("x8")+"_0x"+adapter.Low.ToString("x8")+"_phys_0";
    if(PdhOpenQueryW(IntPtr.Zero,IntPtr.Zero,out query)!=0)return false;
    busy=Add(@"\GPU Engine(*)\Utilization Percentage");
    dedicated=Add(@"\GPU Adapter Memory(*)\Dedicated Usage");
    shared=Add(@"\GPU Adapter Memory(*)\Shared Usage");
    first=true;misses=0;
    return true;
  }
  static Dictionary<string,double> Read(IntPtr counter){
    var items=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);
    if(counter==IntPtr.Zero)return items;
    uint bytes=0,count;
    const int more=unchecked((int)0x800007D2);
    const uint format=0x200|0x8000; // PDH_FMT_DOUBLE | PDH_FMT_NOCAP100
    int stride=Marshal.SizeOf(typeof(Item));
    if(PdhGetFormattedCounterArrayW(counter,format,ref bytes,out count,IntPtr.Zero)!=more)return items;
    for(int round=0;round<3&&bytes>0&&bytes<=16777216;round++){
      int size=(int)bytes;
      IntPtr buffer=Marshal.AllocHGlobal(size);
      try{
        int err=PdhGetFormattedCounterArrayW(counter,format,ref bytes,out count,buffer);
        if(err==more)continue;
        if(err!=0||count>size/stride)break;
        for(int i=0;i<count;i++){
          var item=(Item)Marshal.PtrToStructure(IntPtr.Add(buffer,i*stride),typeof(Item));
          if(item.Name==IntPtr.Zero||item.Status>1||item.Value<0||double.IsNaN(item.Value)||double.IsInfinity(item.Value))continue;
          items[Marshal.PtrToStringUni(item.Name)]=item.Value;
        }
        break;
      }finally{Marshal.FreeHGlobal(buffer);}
    }
    return items;
  }
  internal static double? Busiest(IDictionary<string,double> readings,string id){
    var engines=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);
    string token="_"+id+"_eng_";
    foreach(var kv in readings){
      int start=kv.Key.IndexOf(token,StringComparison.OrdinalIgnoreCase);
      if(start<0||kv.Value<0||kv.Value>101||double.IsNaN(kv.Value))continue;
      start+=token.Length;
      int end=kv.Key.IndexOf('_',start);
      if(end<=start)continue;
      string key=kv.Key.Substring(start,end-start);
      double old;engines.TryGetValue(key,out old);engines[key]=old+kv.Value;
    }
    if(engines.Count==0)return null;
    return Math.Min(100,engines.Values.Max());
  }
  internal void Sample(LoadSample s){
    try{
      if(query==IntPtr.Zero){
        if(s.At<retry)return;
        retry=s.At+30;
        if(!Connect())return;
      }
      s.Card=adapter.Name;s.Luid=luid;
      s.VramTotal=adapter.Dedicated.ToUInt64();
      s.SharedLimit=adapter.Shared.ToUInt64();
      s.GpuPending=first;
      if(PdhCollectQueryData(query)!=0){if(++misses>2)Dispose();return;}
      double mem;
      if(Read(dedicated).TryGetValue(luid,out mem)&&s.VramTotal>0&&mem<=s.VramTotal){
        s.VramUsed=mem;s.Vram=mem*100/s.VramTotal;
      }
      if(Read(shared).TryGetValue(luid,out mem))s.SharedUsed=mem;
      if(!first)s.Gpu=Busiest(Read(busy),luid);
      first=false;
      if(s.Gpu.HasValue||s.Vram.HasValue||s.SharedUsed.HasValue)misses=0;
      else if(++misses>=4)Dispose();
    }catch{Dispose();}
  }
  public void Dispose(){
    if(query!=IntPtr.Zero){PdhCloseQuery(query);query=IntPtr.Zero;}
  }
}
