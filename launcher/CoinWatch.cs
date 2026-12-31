using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed class CoinRequest {
  internal string Account,Character,Realm,Key;
  internal uint Guid;
  internal int Amount;
  long timestamp;
  static readonly DateTime Epoch=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc);
  internal bool Fresh(){
    long age=(long)(DateTime.UtcNow-Epoch).TotalSeconds-timestamp;
    return age>=0&&age<=30;
  }
  internal static CoinRequest Read(string file,string account,DateTime started){
    if(!AccountStore.Valid(account)||new FileInfo(file).Length>4194304)return null;
    foreach(string line in File.ReadLines(file,Encoding.UTF8)){
      if(!line.Contains("[\"coinRequest82\"]"))continue;
      var m=Regex.Match(line.Trim(),@"^\[""coinRequest82""\]\s*=\s*""([0-9]{10})\|([0-9]{1,15})\|([1-9][0-9]{0,5})\|([0-9A-Fa-f]{8})\|([\p{L}]{1,24})\|([^""\\|\p{C}]{1,64})"",?$");
      if(!m.Success)return null;
      var g=m.Groups;
      var r=new CoinRequest{Account=account.ToUpperInvariant(),Character=g[5].Value,Realm=g[6].Value,
        timestamp=long.Parse(g[1].Value),Amount=int.Parse(g[3].Value),Guid=Convert.ToUInt32(g[4].Value,16),
        Key=g[1].Value+"-"+g[2].Value};
      return r.Guid>0&&r.Fresh()&&Epoch.AddSeconds(r.timestamp+1)>=started.ToUniversalTime()?r:null;
    }
    return null;
  }
  static string Hex(string s){return BitConverter.ToString(Encoding.UTF8.GetBytes(s)).Replace("-","");}
  internal sealed class Quote {
    internal uint Id;
    internal int Balance,WorldPid;
  }
  // Only the local server supplies the account id, access scope and balance.
  internal Quote Check(string root,Quote approved,int gamePid){
    var rt=new ServerRuntime(root);rt.Poll();
    int realm;
    if(!Fresh()||!rt.Ready||!int.TryParse(rt.Get("RealmID"),out realm)||realm<1)
      throw new IOException("요청이 만료되었거나 로컬 서버를 확인할 수 없습니다.");
    // The 18414 client may display a cached realm alias. Verify both ends of the world socket.
    if((TcpOwners.GameContact(gamePid,rt.Auth.Pid,rt.Auth.Port,rt.World.Pid,rt.World.Port)&2)==0)
      throw new IOException("런처에서 실행한 게임의 로컬 월드 연결을 확인하세요.");
    string join=" auth.account a JOIN characters.characters c ON c.account=a.id JOIN auth.realmlist r ON r.id="+realm;
    string where=" WHERE a.online=1 AND c.online=1 AND c.guid="+Guid+" AND HEX(c.name)='"+Hex(Character)+
      "' AND HEX(UPPER(a.username))='"+Hex(Account)+"' AND r.gamebuild=18414"+
      " AND (SELECT gmlevel FROM auth.account_access WHERE id=a.id AND RealmID IN (-1,"+realm+") ORDER BY RealmID DESC LIMIT 1)>="+AccountStore.MiniBar;
    using(var db=new LocalDatabase(rt,false)){
      var rows=db.Query("SELECT a.id,COALESCE(a.dp,0) FROM"+join+where,1);
      if(rows.Count!=1)throw new IOException("이 서버에 접속 중인 GM 7등급 이상 계정과 캐릭터가 일치해야 합니다.");
      var cells=rows[0].Split('\t');
      var q=new Quote{Id=uint.Parse(cells[0]),Balance=int.Parse(cells[1]),WorldPid=rt.World.Pid};
      if(q.Balance<0||q.Balance>int.MaxValue-Amount)throw new IOException("충전 가능한 잔액 범위를 벗어났습니다.");
      if(approved==null)return q;
      db.Check();
      if(!Fresh()||q.WorldPid!=approved.WorldPid||!rt.World.Ready||rt.World.Pid!=q.WorldPid||q.Id!=approved.Id||q.Balance!=approved.Balance)
        throw new IOException("접속 상태 또는 잔액이 바뀌었습니다. 다시 요청하세요.");
      string update="UPDATE"+join+" SET a.dp=COALESCE(a.dp,0)+"+Amount+where+" AND a.id="+q.Id+" AND COALESCE(a.dp,0)="+q.Balance;
      if(db.One(update+"; SELECT ROW_COUNT()")!="1"||
         db.One("SELECT dp FROM auth.account WHERE id="+q.Id)!=(q.Balance+Amount).ToString())
        throw new IOException("충전 결과를 확인할 수 없습니다. 재요청 전에 잔액을 확인하세요.");
      q.Balance+=Amount;return q;
    }
  }
  // 18414 caches SavedVariables early. A load-on-demand file is read after the DB commit.
  const string Receipt="EC81CoinReceipt";
  internal static void Prepare(string client){
    string dir=Path.GetDirectoryName(client);
    string addons=Path.Combine(dir,@"Interface\AddOns");
    if(!File.Exists(Path.Combine(addons,@"GMminibar-LoA\GMminibar-LoA.toc")))return;
    string toc=Path.Combine(addons,Receipt,Receipt+".toc");
    SafeFiles.NoLinks(dir,toc);
    string result=Path.Combine(addons,Receipt,"Result.lua");
    SafeFiles.NoLinks(dir,result);
    string text="## Interface: 50400\r\n## Title: GM Mini Bar - Battle Coin Receipt\r\n## LoadOnDemand: 1\r\nResult.lua\r\n";
    if(File.Exists(toc)&&File.ReadAllText(toc)!=text)return;
    if(!File.Exists(toc))SafeFiles.Atomic(toc,Encoding.ASCII.GetBytes(text));
    SafeFiles.Atomic(result,Encoding.ASCII.GetBytes("EC81CoinResult = nil\r\n"));
  }
  internal void WriteReceipt(string dir,Quote result){
    string file=Path.Combine(dir,@"Interface\AddOns",Receipt,"Result.lua");
    SafeFiles.NoLinks(dir,file);
    // Only numeric fields from the validated request and the confirmed DB balance.
    string value=string.Format(System.Globalization.CultureInfo.InvariantCulture,
      "EC81CoinResult = \"{0}|{1}|{2}|{3}\"\r\n",Key,Guid,Amount,result.Balance);
    SafeFiles.Atomic(file,Encoding.ASCII.GetBytes(value));
  }
  internal bool Claim(string root){
    string dir=Path.Combine(root,@"KO_Patch\CoinRequests");
    string file=Path.Combine(dir,Account+"-"+Key+".done");
    SafeFiles.NoLinks(root,file);
    Directory.CreateDirectory(dir);
    try{using(File.Open(file,FileMode.CreateNew,FileAccess.Write,FileShare.None)){}}
    catch(IOException){if(File.Exists(file))return false;throw;}
    foreach(string old in Directory.EnumerateFiles(dir,"*.done")){
      if(Regex.IsMatch(Path.GetFileName(old),@"^[A-Z0-9]{1,16}-[0-9]{10}-[0-9]{1,15}\.done$")&&File.GetLastWriteTimeUtc(old)<DateTime.UtcNow.AddDays(-1))
        try{File.Delete(old);}catch(IOException){}
    }
    return true;
  }
}

