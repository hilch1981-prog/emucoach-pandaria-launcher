using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace ChatOverlay {
    internal sealed class LayoutBox {
        internal const int MaxWidth=1600,MaxHeight=1000;
        public bool Locked;
        public int X=-1,Y=-1,Width=568,Height=256;
        internal bool Valid(){
            return X>=-1&&X<=10000&&Y>=-1&&Y<=10000&&Width>=380&&Width<=MaxWidth&&Height>=250&&Height<=MaxHeight;
        }
    }
    internal sealed class Appearance {
        public LayoutBox Game=new LayoutBox(),Desktop=new LayoutBox(),Docked=new LayoutBox();
        // Opt-in: cover the game's own chat frame and behave like one of its tabs.
        public bool Dock;
        internal const int DefaultSize=13,MinSize=10,MaxSize=24;
        public int FontSize=DefaultSize;
        public int Opacity=100;
        public bool Notices=true;
        public Dictionary<string,string> Blocked=new Dictionary<string,string>();
        internal static string Key(string id){
            using(var sha=SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(Cloud.Project+"/"+id))).Replace("-","");
        }
        static string FileFor(string nick){
            return Path.Combine(ChatOptions.Folder,"view-v1-"+Cloud.Project+
                ".json");
        }
        internal static Appearance Load(string nick){
            try{
                var file=FileFor(nick);
                if(!File.Exists(file)||new FileInfo(file).Length>65536)return new Appearance();
                var v=new JavaScriptSerializer{MaxJsonLength=65536,RecursionLimit=6}.Deserialize<Appearance>(File.ReadAllText(file,Encoding.UTF8));
                if(v!=null&&(v.FontSize<MinSize||v.FontSize>MaxSize))v.FontSize=DefaultSize;
                if(v!=null && v.Game!=null && v.Desktop!=null && v.Docked!=null && v.Docked.Valid() && v.Game.Valid() && v.Desktop.Valid() &&
                   v.Opacity>=55 && v.Opacity<=100 && v.Blocked!=null && v.Blocked.Count<=256 &&
                   v.Blocked.All(x=>Regex.IsMatch(x.Key,@"\A[A-F0-9]{64}\z") && x.Value!=null &&
                        Regex.IsMatch(x.Value,@"\A[가-힣a-zA-Z][가-힣a-zA-Z_0-9]{0,11} #[a-zA-Z0-9_-]{1,5}\z")))return v;
            }catch(Exception e){
                if(!(e is IOException || e is InvalidOperationException || e is ArgumentException || e is UnauthorizedAccessException || e is FormatException || e is OverflowException))throw;
            }
            return new Appearance();
        }
        internal bool Save(string nick){
            string file=FileFor(nick),tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                Directory.CreateDirectory(ChatOptions.Folder);
                File.WriteAllText(tmp,new JavaScriptSerializer().Serialize(this),new UTF8Encoding(false));
                if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
                return true;
            }catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
            finally{try{if(File.Exists(tmp))File.Delete(tmp);}catch(IOException){}catch(UnauthorizedAccessException){}}
        }
    }
}
