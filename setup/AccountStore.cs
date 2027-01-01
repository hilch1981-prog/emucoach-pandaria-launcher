using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;

sealed class AccountInfo {
  internal string Name;
  internal uint Id;
  internal int Realm,Global=-1,Scope=-1,Worlds;
  internal bool Online;
  internal bool Exists {get{return Id>0;}}
  internal int Level {get{return Math.Max(0,Scope>=0?Scope:Global);}}
  internal bool SameAs(AccountInfo prior){
    return prior!=null&&Name==prior.Name&&Id==prior.Id&&Realm==prior.Realm&&Worlds==prior.Worlds&&Global==prior.Global&&Scope==prior.Scope;
  }
}

// 8.1 / build 18414. The standard Mini Bar buttons include levelup and unlearn (security 7).
// Never reset a password during a role change, nor promote a name that appeared while the dialog was open.
static class AccountStore {
  internal const int MiniBar=7;
  internal static bool Valid(string s){return s!=null&&Regex.IsMatch(s,@"\A[A-Za-z0-9]{1,16}\z");}
  static string Canonical(string s){
    if(!Valid(s))throw new ArgumentException("계정 이름은 영문과 숫자로 1~16자까지 입력해 주세요.");
    return s.ToUpperInvariant();
  }
  static string LoginHash(string name,string password){
    // This is the existing EmuCoach login protocol. No raw password is sent to the SQL client.
    if(!Valid(password))throw new ArgumentException("비밀번호는 영문과 숫자로 1~16자까지 입력해 주세요.");
    var bytes=Encoding.ASCII.GetBytes(name+":"+password.ToUpperInvariant());
    try{using(var algorithm=SHA1.Create())return BitConverter.ToString(algorithm.ComputeHash(bytes)).Replace("-","");}
    finally{Array.Clear(bytes,0,bytes.Length);}
  }
  static AccountInfo Read(ServerRuntime rt,LocalDatabase db,string name,bool writing){
    int realm;
    if(!int.TryParse(rt.Get("RealmID"),out realm)||realm<1)throw new IOException("월드의 RealmID 설정을 확인해 주세요.");
    string locked=writing?" FOR UPDATE":"";
    var realms=db.Query("SELECT id FROM auth.realmlist ORDER BY id"+locked,1024);
    if(!realms.Contains(realm.ToString())||db.One("SELECT gamebuild FROM auth.realmlist WHERE id="+realm+locked)!="18414")
      throw new IOException("이 서버의 판다리아 18414 월드를 확인할 수 없습니다.");
    var info=new AccountInfo{Name=name,Realm=realm,Worlds=realms.Count};
    var rows=db.Query("SELECT id,online,HEX(UPPER(username)) FROM auth.account WHERE username='"+name+"'"+locked,1);
    if(rows.Count==0)return info;
    var cells=rows[0].Split('\t');
    if(cells.Length!=3||!uint.TryParse(cells[0],out info.Id)||info.Id==0||
      !string.Equals(cells[2],BitConverter.ToString(Encoding.ASCII.GetBytes(name)).Replace("-",""),StringComparison.Ordinal))
      throw new IOException("기존 계정 이름이 표준 형식과 다릅니다. 권한 변경을 중단했습니다.");
    info.Online=cells[1]!="0";
    foreach(var entry in db.Query("SELECT RealmID,gmlevel FROM auth.account_access WHERE id="+info.Id+
      " AND RealmID IN (-1,"+realm+") ORDER BY RealmID"+locked,2)){
      var pair=entry.Split('\t');
      if(pair[0]=="-1")info.Global=int.Parse(pair[1]);else info.Scope=int.Parse(pair[1]);
    }
    return info;
  }
  internal static AccountInfo Lookup(string root,string input){
    string name=Canonical(input);
    var rt=new ServerRuntime(root);
    using(var db=new LocalDatabase(rt,false)){
      db.Exec("START TRANSACTION READ ONLY");
      var info=Read(rt,db,name,false);
      db.Exec("ROLLBACK");
      return info;
    }
  }
  internal static string Diagnose(string root,AccountInfo expected,string file){
    string name=Canonical(expected.Name);
    var rt=new ServerRuntime(root);
    string state;
    using(var db=new LocalDatabase(rt,false)){
      db.Exec("START TRANSACTION READ ONLY");
      var current=Read(rt,db,name,false);
      if(!current.Exists||current.Id!=expected.Id||current.Realm!=expected.Realm)
        return "계정 또는 월드가 바뀌었습니다. 이름을 다시 입력해 확인하세요.";
      string seen=db.One("SELECT CASE WHEN CAST(last_login AS CHAR)='0000-00-00 00:00:00' THEN 0 WHEN last_login IS NULL THEN 2 ELSE 1 END FROM auth.account WHERE id="+current.Id);
      string linked=db.One("SELECT COUNT(*) FROM auth.realmcharacters WHERE acctid="+current.Id+" AND realmid="+current.Realm);
      state="이 서버에 계정이 등록돼 있습니다.  ·  "+(linked=="1"?"월드 등록 확인":"월드 등록 점검 필요")+
        "\n마지막 로그인 기록  ·  "+(seen=="1"?"있음":seen=="0"?"없음":"확인 불가")+
        "\n비밀번호는 검사하지 않습니다. 게임 로그인 결과는 접속 기록에서 확인하세요.";
      db.Exec("ROLLBACK");db.Check();
    }
    if(!rt.Auth.Ready)return state+"\n로그인 서버가 준비되지 않았습니다. 서버를 켜고 다시 확인하세요.";
    if(string.IsNullOrEmpty(file)||!File.Exists(file))return state+"\n간편 설치에서 사용할 게임 폴더를 선택하세요.";
    try{
      int port=rt.Auth.Port;
      var route=GameConnection.Read(file);
      var trace=LoginTrace.Read(file,DateTime.Now,rt.Auth.Since,port);
      return state+"\n\n선택한 게임의 최근 접속 기록  ·  입력한 계정과 다를 수 있습니다.\n"+
        "선택 파일  ·  "+GameBinary.Summary(file)+"\n실행 확인  ·  "+Language.RunningSummary(file)+"\n"+
        route.RouteReport(port,true)+GameConnection.AuxiliaryReport(file,port,true)+"\n"+trace.Report()+"\n\n"+
        (route.Local(port)?trace.Advice():
          "접속 설정이 이 서버와 일치하지 않습니다. 게임을 닫고 간편 설치에서 게임 폴더와 ‘내 서버로 연결’을 확인하세요.");
    }catch(Exception){return state+"\n게임 설정을 확인할 수 없습니다. 간편 설치에서 게임 폴더를 확인하세요.";}
  }
  internal static AccountInfo Save(string root,AccountInfo prior,string password,bool gm){
    return Change(root,prior,password,gm,false);
  }
  internal static AccountInfo Limit(string root,AccountInfo prior){
    return Change(root,prior,null,true,true);
  }
  static AccountInfo Change(string root,AccountInfo prior,string password,bool gm,bool limit){
    if(prior==null)throw new ArgumentException("계정 이름을 다시 확인하세요.");
    string name=Canonical(prior.Name);
    if(prior.Exists&&!string.IsNullOrEmpty(password))throw new IOException("권한 변경에는 비밀번호가 필요하지 않습니다.");
    string hash=prior.Exists?null:LoginHash(name,password);
    var rt=new ServerRuntime(root);
    using(var db=new LocalDatabase(rt,false)){
      db.RequireTables("auth","account","account_access","realmcharacters","realmlist");
      // The 8.1 schema uses a zero timestamp for never logged in. Limit
      // compatibility to this non-pooled creation session and that exact default.
      if(!prior.Exists&&db.One("SELECT COUNT(*) FROM information_schema.columns WHERE TABLE_SCHEMA='auth' AND TABLE_NAME='account' AND COLUMN_NAME='last_login' AND COLUMN_DEFAULT='0000-00-00 00:00:00' AND FIND_IN_SET('NO_ZERO_DATE',@@SESSION.sql_mode)>0")=="1")
        db.Exec("SET SESSION sql_mode=TRIM(BOTH ',' FROM REPLACE(CONCAT(',',@@SESSION.sql_mode,','),',NO_ZERO_DATE,',','))");
      db.Exec("SET TRANSACTION ISOLATION LEVEL SERIALIZABLE; START TRANSACTION");
      var current=Read(rt,db,name,true);
      if(!current.SameAs(prior))throw new IOException("이름이나 GM 권한이 바뀌었습니다. 계정을 다시 확인해 주세요.");
      uint id=current.Id;
      if(!current.Exists){
        db.Exec("INSERT INTO auth.account (username,sha_pass_hash,email,joindate,expansion) VALUES ('"+name+"','"+hash+"','',NOW(),4)");
        if(!uint.TryParse(db.One("SELECT LAST_INSERT_ID()"),out id)||id==0)throw new IOException("새 계정 번호를 확인할 수 없습니다.");
        if(db.One("SELECT COUNT(*) FROM auth.account_access WHERE id="+id+" FOR UPDATE")!="0")
          throw new IOException("이 계정 번호에 남은 권한이 있어 생성을 중단했습니다.");
        if(db.One("INSERT INTO auth.realmcharacters (realmid,acctid,numchars) SELECT id,"+id+",0 FROM auth.realmlist; SELECT ROW_COUNT()")!=current.Worlds.ToString())
          throw new IOException("캐릭터 목록을 준비하지 못했습니다.");
      }
      int realm=current.Realm;
      if(gm&&(limit||current.Level<MiniBar)){
        string problem=MiniBarView.SchemaProblem(rt,db,realm,current.Id);
        if(problem!=null)throw new IOException(problem);
      }
      if(limit){
        if(!current.Exists||current.Online||current.Level<=MiniBar||current.Worlds!=1||
           (current.Scope>=0&&current.Global>=0)||current.Level>9)
          throw new IOException("로그아웃한 단일 월드의 8·9등급 계정만 전환할 수 있습니다. 중복 권한은 보존합니다.");
        if(db.Query("SELECT a.id FROM auth.account_access a JOIN auth.account b ON b.id=a.id WHERE a.id<>"+id+
          " AND a.RealmID IN (-1,"+realm+") AND a.gmlevel=9 AND NOT EXISTS(SELECT 1 FROM auth.account_access s WHERE s.id=a.id AND s.RealmID="+realm+" AND s.gmlevel<9) LIMIT 1 FOR UPDATE",1).Count==0)
          throw new IOException("다른 9등급 관리자 계정이 없어 기존 권한을 유지했습니다.");
        MiniBarView.ArchiveRole(root,current);
        if(db.One("UPDATE auth.account_access SET RealmID="+realm+",gmlevel="+MiniBar+" WHERE id="+id+" AND RealmID="+(current.Scope<0?-1:realm)+
          " AND gmlevel="+current.Level+"; SELECT ROW_COUNT()")!="1")throw new IOException("기존 등급이 바뀌어 전환을 취소했습니다.");
      }else if(gm&&current.Level<MiniBar){
        // Grant only on the selected realm. Do not lower an existing higher level.
        db.Exec("INSERT INTO auth.account_access (id,gmlevel,RealmID) VALUES ("+id+","+MiniBar+","+realm+
          ") ON DUPLICATE KEY UPDATE gmlevel=GREATEST(gmlevel,"+MiniBar+")");
      }else if(!gm&&current.Exists&&(current.Scope>0||current.Global>0)){
        if(current.Worlds>1&&current.Global>0)
          throw new IOException("여러 월드에 공통으로 적용된 GM 권한입니다. 다른 월드의 권한을 보호하기 위해 변경을 멈췄습니다.");
        db.Exec("DELETE FROM auth.account_access WHERE id="+id+" AND RealmID IN (-1,"+realm+")");
      }
      var result=Read(rt,db,name,true);
      if(result.Id!=id||result.Level!=(limit?MiniBar:gm?Math.Max(MiniBar,current.Level):0)||limit&&(result.Scope!=MiniBar||result.Global>=0))throw new IOException("권한을 확인하지 못해 변경을 취소했습니다.");
      if(!prior.Exists&&db.One("SELECT COUNT(*) FROM auth.account a JOIN auth.realmcharacters r ON r.acctid=a.id WHERE a.id="+id+
        " AND BINARY a.username='"+name+"' AND a.sha_pass_hash='"+hash+"' AND r.realmid="+realm)!="1")
        throw new IOException("로그인 계정과 월드 연결을 확인하지 못해 생성을 취소했습니다.");
      db.Commit();
      return result;
    }
  }
}
