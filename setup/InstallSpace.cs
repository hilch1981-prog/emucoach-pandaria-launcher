using System;
using System.IO;
using System.Runtime.InteropServices;

// A policy for new installations only. The estimated transfer, extraction and
// backup budget already includes the normal reserve when compared to the floor.
sealed class InstallSpace {
  internal const long Unit=1024L*1024*1024, Minimum=50L*Unit;
  internal readonly long Free,Needed;
  internal bool Allowed {get{return Free>=Needed;}}
  static string Format(long bytes,bool up){
    // Round available space down, requirements up. 50 GiB minus 1 byte must
    // never look like an eligible 50.0 GB disk in the install window.
    decimal tenths=bytes*10m/Unit;
    return ((up?Math.Ceiling(tenths):Math.Floor(tenths))/10m).ToString("N1")+" GB";
  }
  internal string FreeText {get{return Format(Free,false);}}
  internal string Summary {
    get{return "필요 "+Format(Needed,true)+"   ·   남음 "+FreeText+
      (Allowed?"":"   ·   "+Format(Needed-Free,true)+" 부족");}
  }
  internal InstallSpace(long free,long estimate){
    if(free<0||estimate<0)throw new IOException(Unavailable);
    Free=free;Needed=Math.Max(Minimum,checked(estimate+SafeFiles.Reserve));
  }
  internal void Require(){
    if(!Allowed)throw new IOException("새 설치에는 최소 50 GB의 여유 공간이 필요합니다.\n"+Summary+
      "\n공간을 확보한 뒤 ‘다시 확인’을 누르거나 설치 위치를 바꾸세요.");
  }
  const string Unavailable="설치 위치의 여유 공간을 확인할 수 없습니다. 드라이브와 폴더 권한을 확인하세요.";
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true,EntryPoint="GetDiskFreeSpaceExW",ExactSpelling=true)]
  static extern bool DiskFree(string path,out ulong available,IntPtr size,IntPtr free);
  // Query the actual directory and the current user's quota, including a
  // volume mounted below a drive letter. Never create a directory to probe it.
  internal static long Available(string path){
    string p=SafeFiles.Full(path);
    if(Path.GetPathRoot(p).Length!=3)throw new IOException("로컬 드라이브를 선택하세요.");
    while(!string.IsNullOrEmpty(p)){
      try{
        var flags=File.GetAttributes(p);
        if((flags&FileAttributes.Directory)==0)throw new IOException("설치할 폴더의 위치를 확인하세요.");
        ulong bytes;
        if(!DiskFree(p,out bytes,IntPtr.Zero,IntPtr.Zero)||bytes>long.MaxValue)throw new IOException(Unavailable);
        return (long)bytes;
      }catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
      catch(UnauthorizedAccessException ex){throw new IOException(Unavailable,ex);}
      p=Path.GetDirectoryName(p);
    }
    throw new IOException(Unavailable);
  }
  internal static InstallSpace Inspect(string parent,bool server,long download){
    long free=Available(parent);
    return new InstallSpace(free,DirectInstall.Storage(parent,server,download));
  }
}
