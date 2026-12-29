using System;
using System.IO;

// Validate the actual signed SQL before downloading or expanding a large server.
// Pin that exact bundle for this installation. The next release check can then
// handle any publication that happened during extraction as a separate update.
sealed class InstallPatch {
  readonly E81Bundle bundle;
  readonly byte[] zip;
  internal const long ExtraStorage=2L*(40*1024*1024+2048);
  InstallPatch(E81Bundle value,byte[] bytes){bundle=value;zip=bytes;}
  internal static InstallPatch Prepare(string parent,WorkReport w){
    w.Check();
    string cache=ArchiveSource.Cache(parent);
    SafeFiles.NoLinks(parent,cache);
    w.Send("런처 "+LauncherUpdate.Current+"  ·  한글 패치와 DB 수정 호환성 확인",-1);
    var ko=E81Channel.For("ko");
    lock(ko){
      var pack=E81Feed.Get(cache,ko,w);
      w.Check();
      if(pack==null){
        w.Send("최신 패치 확인 불가  ·  내장 한글 패치 "+ko.Floor+" 사용, 연결 후 재확인",-1);
        return new InstallPatch(null,null);
      }
      byte[] pinned=E81Feed.VerifiedPackage(cache,pack.Info);
      w.Check();
      w.Send("한글 패치 "+pack.Info.Version+"  ·  DB 수정 "+pack.FixCount+"건 호환 확인  ·  "+pack.Origin,-1);
      return new InstallPatch(pack,pinned);
    }
  }
  internal void Stage(Core task){
    if(string.IsNullOrEmpty(task.PublishRoot)||ServerFiles.SamePath(task.PublishRoot,task.Root))
      throw new InvalidOperationException("새 서버의 임시 설치 위치를 확인하세요.");
    task.CacheOnly=true;
    task.Work.Check();
    if(bundle==null)return;
    var info=bundle.Info;
    E81Feed.Compare(E81Feed.Known(task.Root,info.Channel),info);
    string file=E81Feed.Local(task.Root,info.Name);
    SafeFiles.Atomic(file,zip);
    if(ServerFiles.Hash(file)!=info.Hash)throw new IOException("한글 패치 저장 결과가 달라 설치를 중단했습니다.");
    SafeFiles.Atomic(E81Feed.Local(task.Root,"ko.update"),info.Signed);
    task.Releases.Add("ko",bundle);
    task.ReleaseOnly=true;
    task.Work.Check();
  }
}