sealed class CoinWatch:IDisposable {
  readonly Action<string,bool> report;
  readonly string root,folder;
  readonly DateTime started;
  readonly int pid;
  readonly Timer timer=new Timer{Interval=1500};
  readonly Dictionary<string,DateTime> seen=new Dictionary<string,DateTime>();
  bool disposed;
  internal CoinWatch(Action<string,bool> status,string server,string client,DateTime launch,int gamePid){
    report=status;root=server;folder=Path.GetDirectoryName(client);started=launch;pid=gamePid;
    timer.Tick+=Tick;timer.Start();
  }
  bool Running(){
    try{using(var p=Process.GetProcessById(pid))return !p.HasExited&&p.StartTime>=started.AddSeconds(-2);}
    catch(ArgumentException){return false;}
  }
  internal CoinRequest Scan(){
    string accounts=Path.Combine(folder,@"WTF\Account");
    if(!Directory.Exists(accounts))return null;
    SafeFiles.NoLinks(folder,accounts);
    foreach(string dir in Directory.EnumerateDirectories(accounts)){
      string account=Path.GetFileName(dir);
      if(!AccountStore.Valid(account))continue;
      string file=Path.Combine(dir,@"SavedVariables\GMminibar-LoA.lua");
      if(!File.Exists(file))continue;
      DateTime stamp=File.GetLastWriteTimeUtc(file),last;
      if(stamp<started.ToUniversalTime()||seen.TryGetValue(file,out last)&&stamp==last)continue;
      CoinRequest r;
      try{
        SafeFiles.NoLinks(folder,file);
        r=CoinRequest.Read(file,account,started);
      }catch(IOException){continue;}catch(UnauthorizedAccessException){continue;}
      seen[file]=stamp;
      if(r!=null&&r.Claim(root))return r;
    }
    return null;
  }
  async void Tick(object sender,EventArgs args){
    timer.Stop();
    bool processing=false;
    try{
      if(!Running()){Dispose();return;}
      var r=await Task.Run(()=>Scan());
      if(r==null||disposed)return;
      processing=true;
      var result=await Task.Run(()=>{
        var quote=r.Check(root,null,pid);
        var paid=r.Check(root,quote,pid);
        try{r.WriteReceipt(folder,paid);}
        catch(IOException){}catch(UnauthorizedAccessException){}
        return paid;
      });
      if(!disposed)report(r.Character+" 배틀코인 +"+r.Amount.ToString("N0")+" · 잔액 "+result.Balance.ToString("N0"),false);
    }catch(Exception e){
      if(!disposed&&processing)
        report(e is IOException&&!e.Message.Contains("\\")?e.Message:"배틀코인 처리 결과를 확인하세요.",true);
    }finally{if(!disposed)timer.Start();}
  }
  public void Dispose(){disposed=true;timer.Dispose();}
}
