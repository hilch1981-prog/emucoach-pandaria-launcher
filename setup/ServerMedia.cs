using System;
using System.IO;

// One selection model for first launch, the installation hub and the source picker.
// A folder of archives is not a running server. Opening this dialog never installs it.
sealed class ServerMedia {
  internal string Server,World;
  internal static bool IsWorld(string file){
    if(string.IsNullOrEmpty(file)||!File.Exists(file))return false;
    if(file.EndsWith(".7z",SafeFiles.Ci))return Package.World.Size(file);
    if(!Path.GetFileName(file).Equals(ServerFiles.World,SafeFiles.Ci))return false;
    long size=new FileInfo(file).Length;
    return size==38254080||size==38255104;
  }
  internal static ServerMedia Folder(string folder,bool preferExisting){
    if(!Directory.Exists(folder) || (preferExisting&&Discovery.Normalize(folder)!=null))return null;
    var media=new ServerMedia {
      Server=Discovery.ArchiveIn(Package.Server,folder),
      World=Discovery.ArchiveIn(Package.World,folder)
    };
    foreach(var p in new[]{Package.Server,Package.World}){
      if((p==Package.Server?media.Server:media.World)!=null)continue;
      var path=Path.Combine(folder,p.Name);
      if(File.Exists(path))throw new InvalidDataException(p.Name+" 크기가 다릅니다. 다운로드를 마친 8.1 원본을 선택하세요.");
      if(File.Exists(path+".crdownload")||File.Exists(path+".part")||File.Exists(path+".download"))
        throw new InvalidDataException(p.Name+" 다운로드가 끝나지 않았습니다. 완료 후 같은 폴더를 선택하세요.");
    }
    if(media.Server!=null||media.World!=null)return media;
    return null;
  }
  internal static ServerMedia Files(string[] files,bool allowWorldOnly){
    var selected=Selected(files,allowWorldOnly);
    if(selected!=null)selected.Pair();
    return selected;
  }
  // File pickers remember explicit choices separately from inferred neighbours.
  internal static ServerMedia Selected(string[] files,bool allowWorldOnly){
    if(files==null||files.Length==0)return null;
    if(files.Length==1&&Directory.Exists(files[0]))return Folder(files[0],true);
    var chosen=new ServerMedia();
    foreach(string file in files){
      if(string.IsNullOrWhiteSpace(file))continue;
      if(file.EndsWith(".7z",SafeFiles.Ci)&&Package.Server.Size(file)){
        if(chosen.Server!=null&&!ServerFiles.SamePath(chosen.Server,file))throw new InvalidDataException("서버 원본은 한 개만 선택하세요.");
        chosen.Server=file;
      }else if(IsWorld(file)){
        if(chosen.World!=null&&!ServerFiles.SamePath(chosen.World,file))throw new InvalidDataException("월드 원본은 한 개만 선택하세요.");
        chosen.World=file;
      }
      else if(Path.GetFileName(file).Equals(ServerFiles.World,SafeFiles.Ci))
        throw new InvalidDataException("월드 실행 파일의 크기가 다릅니다. 8.1용 worldserver_patched.7z를 선택하세요.");
      else if(file.EndsWith(".7z",SafeFiles.Ci)&&File.Exists(file))
        throw new InvalidDataException("8.1 원본의 크기와 다릅니다. 다운로드가 끝난 MOPPREMIUM.7z와 worldserver_patched.7z를 선택하세요.");
    }
    if(chosen.Server==null&&chosen.World==null)return null;
    if(chosen.Server==null&&!allowWorldOnly)return null; // A world-only drop on an installed server repairs that server.
    return chosen;
  }
  internal void Pair(){
    if(Server!=null&&World==null)World=Discovery.ArchiveIn(Package.World,Path.GetDirectoryName(Server));
    if(Server==null&&World!=null)Server=Discovery.ArchiveIn(Package.Server,Path.GetDirectoryName(World));
  }
  internal static string Guidance(string server,string world){
    if(server!=null&&world!=null)return "두 파일을 찾았습니다. ‘설치 시작’을 누르면 원본을 검사하고 압축을 풉니다.";
    if(server!=null)return "worldserver_patched.7z만 자동으로 받습니다. 이미 받았다면 월드 파일을 선택하세요.";
    if(world!=null)return "MOPPREMIUM.7z만 자동으로 받습니다. 이미 받았다면 서버 파일을 선택하세요.";
    return "‘설치 시작’으로 자동 설치합니다. 7z 두 개가 있다면 ‘받은 폴더 선택’을 누르세요.";
  }
}
