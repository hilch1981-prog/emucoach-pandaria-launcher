using System;
using System.Diagnostics;
using System.IO;
using System.Linq;

sealed partial class ServerArchive {
  // A solid block can end a file in the middle of any output buffer. Check
  // the exact byte count and the CRC recorded for every stream, including
  // files that cross a dictionary reset or an x86 instruction boundary.
  sealed class Sink : IDisposable {
    readonly Entry[] data;
    readonly string root;
    readonly MemoryStream world;
    readonly WorkReport report;
    readonly string progress;
    readonly long total;
    FileStream current;
    long done,remaining;
    int index;
    uint crc;
    internal Sink(ServerArchive pack,string folder,MemoryStream memory,WorkReport w){
      root=folder;world=memory;report=w;total=pack.total;
      data=pack.entries.Where(x=>x.Size!=0).ToArray();
      progress=pack.package.Name+"  ·  내장 압축 풀기";
      report.Send(progress,0,total);
    }
    internal void Write(byte[] b,int start,int length){
      while(length>0){
        report.Check();
        Need(index<data.Length);
        Entry file=data[index];
        if(remaining==0){
          if(world==null){
            string path=SafeFiles.Under(root,file.Relative);
            SafeFiles.NoLinks(root,path);
            current=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,FileOptions.SequentialScan);
          }
          crc=uint.MaxValue;remaining=file.Size;
        }
        int n=(int)Math.Min(length,remaining);
        crc=Crc(crc,b,start,n);
        if(world==null)current.Write(b,start,n);else world.Write(b,start,n);
        start+=n;length-=n;remaining-=n;done+=n;
        if(remaining==0){
          if(~crc!=file.Crc)throw new InvalidDataException("압축을 푼 파일의 검사값이 다릅니다.  "+file.Relative);
          if(current!=null){
            Need(current.Length==file.Size);
            string path=current.Name;
            current.Dispose();current=null;
            File.SetLastWriteTimeUtc(path,file.Modified);
          }
          index++;
        }
      }
      report.Send(progress,done,total);
    }
    internal void EndBlock(int count){Need(index==count&&remaining==0);}
    internal void Finish(){Need(done==total&&index==data.Length);}
    public void Dispose(){if(current!=null)current.Dispose();}
  }
  void Unpack(string stage,MemoryStream world,WorkReport w){
    w.Check();
    if(stage!=null){
      Need(world==null&&package==Package.Server&&!Directory.EnumerateFileSystemEntries(stage).Any());
      foreach(var file in entries) {
        if(file.Size!=0)continue;
        w.Check();
        string path=SafeFiles.Under(stage,file.Relative);
        SafeFiles.NoLinks(stage,path);
        if(file.Directory)Directory.CreateDirectory(path);
        else{
          using(File.Open(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){}
          File.SetLastWriteTimeUtc(path,file.Modified);
        }
      }
    }else Need(world!=null&&package==Package.World);
    source.Position=32;
    using(var sink=new Sink(this,stage,world,w)){
      int count=0;
      foreach(var b in blocks){
        if(b.Branch){
          var branch=new MediaBranch(sink.Write);
          MediaLzma.Block(source,b.Packed,b.Size,branch.Write,w);
          branch.Finish();
        }else MediaLzma.Block(source,b.Packed,b.Size,sink.Write,w);
        count+=b.Count;
        sink.EndBlock(count);
      }
      sink.Finish();
    }
    w.Check();
  }
  internal static byte[] World(string archive,WorkReport w) {
    using(var input=Package.World.Open(archive,w))
    using(var output=new MemoryStream(38254080)){
      new ServerArchive(Package.World,input).Unpack(null,output,w);
      return output.GetBuffer();
    }
  }
  void VerifyFiles(string stage,WorkReport w){
    w.Send("서버 압축 해제 결과 확인",0);
    int count=0;
    foreach(var file in entries){
      w.Check();
      string path=SafeFiles.Under(stage,file.Relative);
      var info=new FileInfo(path);
      if((file.Directory?!Directory.Exists(path):!info.Exists||info.Length!=file.Size)||
        (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
        throw new InvalidDataException("압축을 푼 파일이 없거나 크기가 다릅니다.  "+file.Relative);
      if((++count&511)==0)w.Send("서버 압축 해제 결과 확인",100*count/entries.Count);
    }
    w.Send("서버 압축 해제 결과 확인",100);
  }
  static string InstalledEngine(){
    foreach(var folder in new[]{Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86}){
      string d=Environment.GetFolderPath(folder);
      if(!string.IsNullOrEmpty(d)){
        string path=Path.Combine(d,"7-Zip","7z.exe");
        if(File.Exists(path))return path;
      }
    }
    return null;
  }
  void Native(string exe,string stage,WorkReport w){
    w.Check();
    string args="x -y -bso0 -bsp0 -bse0 -o\""+stage+"\" -- \""+source.Name+"\"";
    var info=new ProcessStartInfo(exe,args){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=stage};
    w.Send("MOPPREMIUM.7z  ·  7-Zip으로 압축 푸는 중",-1);
    using(var p=Process.Start(info)){
      var sw=Stopwatch.StartNew();
      try{
        while(!p.WaitForExit(350)){
          w.Check();
          w.Send("MOPPREMIUM.7z  ·  7-Zip으로 압축 푸는 중    "+(int)sw.Elapsed.TotalSeconds+"초",-1);
        }
        w.Check();
        if(p.ExitCode!=0)throw new InvalidDataException("7-Zip 종료 코드 "+p.ExitCode);
      }finally{
        if(!p.HasExited){
          try{p.Kill();}catch(InvalidOperationException){}
          p.WaitForExit();
        }
      }
    }
  }
  static string Problem(Exception e){
    if(e is PathTooLongException)return "설치 경로가 너무 깁니다. 예를 들어 D:\\Pandaria를 선택하세요.";
    int code=e.HResult&65535;
    if(e is UnauthorizedAccessException||code==5)return "설치 폴더의 파일을 만들 수 없습니다. 쓰기 권한과 보안 프로그램의 차단 기록을 확인하세요.";
    if(code==112||code==39)return "설치 드라이브에 남은 공간이 부족합니다. 공간을 확보한 뒤 같은 위치에서 다시 시도하세요.";
    if(code==32||code==33)return "다른 프로그램에서 파일을 사용 중입니다. 파일을 닫고 다시 시도하세요.";
    return e.Message;
  }
  // Keep each attempt private. In particular, never restore over a partial
  // 7-Zip extraction or retry after a user cancellation.
  internal static string Server(string archive,string parent,WorkReport w){
    using(var input=Package.Server.Open(archive,w)){
      string stage=null;
      try{
        var pack=new ServerArchive(Package.Server,input);
        string engine=InstalledEngine();
        if(engine!=null){
          stage=SafeFiles.Stage(parent);
          try{
            pack.Native(engine,stage,w);
            pack.VerifyFiles(stage,w);
            w.Check();
            string ready=stage;stage=null;return ready;
          }catch(Exception e){
            if(!(e is InvalidDataException||e is System.ComponentModel.Win32Exception||e is FileNotFoundException))throw;
            w.Check();
            w.Send("7-Zip으로 풀지 못해 내장 방식으로 다시 풉니다.  ·  "+e.Message,-1);
            SafeFiles.ClearStage(parent,stage);
            if(Directory.Exists(stage))throw new IOException("7-Zip 임시 폴더 정리를 마치지 못했습니다.  "+stage,e);
            stage=null;
          }
        }
        w.Check();
        SafeFiles.Space(parent,pack.total);
        stage=SafeFiles.Stage(parent);
        pack.Unpack(stage,null,w);
        pack.VerifyFiles(stage,w);
        w.Check();
        string result=stage;stage=null;return result;
      }catch(Exception e){
        if(!(e is IOException||e is InvalidDataException||e is UnauthorizedAccessException||e is System.ComponentModel.Win32Exception))throw;
        throw new IOException("MOPPREMIUM.7z 압축 해제 중 오류가 발생했습니다.\n"+Problem(e),e);
      }finally{if(stage!=null)SafeFiles.ClearStage(parent,stage);}
    }
  }
}
