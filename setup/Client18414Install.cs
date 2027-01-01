using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

// Read only media from a chosen game or a previously downloaded v4 ZIP.
// Never import their programs, settings, journal or add-ons. Read streamed
// MPQs up to the raw length and require a match on the complete payload.
static partial class Client18414 {
  static bool CopyData(Stream input,long sourceLength,string dest,Entry pin,WorkReport work){
    if(!CompatibleData(pin.Length,sourceLength))return false;
    Directory.CreateDirectory(Path.GetDirectoryName(dest));
    bool complete=false;
    using(var output=new FileStream(dest+".in",FileMode.CreateNew,FileAccess.Write,FileShare.None,1<<20,FileOptions.SequentialScan))
    using(var sha=new SHA256Cng()){
      var buf=new byte[(int)Math.Min(pin.Length,1<<20)];
      string label="보유 자료 확인  ·  "+Path.GetFileName(pin.Path);
      for(long done=0;done<pin.Length;){
        work.Check();
        int n=input.Read(buf,0,(int)Math.Min(buf.Length,pin.Length-done));
        if(n==0)break;
        output.Write(buf,0,n);sha.TransformBlock(buf,0,n,null,0);done+=n;
        work.Send(label,done,pin.Length);
      }
      sha.TransformFinalBlock(buf,0,0);
      complete=output.Length==pin.Length&&BitConverter.ToString(sha.Hash).Replace("-","")==pin.Hash;
    }
    if(complete)File.Move(dest+".in",dest);else File.Delete(dest+".in");
    return complete;
  }
  internal static bool Reuse(string dir,string dest,Entry item,WorkReport work){
    if(dir==null)return false;
    string file=item.FileIn(dir);
    if(!File.Exists(file))return false;
    SafeFiles.NoLinks(dir,file);
    // The game can have a writable handle to an MPQ even while idle. This
    // source is optional. Never lock it for writing or rely on file length:
    // CopyData hashes the actual bytes sent to the private staging file.
    FileStream input;
    try{input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite,1<<20,FileOptions.SequentialScan);}
    catch(IOException ex){
      int code=ex.HResult&0xffff;
      if(code!=32&&code!=33)throw;
      work.Send("사용 중인 원본은 그대로 두고 다른 경로로 자료를 준비합니다.  ·  "+item.Path,-1);
      return false;
    }
    using(input)return CopyData(input,input.Length,dest,item,work);
  }
  static Dictionary<string,ZipArchiveEntry> ZipData(ZipArchive zip){
    var files=new Dictionary<string,ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
    if(zip==null)return files;
    foreach(var entry in zip.Entries){
      string path=entry.FullName.Replace('\\','/');
      int slash=path.IndexOf('/');
      if(slash<=0||path.StartsWith(".")||path.Contains(":"))continue;
      string suffix=path.Substring(slash+1);
      if(AcceptManifest(suffix))files.Add(suffix,entry);
    }
    if(files.Count!=30)throw new InvalidDataException("기존 ZIP에서 사용할 공통 자료 30개를 확인하지 못했습니다.");
    return files;
  }
  // A cache contains data only, named by pinned digest. Its contents are
  // never executed, trusted as completion or placed directly in the game.
  internal static string ResumeFolder(string parent){
    return SafeFiles.Under(ArchiveSource.Cache(parent),".pandaria-18414-koKR-EU");
  }
  static string CacheItem(string cache,Entry item){
    string path=SafeFiles.Under(cache,item.Hash+".part");
    SafeFiles.NoLinks(cache,path);
    return path;
  }
  // Scratch and stage share a volume. On a mechanical disk copying 23 GB
  // between them also doubles the space used. Move only a complete, checked
  // cache entry. Source games and ZIPs always go through the read-only path.
  internal static bool TakeComplete(string scratch,string dest,Entry pin,WorkReport work){
    work.Check();
    if((File.GetAttributes(scratch)&FileAttributes.ReparsePoint)!=0)return false;
    using(var s=new FileStream(scratch,FileMode.Open,FileAccess.Read,FileShare.Read,1<<20,FileOptions.SequentialScan)){
      if(s.Length!=pin.Length||work.Hash(s,"이어받을 자료 검사  ·  "+Path.GetFileName(pin.Path))!=pin.Hash)return false;
    }
    work.Check();
    Directory.CreateDirectory(Path.GetDirectoryName(dest));
    File.Move(scratch,dest);
    return true;
  }
  internal static long Seed(string dir,string cache,string source,ZipArchive legacy,WorkReport work){
    string local=Discovery.KnownClient(source)?Path.GetDirectoryName(source):null;
    var zip=ZipData(legacy);
    var journal=new StringBuilder(Header);
    long reused=0;
    foreach(var item in Media){
      work.Check();
      string dest=item.FileIn(dir);
      string prior=CacheItem(cache,item);
      var cached=new FileInfo(prior);
      bool fresh=false;
      if(cached.Exists&&cached.Length==item.Length)
        fresh=TakeComplete(prior,dest,item,work);
      if(!fresh)fresh=Reuse(local,dest,item,work);
      ZipArchiveEntry entry;
      if(!fresh&&zip.TryGetValue(item.Path,out entry)){
        using(var s=entry.Open())fresh=CopyData(s,entry.Length,dest,item,work);
        if(!fresh)throw new InvalidDataException("보유 ZIP 자료의 확인값이 다릅니다.  "+item.Path);
      }
      if(fresh){journal.Append(item.Path).Append('\n');reused+=item.Length;}
      else if(cached.Exists&&cached.Length>0&&cached.Length<item.Length){
        Directory.CreateDirectory(Path.GetDirectoryName(dest));
        using(var s=new FileStream(prior,FileMode.Open,FileAccess.Read,FileShare.Read))
        using(var t=new FileStream(dest+".part",FileMode.CreateNew,FileAccess.Write,FileShare.None))
          work.Pump(s,t,"중단된 자료 준비  ·  "+Path.GetFileName(item.Path),0,cached.Length,cached.Length);
      }
    }
    File.WriteAllText(Path.Combine(dir,".wcr-journal"),journal.ToString(),new UTF8Encoding(false));
    work.Send("검증한 자료 "+KoreanMedia.Amount(reused)+" 재사용  ·  남은 자료 "+KoreanMedia.Amount(DataBytes-reused)+"  ·  실행 파일 별도",-1);
    return reused;
  }
  // The only deletion targets are digest-named copies created by this
  // installer in its locked scratch cache. Never clean a user-selected path.
  static void SaveProgress(string dir,string cache,bool success){
    foreach(var item in Media){
      try{
        string prior=CacheItem(cache,item);
        if(success){if(File.Exists(prior))File.Delete(prior);continue;}
        string file=item.FileIn(dir);
        if(!File.Exists(file))file+=".part";
        if(!File.Exists(file))continue;
        SafeFiles.NoLinks(dir,file);
        var len=new FileInfo(file).Length;
        if(len<=0||len>item.Length)continue;
        if(File.Exists(prior)){
          if(new FileInfo(prior).Length>len)continue;
          File.Replace(file,prior,null);
        }else File.Move(file,prior);
      }catch(IOException){}catch(InvalidDataException){}catch(UnauthorizedAccessException){}
    }
  }
  internal static FileStream LockCache(string parent,string cache){
    string marker=Path.Combine(cache,"client18414.lock");
    SafeFiles.NoLinks(parent,marker);
    Directory.CreateDirectory(cache);
    bool existing=File.Exists(marker);
    if(!existing&&Directory.EnumerateFileSystemEntries(cache).Any())
      throw new IOException("이어받기 전용 폴더에 다른 파일이 있습니다. 다른 설치 위치를 선택하세요.");
    try{
      var hold=new FileStream(marker,existing?FileMode.Open:FileMode.CreateNew,existing?FileAccess.Read:FileAccess.ReadWrite,FileShare.None);
      try{
        byte[] expected=Encoding.ASCII.GetBytes(ToolHash);
        if(!existing){hold.Write(expected,0,expected.Length);hold.Flush(true);}
        else{
          byte[] actual=new byte[expected.Length];
          if(hold.Length!=expected.Length||hold.Read(actual,0,actual.Length)!=actual.Length||!expected.SequenceEqual(actual))
            throw new InvalidDataException("게임 이어받기 위치를 확인할 수 없습니다. 다른 폴더를 선택하세요.");
        }
        return hold;
      }catch{hold.Dispose();throw;}
    }catch(IOException ex){throw new IOException("게임 설치 위치가 사용 중입니다. 같은 폴더에 설치 중인지 확인하세요.",ex);}
  }
  internal static string Install(string parent,string target,string root,string game,string zipFile,WorkReport work,Action committing,bool keep){
    string cache=ResumeFolder(parent);
    string ini=root==null?null:Path.Combine(root,"launcher.ini");
    string iniBefore=null;
    if(root!=null){
      ServerFiles.RequireBase(root,false);SafeFiles.NoLinks(root,ini);iniBefore=WorldOptions.Read(ini);
    }
    using(var hold=LockCache(parent,cache)){
      string stage=SafeFiles.Stage(parent);
      string fresh=Path.Combine(stage,"payload"),file=Path.Combine(target,Discovery.GameExe);
      bool published=false;
      try{
        Directory.CreateDirectory(fresh);
        work.Check();
        using(var input=string.IsNullOrEmpty(zipFile)?null:Package.Client.Open(zipFile,work))
        using(var zip=input==null?null:new ZipArchive(input,ZipArchiveMode.Read,true)){
          FetchTool(stage,work);
          Seed(fresh,cache,game,zip,work);
        }
        Execute(stage,work);
        Validate(fresh,work);
        // The rebuilder writes a one-time display preset and the default
        // login port. Only its two freshly verified templates are removed.
        // Use the existing profile writer for both default and custom ports.
        foreach(var pin in Prefs)File.Delete(pin.FileIn(fresh));
        var task=new Core(work){Root=root??ArchiveSource.Cache(parent),StandaloneGame=root==null,RepairAddons=true};
        DirectInstall.PrepareGame(task,Path.Combine(fresh,Discovery.GameExe),file,work,committing);
        work.Check();
        if(root!=null&&WorldOptions.Read(ini)!=iniBefore)
          throw new IOException("설치 중 게임 연결 설정이 변경되어 기존 연결을 유지합니다. 다시 확인하세요.");
        if(keep)DirectInstall.RequireSavedClient(root,game);
        if(Directory.Exists(target)||File.Exists(target))throw new IOException("설치 위치가 사용 중입니다. 기존 폴더는 변경하지 않았습니다.");
        Directory.Move(fresh,target);
        published=true;
        if(root!=null&&!keep){
          try{DirectInstall.Remember(root,file);}
          catch(Exception e){throw new IOException("한국어판 설치는 끝났지만 경로를 저장하지 못했습니다. ‘폴더 선택’으로 연결하세요.\n"+target,e);}
        }
        work.Send("한국어 게임과 애드온 3종 설치 완료",100);
        return file;
      }finally{
        SaveProgress(fresh,cache,published);
        SafeFiles.ClearStage(parent,stage);
      }
    }
  }
}
