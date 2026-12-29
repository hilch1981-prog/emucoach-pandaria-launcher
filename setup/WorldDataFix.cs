using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

// Shared with the publisher. Signed world-data fixes are intentionally a small SQL subset.
// A file may contain several DML statements and one optional scalar postcondition.
public sealed class WorldDataFix {
  // No DDL is accepted from a package. Only this reviewed migration can use the
  // local objective archive. A later edit requires a new reviewed migration.
  public const string ArchiveTable="pandaria_ko_objective_0002";
  public const string ArchiveFile="0002_dbfix_objective_locales.sql";
  const string ArchiveDigest="A6A88629561544B42FFC03F6B5BF281BC23C61E1091F10869BC8C7AA059C4B18";
  public bool Archive {get; private set;}
  // The 0002 file predates explicit version headers. It is immutable and its
  // exact content is checked below. New fixes may declare a higher floor.
  public static Version MinimumLauncher(string path,string sql){
    Version floor=Path.GetFileName(path)==ArchiveFile?new Version(3,4,5):null;
    bool seen=false;
    foreach(string source in sql.TrimStart('\uFEFF').Split('\n')){
      string line=source.Trim();
      if(!line.StartsWith("--",StringComparison.Ordinal))continue;
      string marker=line.Substring(2).TrimStart();
      if(!marker.StartsWith("requires-launcher",StringComparison.OrdinalIgnoreCase))continue;
      var match=Regex.Match(marker,@"^requires-launcher:\s*((?:0|[1-9][0-9]{0,4})(?:\.(?:0|[1-9][0-9]{0,4})){2})$",RegexOptions.IgnoreCase);
      Version value;
      if(seen||!match.Success||!Version.TryParse(match.Groups[1].Value,out value))
        throw Invalid("최소 런처 버전 표기를 확인하세요.");
      seen=true;
      if(floor==null||value>floor)floor=value;
    }
    return floor;
  }
  public static WorldDataFix ForFile(string path,string sql){
    var fix=Parse(sql);
    if(fix.Archive!=(Path.GetFileName(path)==ArchiveFile))throw Invalid("목표 번역 보관 파일의 이름과 내용을 확인하세요.");
    return fix;
  }
  public readonly List<string> Tables=new List<string>();
  public string Verification {get; private set;}
  public static bool IsFix(string path) {
    return Regex.IsMatch(Path.GetFileName(path),@"^[0-9]{4}[-_]dbfix(?:_|\.sql$)");
  }
  static InvalidDataException Invalid(string why){
    return new InvalidDataException("월드 DB 수정 파일을 확인하세요. "+why);
  }
  // Hide literals before checking statement boundaries. MySQL is run with NO_BACKSLASH_ESCAPES.
  static string Shape(string sql) {
    var buf=new StringBuilder(sql.Length);
    bool quoted=false;
    for(int i=0;i<sql.Length;i++){
      char ch=sql[i];
      if(ch=='\''){
        if(quoted&&i+1<sql.Length&&sql[i+1]=='\''){i++;continue;}
        quoted=!quoted;
        if(quoted)buf.Append(" ? ");
      }else if(!quoted)buf.Append(ch);
    }
    if(quoted)throw Invalid("문자열의 따옴표가 닫히지 않았습니다.");
    string t=Regex.Replace(buf.ToString(),@"\x60([A-Za-z_][A-Za-z_0-9]*)\x60",m=>m.Groups[1].Value);
    if(Regex.IsMatch(t,@"(?i)[\x60""\\#@\x00]|--|/\*|\*/|\b(?:use|grant|revoke|outfile|dumpfile|load_file|source|system|delimiter|procedure|function|call|prepare|execute|transaction|commit|rollback|autocommit|pandaria_ko_updates)\b"))
      throw Invalid("주석은 별도 줄에 두고 데이터 수정문만 사용하세요.");
    if(Regex.IsMatch(t,@"(?i)\b(?!world\b)[A-Za-z_][A-Za-z0-9_]*\s*\.\s*[A-Za-z_]"))
      throw Invalid("world 데이터만 수정할 수 있습니다.");
    return t;
  }
  public static WorldDataFix Parse(string sql) {
    var fix=new WorldDataFix();
    var data=new StringBuilder();
    foreach(string raw in sql.TrimStart('\uFEFF').Split('\n')){
      string line=raw.Trim();
      if(line.StartsWith("-- verify:",StringComparison.OrdinalIgnoreCase)){
        if(fix.Verification!=null)throw Invalid("검증문은 한 개만 넣으세요.");
        string check=line.Substring(10).Trim().TrimEnd(';').Trim();
        string shape=Shape(check);
        if(!Regex.IsMatch(shape,@"(?i)^SELECT\s+")||shape.Contains(";")||Regex.IsMatch(shape,@"(?i)\b(?:INTO|FOR\s+UPDATE)\b"))
          throw Invalid("검증문은 1을 반환하는 SELECT 한 문장이어야 합니다.");
        fix.Verification=check;
      }else if(line!="--"&&!line.StartsWith("-- ",StringComparison.Ordinal)&&!line.StartsWith("--\t",StringComparison.Ordinal)){
        if(!string.IsNullOrWhiteSpace(line))data.AppendLine(Shape(line));
      }
    }
    string batch=data.ToString().Trim();
    if(!batch.EndsWith(";",StringComparison.Ordinal))throw Invalid("각 수정문을 세미콜론으로 끝내세요.");
    foreach(string fragment in batch.Split(';')){
      string body=fragment.Trim();
      if(body.Length==0)continue;
      var m=Regex.Match(body,@"(?i)^(UPDATE|DELETE\s+FROM|INSERT\s+INTO|REPLACE\s+INTO)\s+(?:world\s*\.\s*)?([a-z_][a-z_0-9]{0,63})\b");
      if(!m.Success)throw Invalid("UPDATE, DELETE FROM, INSERT INTO, REPLACE INTO 문을 사용하세요.");
      string verb=m.Groups[1].Value.ToUpperInvariant();
      string rest=body.Substring(m.Length);
      if(verb=="UPDATE"&&!Regex.IsMatch(rest,@"(?i)^\s+SET\s+"))throw Invalid("한 번에 한 테이블을 수정하세요.");
      if((verb=="UPDATE"||verb.StartsWith("DELETE"))&&!Regex.IsMatch(rest,@"(?i)\bWHERE\s+"))
        throw Invalid("수정과 삭제에는 WHERE 조건이 필요합니다.");
      if((verb.StartsWith("INSERT")||verb.StartsWith("REPLACE"))&&!Regex.IsMatch(rest,@"(?i)\bVALUES\s*\("))
        throw Invalid("추가할 값은 VALUES 목록으로 지정하세요.");
      string name=m.Groups[2].Value;
      if(!fix.Tables.Contains(name))fix.Tables.Add(name);
    }
    if(fix.Tables.Count==0)throw Invalid("적용할 내용이 없습니다.");
    if(fix.Tables.Exists(t=>t.Equals(ArchiveTable,StringComparison.OrdinalIgnoreCase))){
      using(var sha=SHA256.Create()){
        string digest=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(sql))).Replace("-","");
        if(digest!=ArchiveDigest)throw Invalid("목표 번역 보관 테이블은 보호되어 있습니다.");
      }
      fix.Archive=true;
    }
    return fix;
  }
}
