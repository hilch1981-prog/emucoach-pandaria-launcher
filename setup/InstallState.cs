using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

// A selection switch is an instruction, never proof of installation.
enum Present { Checking, Yes, No, Failed }

sealed class InstallState {
  internal Present Server,Game,Korean;
  internal bool Ai,EnabledAI,FreshAI,RepairWorld;
  internal string Detail="";
  internal Present Model;
  internal string ModelName;
  internal static string Text(Present state){
    return state==Present.Yes?"✓  설치됨":state==Present.No?"×  미설치":state==Present.Failed?"확인 실패":"확인 중…";
  }
  internal static System.Drawing.Color Ink(Present state){
    return state==Present.Yes?Ui.Teal:state==Present.No?Ui.Red:state==Present.Failed?Ui.Gold:Ui.Quiet;
  }
  static bool DataFile(string file,long min=1){
    try{
      var f=new FileInfo(file);
      if((File.GetAttributes(file)&FileAttributes.Directory)!=0)return false;
      return f.Length>=min;
    }catch(FileNotFoundException){return false;}catch(DirectoryNotFoundException){return false;}
  }
  internal static Present CheckGame(string game){return CheckGameFiles(game,true);}
  // A missing language directory can be repaired from the 18414 list.
  // It must not count as an already installed, ready game.
  internal static Present CheckGameFiles(string game,bool requireLocale){
    try{
      if(string.IsNullOrWhiteSpace(game)||!DataFile(game))return Present.No;
      if(!Discovery.ValidExe(game))return Present.Failed;
      string dir=Path.Combine(Path.GetDirectoryName(game),"Data");
      foreach(var file in new[]{"base-Win.MPQ","expansion4.MPQ","world.MPQ","interface.MPQ"})
        if(!DataFile(Path.Combine(dir,file),1048576))return Present.No;
      if(!requireLocale)return Present.Yes;
      foreach(string locale in new[]{"koKR","enUS","enGB","deDE","frFR","esES","esMX","ruRU","zhCN","zhTW","ptBR","itIT"})
        if(DataFile(Path.Combine(dir,locale,"locale-"+locale+".MPQ"),1048576))return Present.Yes;
      return Present.No;
    }catch{return Present.Failed;}
  }
  static bool HasTable(string root,string name){
    var baseName=Path.Combine(root,@"Database\_Server\mysql\data",name);
    return DataFile(baseName+".ibd")||DataFile(baseName+".MYD")&&DataFile(baseName+".MYI");
  }
  internal static Present CheckServer(string root){return CheckServer(root,null);}
  static Present CheckServer(string root,InstallState state){
    try{
      if(string.IsNullOrWhiteSpace(root))return Present.No;
      string rep=Path.Combine(root,"Repack");
      foreach(var file in new[]{@"Repack\authserver.exe",@"Repack\worldserver.conf",@"Repack\authserver.conf",
        @"Database\_Server\mysql\bin\mysqld.exe",@"Database\_Server\mysql\bin\mysql.exe",@"Database\_Server\mysql\bin\mysqladmin.exe"})
        if(!DataFile(Path.Combine(root,file)))return Present.No;
      if(!Discovery.IsServer(root)||
         !HasTable(root,@"auth\account")||!HasTable(root,@"characters\characters")||
         !HasTable(root,@"world\creature"))return Present.No;
      bool missing=!DataFile(Path.Combine(rep,ServerFiles.World));
      ServerFiles.RequireBase(root,missing);
      var rt=new ServerRuntime(root);
      if(rt.Problem!=null)return Present.Failed;
      if(missing||rt.WorldProblem!=null){
        if(state!=null)state.RepairWorld=missing&&!File.Exists(rt.World.PathName)||
          !missing&&ServerFiles.Hash(rt.World.PathName)==ServerFiles.BeforeShutdownFix;
        return missing?Present.No:Present.Failed;
      }
      return Present.Yes;
    }catch{return Present.Failed;}
  }
  internal static Present CheckKorean(string root,WorkReport w){return CheckKorean(root,w,null);}
  static Present CheckKorean(string root,WorkReport w,InstallState state){
    try{
      if(!Discovery.IsServer(root))return Present.No;
      try{ServerDbc.Target(root,"AreaTable.dbc");}
      catch(InvalidDataException ex){if(state!=null)state.Detail=ex.Message;return Present.Failed;}
      catch(IOException){if(state!=null)state.Detail="DataDir과 서버 dbc 폴더를 확인하세요.";return Present.Failed;}
      var receipt=Core.Receipt(root);
      if(receipt==null&&!Core.LegacyKo(root))return Present.No;
      var settings=ServerFiles.Settings(Path.Combine(root,@"Repack\worldserver.conf"));
      if(ServerFiles.Value(settings,"DBC.Locale","")!="1"||!HasTable(root,@"world\locales_quest"))return Present.No;
      var check=new Core(w){Root=root,CacheOnly=true,CheckOnly=true};
      if(receipt!=null&&File.Exists(E81Feed.Local(root,receipt.Name)))
        check.Releases["ko"]=E81Feed.Cached(root,receipt,w);
      else if(receipt!=null&&receipt.Version>E81Channel.For("ko").Floor)return Present.Failed;
      if(!check.Done(Core.Steps.Single(s=>s.Id=="dbc")))return Present.No;
      return check.AppliedDatabase()?Present.Yes:Present.No;
    }catch(OperationCanceledException){throw;}
    catch{return Present.Failed;}
  }
  internal static InstallState Review(string root,string game,WorkReport w){
    return InspectLocal(root,game,w,false);
  }
  internal static InstallState InspectLocal(string root,string game,WorkReport w,bool preview){
    var v=new InstallState();
    w.Check();v.Server=CheckServer(root,v);w.Check();v.Game=CheckGame(game);w.Check();
    // Both checks are read-only. The large signed translation package and the
    // local model do not depend on one another, so wait for them together.
    var patch=Task.Run(()=>CheckKorean(root,w,v));
    try{
      v.Model=Present.Failed;
      if(root!=null&&Discovery.IsServer(root)){
        try{
          var conf=ServerFiles.Settings(Path.Combine(root,@"Repack\worldserver.conf"));
          string flag=ServerFiles.Value(conf,Kanana.Flag,"");
          v.EnabledAI=flag=="1";
          v.ModelName=ServerFiles.Value(conf,"PlayerBots.AI.Model","");
          if(flag=="0"){
            v.FreshAI=WorldOptions.IsStock("worldserver",WorldOptions.Read(Path.Combine(root,@"Repack\worldserver.conf")))&&Core.Receipt(root)==null;
            v.Model=Present.No;
          }
          if(v.EnabledAI){
            string target=Kanana.Target(root);
            SafeFiles.NoLinks(root,target);
            bool chat=ServerFiles.Value(conf,"PlayerBots.Chat.Enable","")=="1"&&ServerFiles.Value(conf,"PlayerBots.Chat.WhisperResponse","")=="1";
            v.Ai=v.ModelName.Equals(Core.Model,SafeFiles.Ci)&&DataFile(target)&&Kanana.Check(target,w,preview);
            v.Model=!chat?Present.Failed:v.Ai?Present.Yes:Present.No;
          }
        }catch(OperationCanceledException){throw;}catch{v.Model=Present.Failed;}
      }
    }finally{v.Korean=patch.GetAwaiter().GetResult();}
    w.Check();
    return v;
  }
  internal Present StateOf(ReleaseStatus s,bool checking) {
    if(checking)return Present.Checking;
    if(s==null)return Present.Failed;
    if(!s.Bundled&&(s.Info==null||!s.Confirmed||s.Issue!=null&&s.Issue!="클라이언트 연결 필요"))return Present.Failed;
    if(s.Channel.Id=="ko")return Korean;
    if(s.Channel.Id!="launcher"&&Game!=Present.Yes)return Game;
    if(s.Modified)return Present.Failed;
    if(s.Missing||s.Installed==null)return Present.No;
    return Present.Yes;
  }
}

partial class Core {
  // Supplement the signed receipt and files with read-only SQL when this
  // installation's own DB is already online. An inspection never starts it.
  internal bool AppliedDatabase(){
    Rt=new ServerRuntime(Root);Rt.Poll();
    if(Rt.Sql.State==ServiceState.Conflict)throw new IOException("DB 포트가 다른 설치에서 사용 중입니다.");
    if(Rt.Sql.Off)return true;
    if(!Rt.Sql.Ready)throw new IOException("데이터베이스 확인 대기");
    On.Add("ko");UseDb();
    foreach(var step in Steps.Where(s=>s.Part=="ko"&&s.Files!=null&&s.Id!="my"&&Includes(s))){
      Work.Check();
      if(!Done(step))return false;
    }
    return true;
  }
}
