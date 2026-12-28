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
  internal static AccountInfo Save(string root,AccountInfo prior,string password,bool gm){
    if(prior==null)throw new ArgumentException("계정 이름을 다시 확인하세요.");
    string name=Canonical(prior.Name);
    if(prior.Exists&&!string.IsNullOrEmpty(password))throw new IOException("권한 변경에는 비밀번호가 필요하지 않습니다.");
    string hash=prior.Exists?null:LoginHash(name,password);
    var rt=new ServerRuntime(root);
    using(var db=new LocalDatabase(rt,false)){
      db.RequireTables("auth","account","account_access","realmcharacters","realmlist");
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
      if(gm&&current.Level<MiniBar){
        // Grant only on the selected realm. Do not lower an existing higher level.
        db.Exec("INSERT INTO auth.account_access (id,gmlevel,RealmID) VALUES ("+id+","+MiniBar+","+realm+
          ") ON DUPLICATE KEY UPDATE gmlevel=GREATEST(gmlevel,"+MiniBar+")");
      }else if(!gm&&current.Exists&&(current.Scope>0||current.Global>0)){
        if(current.Worlds>1&&current.Global>0)
          throw new IOException("여러 월드에 공통으로 적용된 GM 권한입니다. 다른 월드의 권한을 보호하기 위해 변경을 멈췄습니다.");
        db.Exec("DELETE FROM auth.account_access WHERE id="+id+" AND RealmID IN (-1,"+realm+")");
      }
      var result=Read(rt,db,name,true);
      if(result.Id!=id||result.Level!=(gm?Math.Max(MiniBar,current.Level):0))throw new IOException("권한을 확인하지 못해 변경을 취소했습니다.");
      db.Commit();
      return result;
    }
  }
}
