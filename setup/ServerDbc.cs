using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;

// Repack is the world process's working directory. DataDir, not the launcher
// directory or a client locale directory, owns the server's base DBC files.
static class ServerDbc {
  static readonly Regex Setting=new Regex(@"(?im)^[ \t]*DataDir[ \t]*=[ \t]*(.*?)[ \t]*\r?$");
  static readonly Regex Value=new Regex(@"^(?:""(?<value>[^""\r\n]+)""|(?<value>[^"";#\r\n]+?))[ \t]*(?:[;#].*)?$");
  internal static string Data(string root){
    string rep=Path.Combine(root,"Repack"),conf=Path.Combine(rep,"worldserver.conf");
    SafeFiles.NoLinks(root,conf);
    var rows=Setting.Matches(WorldOptions.Read(conf));
    if(rows.Count!=1)throw new InvalidDataException("월드 설정의 DataDir 항목을 하나로 확인할 수 없습니다.");
    var m=Value.Match(rows[0].Groups[1].Value);
    string v=m.Groups["value"].Value.Trim().Replace('/','\\');
    if(!m.Success||v==""||v.StartsWith("\\")||v.Contains("%")||v.Contains("~")||v.Contains("*")||v.Contains("?")||
       v.Contains(":")&&!Regex.IsMatch(v,@"^[A-Za-z]:\\[^:]*$"))
      throw new InvalidDataException("월드 설정의 DataDir 경로를 확인하세요. 서버 데이터는 그대로 유지했습니다.");
    string directory=SafeFiles.Full(Path.Combine(rep,v));
    string prefix=SafeFiles.Full(root).TrimEnd('\\')+"\\";
    if(!directory.StartsWith(prefix,SafeFiles.Ci)&&!ServerFiles.SamePath(directory,root))
      throw new InvalidDataException("DataDir이 선택한 서버 폴더 밖에 있습니다. 외부 데이터는 자동 변경하지 않습니다.");
    string part=directory.Length<prefix.Length?"":directory.Substring(prefix.Length);
    if(Regex.IsMatch(part,@"(?i)^(?:database|KO_Patch)(?:\\|$)")||Regex.IsMatch(part,@"(?i)(?:^|\\)dbc(?:\\|$)"))
      throw new InvalidDataException("DataDir은 언어 폴더나 백업이 아닌 서버 데이터의 상위 폴더여야 합니다.");
    SafeFiles.NoLinks(root,directory);
    if(!Directory.Exists(directory))throw new DirectoryNotFoundException("월드 설정의 DataDir 폴더를 찾지 못했습니다.");
    return directory;
  }
  internal static string Target(string root,string name){
    if(name!="AreaTable.dbc"&&name!="CreatureFamily.dbc")throw new InvalidDataException("지원하지 않는 서버 데이터입니다.");
    string dir=Path.Combine(Data(root),"dbc");
    string anchor=Path.Combine(dir,"Map.dbc");
    SafeFiles.NoLinks(root,anchor);
    if(!File.Exists(anchor)||new FileInfo(anchor).Length<20)throw new InvalidDataException("DataDir의 서버 dbc 폴더와 Map.dbc를 확인하세요. 언어별 폴더를 대신 사용하지 않습니다.");
    string path=Path.Combine(dir,name);SafeFiles.NoLinks(root,path);
    if(Directory.Exists(path))throw new InvalidDataException(name+" 위치에 같은 이름의 폴더가 있습니다.");
    return path;
  }
  internal static bool Match(string target,byte[] bytes){
    if(bytes==null||bytes.Length<20)throw new InvalidDataException("서버 패치 데이터가 누락되었습니다.");
    var fi=new FileInfo(target);
    return fi.Exists&&fi.Length==bytes.Length&&File.ReadAllBytes(target).SequenceEqual(bytes);
  }
  // Preflight both target locations before the first replacement. If a later
  // write fails, restore only files this transaction wrote and still owns.
  internal static void Install(string root,Snapshot backup,string[][] files,Func<string,byte[]> get){
    var changes=new List<Tuple<string,string,byte[],byte[]>>();
    foreach(var x in files){
      string dest=Target(root,x[0]);byte[] data=get(x[1]);
      if(Match(dest,data))continue;
      var info=new FileInfo(dest);
      if(info.Exists&&info.Length>64*1024*1024)throw new InvalidDataException(x[0]+" 크기가 예상 범위를 벗어나 보존했습니다.");
      byte[] before=info.Exists?File.ReadAllBytes(dest):null;
      changes.Add(Tuple.Create(x[0],dest,before,data));
    }
    int count=0;
    try{
      foreach(var change in changes){
        string dest=change.Item2;
        if(!ServerFiles.SamePath(dest,Target(root,change.Item1))||
           (change.Item3==null?File.Exists(dest):!File.Exists(dest)||!File.ReadAllBytes(dest).SequenceEqual(change.Item3)))
          throw new IOException("작업 중 서버 자료가 변경되었습니다. 다시 점검하세요.");
        backup.Replace(dest,change.Item4);count++;
        if(!Match(dest,change.Item4))throw new IOException(change.Item1+" 적용 후 파일 내용이 다릅니다.");
      }
    }catch(Exception error){
      bool complete=true;
      for(int i=count-1;i>=0;i--){
        var change=changes[i];string dest=change.Item2;
        try{
          SafeFiles.NoLinks(root,dest);
          if(!Match(dest,change.Item4)){complete=false;continue;}
          if(change.Item3==null)File.Delete(dest);
          else SafeFiles.Atomic(dest,change.Item3);
          if(change.Item3==null?File.Exists(dest):!File.ReadAllBytes(dest).SequenceEqual(change.Item3))complete=false;
        }catch{complete=false;}
      }
      throw new IOException("서버 DBC 적용 실패. "+(complete?"이번 DBC 변경을 남기지 않았습니다.":"원본 백업을 확인하세요. "+backup.Where)+"\n"+error.Message,error);
    }
  }
}
