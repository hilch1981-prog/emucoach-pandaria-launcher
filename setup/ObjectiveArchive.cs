using System;
using System.IO;

// Local to this server's world database. Never export descriptions with the patch.
partial class Core {
  const string ObjectiveStore="world."+WorldDataFix.ArchiveTable;

  // Compare every (objective, locale, exact bytes) before/after. UNION ALL keeps
  // duplicates visible. No text or per-row hashes are written to the log.
  string ObjectiveInventory(bool includeArchive){
    string result=Q("SELECT id,locale,IFNULL(SHA2(CAST(description AS BINARY),256),'null') FROM world.locales_quest_objective"+
      (includeArchive?" UNION ALL SELECT objective_id,language_id,SHA2(original_bytes,256) FROM "+ObjectiveStore:"")+
      " ORDER BY 1,2,3");
    if(result==null)throw new IOException("퀘스트 목표 번역의 보존 상태를 읽지 못했습니다.");
    return result;
  }
  // Check both halves before Cold() or earlier migrations run. A fresh
  // install has neither. Never recreate a missing archive from an empty set.
  internal static void CheckArchiveRecord(bool applied,string present){
    if(present!="0"&&present!="1")
      throw new IOException("DB 수정 0002의 보관 테이블을 조회하지 못했습니다. 서버 점검을 확인하세요.");
    if(applied!=(present=="1"))throw new IOException(
      "DB 수정 0002의 적용 기록과 번역 보관본이 일치하지 않습니다.\n"+
      (applied?"적용 기록만 있습니다.":"보관 테이블만 있습니다.")+
      " 테이블을 직접 삭제하거나 만들지 마세요. 백업 폴더의 복구 목록을 확인하세요.");
  }
  string ArchivePresence(){
    return Q("SELECT COUNT(*) FROM information_schema.tables WHERE table_schema='world' AND table_name='"+WorldDataFix.ArchiveTable+"'");
  }
  string BeginObjectiveArchive(string id){
    if(!InCommit||!HasFullBackup||id!="0002"||ServerFiles.Hash(Rt.World.PathName)!=ServerFiles.PatchedHash)
      throw new IOException("8.1 월드 실행 파일과 DB 전체 백업을 확인할 수 없어 목표 번역을 유지했습니다.");
    VerifySql();
    CheckArchiveRecord(false,ArchivePresence());
    string original=ObjectiveInventory(false);
    // Older clients require ALL target tables to exist and will fail closed if
    // asked to install this fix without first updating the launcher.
    if(Q("CREATE TABLE "+ObjectiveStore+" ("+
        "objective_id INT UNSIGNED NOT NULL,language_id TINYINT UNSIGNED NOT NULL,"+
        "content_sha256 CHAR(64) NOT NULL,quest_ref INT UNSIGNED NOT NULL,goal_index TINYINT NOT NULL,"+
        "goal_type TINYINT UNSIGNED NOT NULL,source_entry INT NOT NULL,needed_count INT NOT NULL,"+
        "goal_flags INT UNSIGNED NOT NULL,goal_sha256 CHAR(64) NOT NULL,reason VARCHAR(12) NOT NULL,"+
        "original_bytes MEDIUMBLOB NULL,PRIMARY KEY(objective_id,language_id,content_sha256)"+
        ") ENGINE=InnoDB DEFAULT CHARSET=ascii COLLATE=ascii_bin")==null)
      throw new IOException("이 PC에 퀘스트 목표 번역 보관본을 준비하지 못했습니다.");
    return original;
  }
  void VerifyObjectiveArchive(string original){
    VerifySql();
    int count;
    if(!int.TryParse(Q("SELECT COUNT(*) FROM "+ObjectiveStore),out count)||count<0||count>680||
        !string.Equals(original,ObjectiveInventory(true),StringComparison.Ordinal))
      throw new IOException("퀘스트 목표 번역의 원문과 보관본이 일치하지 않습니다.");
    string note="사용하지 않는 퀘스트 목표 번역 "+count+"건 보관  ·  전체 원문 대조 완료";
    Backup.Note(note+"  "+ObjectiveStore);
    Tell(note);
  }
}
