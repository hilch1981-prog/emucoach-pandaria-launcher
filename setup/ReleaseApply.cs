using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Text.RegularExpressions;

partial class Core {
  internal readonly Dictionary<string,E81Bundle> Releases=new Dictionary<string,E81Bundle>();
  internal readonly List<string> Sources=new List<string>();
  internal bool CacheOnly,ReleaseOnly,RepairAddons;
  readonly HashSet<string> reapply=new HashSet<string>(),processed=new HashSet<string>();
  internal static E81Info Receipt(string root) {
    string p=E81Feed.Local(root,"ko.installed");
    if(!File.Exists(p))return null;
    if(new FileInfo(p).Length>2048)throw new InvalidDataException("한글 패치 설치 정보가 손상되었습니다.");
    return E81Info.Parse(E81Channel.For("ko"),File.ReadAllBytes(p));
  }
  internal void FetchReleases(){
    foreach(var c in E81Channel.All.Where(x=>x.Wanted(On))){
      Work.Check();
      E81Bundle b;
      bool pinned=Releases.TryGetValue(c.Id,out b);
      bool embedded=c.IsAddon&&EmbeddedChoice.Contains(c.Id);
      if(!pinned&&!embedded)b=E81Feed.Get(Root,c,Work,CacheOnly);
      // Only a direct install or a user-selected offline fallback can use the
      // newer built-in copy. Never substitute a pinned or automatic download.
      if(!pinned&&!ReleaseOnly&&b!=null&&(CacheOnly||b.Origin.StartsWith("연결 대기"))&&
          BotPair.Prefer(c,b.Info.Version,BundledVersion(c)))b=null;
      if(b!=null){
        if(b.Info.Channel!=c)throw new InvalidDataException("릴리즈 종류가 맞지 않습니다.");
        Releases[c.Id]=b;
        Sources.Add(c.Title+"   "+b.Info.Version+"   ·   "+b.Origin+(b.FixCount>0?"   ·   월드 DB 수정 "+b.FixCount+"건 포함":""));
      } else {
        if(ReleaseOnly&&!embedded)throw new IOException(c.Title+" 업데이트를 받지 못했습니다. 인터넷 연결을 확인하세요.");
        var version=c.Floor;
        if(c.IsAddon){
          var rel=c.Folder+"/"+c.Folder+".toc";
          version=E81Channel.ReadToc(E81Bundle.Utf.GetString(AddonFiles(c)[rel]));
          if(version==null)throw new InvalidDataException(c.Title+" 내장 버전을 확인할 수 없습니다.");
        }
        Sources.Add(c.Title+"   "+version+"   ·   오프라인 내장본");
      }
    }
    if(!On.Contains("ko"))return;
    E81Bundle target;
    var current=Receipt(Root);
    if(!Releases.TryGetValue("ko",out target)){
      if(current!=null&&current.Version>E81Channel.For("ko").Floor)
        throw new IOException("기존 한글 패치보다 낮은 버전을 적용할 수 없습니다. 인터넷 연결을 확인하세요.");
      return;
    }
    E81Feed.Compare(current,target.Info);
    if(current!=null&&current.Version==target.Info.Version)return;
    E81Bundle previous=null;
    if(current!=null)previous=E81Feed.Previous(Root,current,Work,false);
    foreach(var s in Steps.Where(x=>x.Part=="ko"&&x.Files!=null&&x.Files.Length>0&&x.Id!="my")){
      foreach(var file in s.Files){
        string id=file.Split(':')[1];
        byte[] original=previous==null?BuiltIn(id):previous.Files["sql/"+id+".sql"];
        if(!Same(original,Res(id)))reapply.Add(s.Id);
      }
    }
    if(reapply.Count>0){
      // Later localization layers may override earlier text. Restore their order when a base layer changes.
      bool after=false;
      foreach(var s in Steps.Where(x=>x.Part=="ko"&&x.Files!=null&&x.Id!="my")){
        after=after||reapply.Contains(s.Id);
        if(after&&(s.Id!="updates"||target.Migrations.Any()))reapply.Add(s.Id);
      }
      if(!MyEmpty())reapply.Add("my");
    }
    if(previous!=null)target.VerifyHistory(previous);
  }
  internal void RememberKo(){
    E81Bundle b;
    if(CheckOnly||!On.Contains("ko")||!Releases.TryGetValue("ko",out b)||skipped.Contains("ko"))return;
    if(!NeedsServer&&NeedsDb)return;
    if(!InspectionFinished)return;
    var old=Receipt(Root);
    E81Feed.Compare(old,b.Info);
    if(old==null||old.Version!=b.Info.Version) {
      SafeFiles.Atomic(E81Feed.Local(Root,"ko.installed"),b.Info.Signed);
      var saved=Receipt(Root);
      if(saved==null||saved.Version!=b.Info.Version||saved.Hash!=b.Info.Hash)
        throw new IOException("한글 패치 설치 기록을 다시 확인하지 못했습니다.");
      Tell("한글/디비오류 패치 "+b.Info.Version+" 설치 기록 저장");
    }
    ResolveKoHold(Root,b.Info.Hash);
  }
  internal static void ResolveKoHold(string root,string hash){
    // Only a verified receipt can resolve this hold. A marker for another
    // version must survive. A locked old marker cannot invalidate the receipt.
    try{
      string file=E81Feed.Local(root,"ko.deferred");
      if(File.Exists(file)&&new FileInfo(file).Length==64&&File.ReadAllText(file)==hash)File.Delete(file);
    }catch(IOException){}catch(UnauthorizedAccessException){}
  }
  byte[] Res(string key){
    E81Bundle b;
    if(Releases.TryGetValue("ko",out b)){
      string path=key=="family"?"dbc/CreatureFamily.dbc":key=="area"?"dbc/AreaTable.dbc":
        key=="authserver"||key=="worldserver"?"conf/"+key+".conf":"sql/"+key+".sql";
      byte[] value;
      if(b.Files.TryGetValue(path,out value))return value;
    }
    return BuiltIn(key);
  }
  const string Ledger="world.pandaria_ko_updates";
  List<string> MoreKo(bool force){
    var result=new List<string>();
    E81Bundle b;
    if(!Releases.TryGetValue("ko",out b)||!b.Migrations.Any())return result;
    var exist=Q("SELECT COUNT(*) FROM information_schema.tables WHERE table_schema='world' AND table_name='pandaria_ko_updates'");
    if(exist!="0"&&exist!="1")throw new IOException("번역 및 DB 수정 기록을 확인할 수 없습니다. "+Error);
    var rows=new Dictionary<string,string>();
    if(exist=="1") {
      string raw=Q("SELECT script_id,sha256 FROM "+Ledger);
      if(raw==null)throw new IOException("번역 및 DB 수정 기록 조회 실패 "+Error);
      foreach(string line in raw.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)) {
        var fields=line.Split('\t');
        if(fields.Length!=2||!Regex.IsMatch(fields[0],"^[0-9]{4}$")||!Regex.IsMatch(fields[1],"^[A-F0-9]{64}$"))throw new InvalidDataException("번역 및 DB 수정의 기록 형식이 맞지 않습니다.");
        rows.Add(fields[0],fields[1]);
      }
    }
    if(b.Migrations.Any(f=>Path.GetFileName(f)==WorldDataFix.ArchiveFile))
      CheckArchiveRecord(rows.ContainsKey("0002"),ArchivePresence());
    foreach(var item in b.Migrations) {
      string id=Path.GetFileName(item).Substring(0,4),hash;
      if(rows.TryGetValue(id,out hash)){
        if(hash!=E81Bundle.Digest(b.Files[item]))throw new InvalidDataException("번역 또는 DB 수정 "+id+"의 내용이 이전 기록과 달라졌습니다.");
        rows.Remove(id);
        // Rebuilding a base translation may require text overlays again, never replay DB fixes.
        if(!force||WorldDataFix.IsFix(item))continue;
      }else if(rows.Count>0)throw new InvalidDataException("기존 DB 적용 기록보다 앞선 번호를 추가할 수 없습니다. 파일 번호를 확인하세요.");
      result.Add(item);
    }
    if(rows.Count!=0)throw new InvalidDataException("이미 적용한 번역 또는 DB 수정 일부가 배포본에 없습니다.");
    return result;
  }
  // Retry metadata reads only. Never replay a migration or CREATE after an ambiguous failure.
  internal static void RequireFixEngine(string id,string table,Func<string> read,Action recheck){
    bool strict=table=="pandaria_ko_updates"||table==WorldDataFix.ArchiveTable;
    string engine=read();
    if(string.IsNullOrWhiteSpace(engine)){
      recheck();
      engine=read();
    }
    if(string.Equals(engine,"InnoDB",StringComparison.OrdinalIgnoreCase)||
       (!strict&&string.Equals(engine,"MyISAM",StringComparison.OrdinalIgnoreCase)))return;
    string reason=engine==null?"저장 형식 조회 실패":string.IsNullOrWhiteSpace(engine)?"테이블을 찾지 못했습니다":"지원하지 않는 저장 형식입니다";
    throw new IOException("DB 수정 "+id+" 중단 · "+reason+"\nworld."+table+
      (strict?" (InnoDB 필요)":" (InnoDB 또는 MyISAM 필요)")+
      "\n최신 런처로 서버 점검 후 한글/디비오류 패치를 다시 적용하세요. 반복되면 작업 기록을 확인하세요. 테이블을 직접 삭제하지 마세요.");
  }
  void ApplyWorldFix(string id,byte[] data){
    string sql=E81Bundle.Utf.GetString(data);
    var fix=WorldDataFix.Parse(sql);
    string original=fix.Archive?BeginObjectiveArchive(id):null;
    foreach(string table in fix.Tables.Concat(new[]{"pandaria_ko_updates"})){
      RequireFixEngine(id,table,()=>Q("SELECT ENGINE FROM information_schema.tables WHERE table_schema='world' AND table_name='"+table+"'"),
        ()=>{VerifySql();System.Threading.Thread.Sleep(250);VerifySql();});
    }
    // InnoDB commits the change and ledger together. A failed check puts
    // NULL into a NOT NULL column in strict mode. The batch exits before COMMIT.
    // MyISAM and earlier steps are covered by the offline whole-database restore.
    string hash="'"+E81Bundle.Digest(data)+"'";
    string verified=fix.Verification==null?hash:"IF(("+fix.Verification+")=1,"+hash+",NULL)";
    string batch="SET SESSION sql_mode='STRICT_ALL_TABLES,NO_BACKSLASH_ESCAPES';\nSTART TRANSACTION;\n"+sql+
      "\nINSERT INTO "+Ledger+" (script_id,sha256) VALUES ('"+id+"',"+verified+");\nCOMMIT;\n";
    if(Run("world",new MemoryStream(E81Bundle.Utf.GetBytes(batch),false))==null)
      throw new IOException("월드 DB 수정 "+id+" 실행 또는 검증 실패   ·   적용 중단   "+Error);
    if(fix.Archive)VerifyObjectiveArchive(original);
    if(Q("SELECT COUNT(*) FROM "+Ledger+" WHERE script_id='"+id+"' AND sha256="+hash)!="1")
      throw new IOException("월드 DB 수정 "+id+"의 저장 기록을 확인할 수 없습니다.");
  }
  void WriteMoreKo(){
    if(!HasFullBackup)throw new IOException("DB 전체 백업 후에만 번역과 DB 수정을 적용할 수 있습니다.");
    var files=MoreKo(reapply.Contains("updates"));
    if(files.Count==0)return;
    if(Q("CREATE TABLE IF NOT EXISTS "+Ledger+" (script_id CHAR(4) CHARACTER SET ascii PRIMARY KEY,sha256 CHAR(64) CHARACTER SET ascii NOT NULL,applied TIMESTAMP DEFAULT CURRENT_TIMESTAMP) ENGINE=InnoDB")==null)
      throw new IOException("번역 및 DB 수정 기록 준비 실패 "+Error);
    foreach(string f in files){
      var data=Releases["ko"].Files[f];
      string id=Path.GetFileName(f).Substring(0,4);
      if(WorldDataFix.IsFix(f)){
        Tell("월드 DB 오류 수정   ·   "+Path.GetFileName(f));
        ApplyWorldFix(id,data);
        Backup.Note("월드 DB 수정 완료   "+Path.GetFileName(f)+"   SHA-256 "+E81Bundle.Digest(data));
        continue;
      }
      Tell("추가 번역 적용   ·   "+Path.GetFileName(f));
      if(Run("world",new MemoryStream(data,false))==null || Q("INSERT IGNORE INTO "+Ledger+" (script_id,sha256) VALUES ('"+id+"','"+E81Bundle.Digest(data)+"')")==null)
        throw new IOException("추가 번역 "+id+" 적용 실패 "+Error);
    }
  }
  Dictionary<string,byte[]> AddonFiles(E81Channel c) {
    E81Bundle b;
    if(Releases.TryGetValue(c.Id,out b))return b.Files;
    return BundledFiles(c);
  }
  // The pre-channel 1.0 helper did not have a build tag. Only upgrade the exact
  // pair of files we shipped, never another core or someone's edited helper.
  internal static bool OwnAddon(E81Channel c,string toc,string file=null) {
    if(c.Id=="control"&&file!=null&&E81Channel.ReadToc(toc)==new Version(1,0,0)){
      string script=Path.ChangeExtension(file,".lua");
      return File.Exists(script)&&(File.GetAttributes(script)&FileAttributes.ReparsePoint)==0&&
        new FileInfo(script).Length==5871&&ServerFiles.Hash(file)=="008B9FABC8E18756A90A3740298B09F65F17A50EFD0A451F7FBFE14A0E4CABB4"&&
        ServerFiles.Hash(script)=="D4624B2B13973DB691845675929603C93C1CFA6F0796F91C4C4EFB099D87B104";
    }
    if(!Regex.IsMatch(toc.TrimStart('\uFEFF'),@"(?m)^## Interface:\s*50400\s*$"))return false;
    if(Regex.IsMatch(toc,@"(?m)^## X-EmuCoach:")&&!Regex.IsMatch(toc,@"(?m)^## X-EmuCoach: 8\.1\r?$"))return false;
    if(Regex.IsMatch(toc,@"(?m)^## X-Build:")&&!Regex.IsMatch(toc,@"(?m)^## X-Build: 18414\r?$"))return false;
    return Regex.IsMatch(toc,@"(?i)EmuCoach[ \t:]+8\.1\b");
  }
  internal int Addon(string which,bool write) {
    var c=E81Channel.For(which);
    string dir=Path.Combine(Client,@"Interface\AddOns");
    string rel=c.Folder+"/"+c.Folder+".toc";
    string toc=SafeFiles.Under(dir,rel);
    SafeFiles.NoLinks(Client,toc);
    var entries=AddonFiles(c);
    Version next=E81Channel.ReadToc(E81Bundle.Utf.GetString(entries[rel]));
    if(next==null)throw new InvalidDataException(c.Title+" 배포 버전을 확인하세요.");
    bool replace=!File.Exists(toc);
    if(!replace) {
      if(new FileInfo(toc).Length>65536)throw new IOException("애드온 설명 파일을 확인하세요.");
      string text=File.ReadAllText(toc,Encoding.UTF8);
      var cur=E81Channel.ReadToc(text);
      if(cur==null||!OwnAddon(c,text,toc))throw new Skip(c.Title+" 폴더에 호환 버전이 아닌 애드온이 있습니다. 별도 보관 후 설치하세요.");
      if(cur>next)throw new Skip(c.Title+" "+cur+" 유지  ·  설치된 버전이 더 높습니다.");
      replace=cur<next||RepairAddons;
    }
    var plans=new List<KeyValuePair<string,byte[]>>();
    foreach(var entry in entries.OrderBy(x=>x.Key==rel?1:0)){
      string target=SafeFiles.Under(dir,entry.Key);
      SafeFiles.NoLinks(Client,target);
      if(Directory.Exists(target)||target.Length>245)throw new IOException("애드온 대상 경로를 확인하세요. "+entry.Key);
      if(File.Exists(target)){
        if(!replace)continue;
        var size=new FileInfo(target).Length;
        if(size>48L*1024*1024)throw new IOException("기존 애드온 파일의 크기를 확인하세요.");
        if(size==entry.Value.Length&&ServerFiles.Hash(target)==E81Bundle.Digest(entry.Value))continue;
      }
      plans.Add(new KeyValuePair<string,byte[]>(target,entry.Value));
    }
    if(!write||plans.Count==0)return plans.Count;
    if(Language.Running(Client))throw new IOException("게임을 종료한 후 애드온을 다시 적용하세요.");
    SafeFiles.Space(Client,plans.Sum(p=>(long)p.Value.Length));
    var written=new List<KeyValuePair<string,byte[]>>();
    try{
      foreach(var plan in plans)Backup.Save(plan.Key);
      foreach(var plan in plans){
        SafeFiles.NoLinks(Client,plan.Key);
        if(Language.Running(Client))throw new IOException("게임이 시작되어 애드온 적용을 중단합니다.");
        SafeFiles.Atomic(plan.Key,plan.Value);
        written.Add(plan);
        if(ServerFiles.Hash(plan.Key)!=E81Bundle.Digest(plan.Value))throw new IOException("애드온 파일을 저장한 뒤 검증에 실패했습니다.");
      }
      Tell(c.Title+" "+next+"   ·   "+plans.Count+"개 파일 적용 및 검증");
      return plans.Count;
    }catch{
      foreach(var item in written.AsEnumerable().Reverse()){
        try{
          SafeFiles.NoLinks(Client,item.Key);
          string bak=SafeFiles.Under(Backup.Where,@"Client\"+item.Key.Substring(Client.Length+1));
          if(File.Exists(item.Key)&&ServerFiles.Hash(item.Key)==E81Bundle.Digest(item.Value)){
            if(File.Exists(bak))SafeFiles.Atomic(item.Key,File.ReadAllBytes(bak));
            else File.Delete(item.Key);
          }
        } catch(Exception e){Log("애드온 수동 복구 필요   "+e.Message);}
      }
      throw;
    }
  }
}
