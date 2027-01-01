using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

// Explicit launcher choices are kept separately from the untrusted client files.
// A path key identifies the selected installation, never the contents of a game.
static class ServerChoice {
  internal static string Key(string root,string exe) {
    var id=ServerFiles.Hash(new MemoryStream(Encoding.UTF8.GetBytes(Path.GetFullPath(exe).ToUpperInvariant())));
    return SafeFiles.Under(root,@"KO_Patch\connections\"+id.Substring(0,24)+".txt");
  }
  internal static string Read(string root,string path){
    SafeFiles.NoLinks(root,path);
    try {
      if(File.GetAttributes(path).HasFlag(FileAttributes.Directory)||new FileInfo(path).Length>512)throw new InvalidDataException("접속 서버 설정을 확인하세요.");
      return WorldOptions.Read(path).Trim();
    }catch(FileNotFoundException){return "";}catch(DirectoryNotFoundException){return "";}
  }
  internal static string Selected(string root,string file){
    if(string.IsNullOrEmpty(file)||string.IsNullOrEmpty(root))return "";
    string saved=Read(root,Key(root,file));
    if(saved.Length==0||saved=="local")return "";
    return Normalize(saved);
  }
  internal static bool V4(string host){
    IPAddress ip;
    if(!IPAddress.TryParse(host,out ip)||ip.AddressFamily!=System.Net.Sockets.AddressFamily.InterNetwork||ip.ToString()!=host)return false;
    byte[] b=ip.GetAddressBytes();
    return b[0]>0&&b[0]<224&&b[0]!=127&&!(b[0]==169&&b[1]==254);
  }
  internal static string Normalize(string value){
    string text=(value??"").Trim();
    var bad=new InvalidDataException("서버 주소를 확인하세요. 예시  play.example.org:3724  ·  포트 1~65535");
    if(text.Length==0||text.Length>259)throw bad;
    string[] parts=text.Split(':');
    string host=parts[0].ToLowerInvariant();
    if(parts.Length>2||host.Length>253||host=="localhost"||host.EndsWith(".localhost",StringComparison.Ordinal))throw bad;
    if(!V4(host)){
      IPAddress ip;
      if(IPAddress.TryParse(host,out ip)||!host.Contains(".")||Regex.IsMatch(host,@"^[0-9.]+$")||
         host.Split('.').Any(s=>!Regex.IsMatch(s,@"\A[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\z"))||
         !Regex.IsMatch(host.Split('.').Last(),@"[a-z]"))throw bad;
    }
    int port=3724;
    if(parts.Length==2&&(!int.TryParse(parts[1],NumberStyles.None,CultureInfo.InvariantCulture,out port)||port<1||port>65535))throw bad;
    return host+(port==3724?"":":"+port.ToString(CultureInfo.InvariantCulture));
  }
  internal static bool Matches(string text,string address){
    var route=GameConnection.Parse(text);
    if(route.Conflicting||route.HasPortal||String.IsNullOrEmpty(route.Address))return false;
    try{return Normalize(route.Address)==address;}catch(InvalidDataException){return false;}
  }
  internal static void Require(string root,string file,string address){
    if(String.IsNullOrEmpty(address)||Selected(root,file)!=address||!Matches(TuningKeys.ClientText(file),address))
      throw new IOException("게임 접속 주소가 달라졌습니다. ‘접속 서버’에서 주소를 다시 저장하세요.");
  }
  internal static string Local(int port){
    if(port<1||port>65535)throw new IOException("내 서버의 로그인 포트를 확인하세요.");
    return port==3724?"127.0.0.1":"127.0.0.1:"+port;
  }
  internal static string Change(string text,string address,int port){
    if(GameConnection.Parse(text).Conflicting)throw new InvalidDataException("Config.wtf에 서로 다른 주소나 잘못된 설정이 있습니다. 원본을 보존했습니다.");
    bool local=string.IsNullOrEmpty(address);
    string target=local?Local(port):Normalize(address);
    var result=Language.Set(GameConnection.ClearPortals(text),"realmlist",target);
    if(!(local?GameConnection.Parse(result).Local(port):Matches(result,target)))throw new IOException("저장할 주소를 확인할 수 없습니다.");
    return result;
  }
  internal static void Save(string root,string file,string text,string previous,string address,int port){
    if(!Discovery.ValidExe(file))throw new IOException(Discovery.MissingGameExe);
    string dir=Path.GetDirectoryName(file),path=TuningKeys.ConfigPath(file),key=Key(root,file);
    SafeFiles.NoLinks(root,key);SafeFiles.NoLinks(dir,path);
    string state=string.IsNullOrEmpty(address)?"local":Normalize(address);
    string next=Change(text,address,port);
    if(text!=TuningKeys.ClientText(file)||previous!=Read(root,key))throw new IOException("설정이 변경되었습니다. 다시 열어 확인하세요.");
    bool existed=File.Exists(path),hadKey=File.Exists(key);
    byte[] original=existed?File.ReadAllBytes(path):new byte[0],prior=hadKey?File.ReadAllBytes(key):new byte[0];
    var output=WorldOptions.Bytes(path,next);
    var data=Encoding.UTF8.GetBytes(state);
    var copy=new Snapshot(root,dir);
    if(Language.Running(dir))throw new IOException("선택한 게임을 종료한 뒤 저장하세요.");
    if(!original.SequenceEqual(output))copy.Save(path);
    if(!prior.SequenceEqual(data))copy.Save(key);
    if(existed!=File.Exists(path)||hadKey!=File.Exists(key)||text!=TuningKeys.ClientText(file)||previous!=Read(root,key)||
       existed&&!original.SequenceEqual(File.ReadAllBytes(path))||hadKey&&!prior.SequenceEqual(File.ReadAllBytes(key))||Language.Running(dir))
      throw new IOException("게임 또는 설정이 변경되었습니다. 다시 확인하세요.");
    bool wrote=false,saved=false;
    try {
      if(!original.SequenceEqual(output)){SafeFiles.Atomic(path,output);wrote=true;}
      if(!prior.SequenceEqual(data)){SafeFiles.Atomic(key,data);saved=true;}
      if(!File.ReadAllBytes(path).SequenceEqual(output)||Read(root,key)!=state)throw new IOException("저장 결과를 확인할 수 없습니다.");
      if(state=="local"){
        if(!GameConnection.Read(file).Local(port))throw new IOException("내 서버 주소를 확인할 수 없습니다.");
      }else Require(root,file,state);
    }catch{
      if(saved)Restore(key,data,prior,hadKey);
      if(wrote)Restore(path,output,original,existed);
      throw;
    }
  }
  static void Restore(string path,byte[] written,byte[] before,bool existed){
    if(!File.Exists(path)||!File.ReadAllBytes(path).SequenceEqual(written))return;
    if(existed)SafeFiles.Atomic(path,before);else File.Delete(path);
  }
}