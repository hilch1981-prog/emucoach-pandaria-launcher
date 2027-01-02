using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace ChatOverlay {
    // Two-party boxes: static P-256 ECDH, AES-256-CBC, then HMAC-SHA256 over the whole envelope.
    // Firebase sees participants, time and padded length, never the body. Public keys come from
    // Firebase, so this does not defend against the project owner replacing a key.
    internal sealed class WhisperBox : IDisposable {
        const string Label="ec81-dm-v1";
        readonly CngKey secret;
        internal readonly string Public;
        WhisperBox(CngKey key){
            secret=key;
            Public=BitConverter.ToString(key.Export(CngKeyBlobFormat.EccPublicBlob),8).Replace("-","").ToLowerInvariant();
        }
        internal static WhisperBox Create(){
            return new WhisperBox(CngKey.Create(CngAlgorithm.ECDiffieHellmanP256,null,
                new CngKeyCreationParameters{ExportPolicy=CngExportPolicies.AllowPlaintextExport}));
        }
        internal static WhisperBox Load(string file){
            if(File.Exists(file)){
                try{
                    var raw=ProtectedData.Unprotect(File.ReadAllBytes(file),null,DataProtectionScope.CurrentUser);
                    try{return new WhisperBox(CngKey.Import(raw,CngKeyBlobFormat.EccPrivateBlob));}
                    finally{Array.Clear(raw,0,raw.Length);}
                }catch(CryptographicException){}
            }
            var box=Create();
            var clear=box.secret.Export(CngKeyBlobFormat.EccPrivateBlob);
            try{File.WriteAllBytes(file,ProtectedData.Protect(clear,null,DataProtectionScope.CurrentUser));}
            finally{Array.Clear(clear,0,clear.Length);}
            return box;
        }
        internal static bool ValidKey(string key){return key!=null && Regex.IsMatch(key,@"\A[a-f0-9]{128}\z");}
        byte[][] Keys(string peer){
            if(!ValidKey(peer))throw new InvalidDataException();
            var blob=new byte[72];
            blob[0]=0x45;blob[1]=0x43;blob[2]=0x4B;blob[3]=0x31;blob[4]=32; // BCRYPT_ECDH_PUBLIC_P256_MAGIC
            for(int i=0;i<64;i++)blob[8+i]=Convert.ToByte(peer.Substring(i*2,2),16);
            using(var other=CngKey.Import(blob,CngKeyBlobFormat.EccPublicBlob))
            using(var dh=new ECDiffieHellmanCng(secret)){
                dh.KeyDerivationFunction=ECDiffieHellmanKeyDerivationFunction.Hash;
                dh.HashAlgorithm=CngAlgorithm.Sha256;
                var shared=dh.DeriveKeyMaterial(other);
                using(var kdf=new HMACSHA256(shared)){
                    Array.Clear(shared,0,shared.Length);
                    return new[]{kdf.ComputeHash(Encoding.ASCII.GetBytes(Label+" enc")),kdf.ComputeHash(Encoding.ASCII.GetBytes(Label+" mac"))};
                }
            }
        }
        static byte[] Mac(byte[] key,string from,string to,string id,byte[] data,int length){
            var head=Encoding.ASCII.GetBytes(Label+"|"+from+"|"+to+"|"+id+"|");
            using(var h=new HMACSHA256(key))return h.ComputeHash(head.Concat(data.Take(length)).ToArray());
        }
        internal string Seal(string peer,string from,string to,string id,string body){
            var keys=Keys(peer);
            var text=Encoding.UTF8.GetBytes(body);
            // Round up so the stored size does not reveal the exact length.
            var plain=new byte[(text.Length/64+1)*64];
            text.CopyTo(plain,0);
            plain[text.Length]=0x80;
            using(var aes=new AesCryptoServiceProvider{KeySize=256,Mode=CipherMode.CBC,Padding=PaddingMode.None,Key=keys[0]}){
                aes.GenerateIV();
                using(var run=aes.CreateEncryptor()){
                    var wire=aes.IV.Concat(run.TransformFinalBlock(plain,0,plain.Length)).ToArray();
                    return Convert.ToBase64String(wire.Concat(Mac(keys[1],from,to,id,wire,wire.Length)).ToArray());
                }
            }
        }
        // Returns null for anything that was not written by this pair for this exact slot.
        internal string Open(string peer,string from,string to,string id,string box){
            try{
                var data=Convert.FromBase64String(box);
                int size=data.Length-32;
                if(size<80 || (size-16)%64!=0 || size>1040)return null;
                var keys=Keys(peer);
                var mac=Mac(keys[1],from,to,id,data,size);
                int diff=0;
                for(int i=0;i<32;i++)diff|=mac[i]^data[size+i];
                if(diff!=0)return null;
                using(var aes=new AesCryptoServiceProvider{KeySize=256,Mode=CipherMode.CBC,Padding=PaddingMode.None,Key=keys[0],IV=data.Take(16).ToArray()})
                using(var run=aes.CreateDecryptor()){
                    var plain=run.TransformFinalBlock(data,16,size-16);
                    int end=Array.LastIndexOf(plain,(byte)0x80);
                    // UTF-8 continuation bytes may equal 0x80. Only zeros may follow the real marker.
                    if(end<0 || plain.Skip(end+1).Any(b=>b!=0))return null;
                    string body=new UTF8Encoding(false,true).GetString(plain,0,end);
                    return Cloud.ValidText(body)?body:null;
                }
            }catch(FormatException){return null;}
            catch(ArgumentException){return null;}
            catch(CryptographicException){return null;}
            catch(InvalidDataException){return null;}
        }
        public void Dispose(){secret.Dispose();}
    }

    internal enum WhisperResult {Sent,Refused,Failed}

    internal sealed partial class Cloud {
        sealed class Peer {internal string Key;internal long Until;}
        const int WhisperFast=2500,WhisperIdle=6000,WhisperCrowd=15000,WhisperLifeMs=120000;
        internal Action<string,string,string> Whispered;
        internal Action WhisperReady;
        readonly object postal=new object();
        readonly Dictionary<string,Peer> peers=new Dictionary<string,Peer>();
        readonly Dictionary<string,string> names=new Dictionary<string,string>();
        readonly HashSet<string> opened=new HashSet<string>();
        WhisperBox box;
        volatile bool whisper;
        int polling;
        long nextPoll,busyUntil;
        internal bool CanWhisper {get{return whisper && joined && !closing && !disconnected;}}
        static bool Denied(WebException e){
            var r=e.Response as HttpWebResponse;
            return r!=null && (r.StatusCode==HttpStatusCode.Unauthorized || r.StatusCode==HttpStatusCode.Forbidden);
        }
        object Get(string path,string filter=""){
            using(var res=Request(Node(path)+filter,"GET"))
            using(var input=new StreamReader(res.GetResponseStream(),Encoding.UTF8))return Json.DeserializeObject(input.ReadToEnd());
        }
        void Patch(string path,Map body){
            using(Request(Node(path)+"&print=silent","PATCH",Json.Serialize(body))){}
        }
        // Public chat keeps working when the server has no whisper rules.
        void StartWhisper(){
            if(legacy || closing)return;
            try{
                lock(postal){
                    if(closing)return;
                    if(box==null)box=WhisperBox.Load(Path.Combine(ChatOptions.Folder,Project+"-dm.bin"));
                    Patch("/dm/keys",new Map{{uid,box.Public}});
                }
                whisper=true;
                nextPoll=0;
                if(WhisperReady!=null)WhisperReady();
            }catch(Exception e){TraceEvent("whisper",e);}
        }
        string KeyOf(string id,bool fresh){
            Peer peer;
            if(!fresh && peers.TryGetValue(id,out peer) && clock.ElapsedMilliseconds<peer.Until)return peer.Key;
            string key=Get("/dm/keys/"+id) as string;
            if(!WhisperBox.ValidKey(key))return null;
            if(peers.Count>=512)peers.Clear();
            peers[id]=new Peer{Key=key,Until=clock.ElapsedMilliseconds+300000};
            return key;
        }
        internal WhisperResult Whisper(string to,string text){
            if(!CanWhisper || to==uid || !ValidText(text))return WhisperResult.Failed;
            try{
                lock(postal){
                    string key=KeyOf(to,false);
                    if(key==null)return WhisperResult.Refused;
                    string id=Guid.NewGuid().ToString("N");
                    Patch("/dm",new Map{
                        {"inbox/"+to+"/"+id,new {from=uid,at=stamp,box=box.Seal(key,uid,to,id,text)}},
                        {"last/"+uid,new {at=stamp,id=id}}});
                }
                busyUntil=clock.ElapsedMilliseconds+120000;
                nextPoll=Math.Min(nextPoll,clock.ElapsedMilliseconds+WhisperFast);
                return WhisperResult.Sent;
            }catch(WebException e){return Denied(e)?WhisperResult.Refused:WhisperResult.Failed;}
            catch(Exception e){TraceEvent("whisper-send",e);return WhisperResult.Failed;}
        }
        string NameOf(string id){
            string name=null;
            try{name=Get("/members/"+id) as string;}catch(WebException){}
            if(name!=null && ChatOptions.Valid(name)){
                if(names.Count>=512)names.Clear();
                names[id]=name;
                return name;
            }
            return names.TryGetValue(id,out name)?name:null;
        }
        void PollWhispers(object unused){
            if(!CanWhisper || clock.ElapsedMilliseconds<nextPoll || Interlocked.Exchange(ref polling,1)!=0)return;
            try{
                var rows=Get("/dm/inbox/"+uid,"&orderBy=%22%24key%22&limitToFirst=50") as Map;
                if(rows!=null && rows.Count>0){
                    lock(postal)Deliver(rows);
                    busyUntil=clock.ElapsedMilliseconds+120000;
                }
            }catch(Exception e){TraceEvent("whisper-read",e);}
            finally{
                int crowd;
                lock(members){object meta;crowd=members.TryGetValue("_",out meta)?(int)Num((Map)meta,"n"):0;}
                long now=clock.ElapsedMilliseconds;
                nextPoll=now+(now<busyUntil?WhisperFast:crowd>20?WhisperCrowd:WhisperIdle);
                Interlocked.Exchange(ref polling,0);
            }
        }
        void Deliver(Map rows){
            long now=serverAt+clock.ElapsedMilliseconds;
            var used=new Map();
            foreach(var pair in rows.Where(x=>x.Value is Map).OrderBy(x=>Num((Map)x.Value,"at"))){
                used[pair.Key]=null;
                if(opened.Count>=4096)opened.Clear();
                if(!opened.Add(pair.Key))continue;
                var row=(Map)pair.Value;
                string from=row["from"] as string,sealedText=row["box"] as string;
                if(from==null || sealedText==null || !Regex.IsMatch(from,@"\A[A-Za-z0-9_-]{6,128}\z") || now-Num(row,"at")>WhisperLifeMs)continue;
                string key=KeyOf(from,false);
                string body=key==null?null:box.Open(key,from,uid,pair.Key,sealedText);
                if(body==null){
                    // A peer may have registered a new key after a profile reset.
                    string fresh=KeyOf(from,true);
                    if(fresh!=null && fresh!=key)body=box.Open(fresh,from,uid,pair.Key,sealedText);
                }
                if(body==null || incoming.Check("dm "+from,body,false,true)!=0)continue;
                string name=NameOf(from);
                if(name!=null && Whispered!=null)Whispered(from,name,body);
            }
            if(used.Count>0)Patch("/dm/inbox/"+uid,used);
        }
        // Mirror the local block list so that Firebase refuses blocked senders as well.
        internal void SyncGuards(HashSet<string> blocked){
            if(!CanWhisper)return;
            try{
                lock(postal){
                    var current=Get("/dm/guards/"+uid) as Map??new Map();
                    var change=new Map();
                    foreach(var id in current.Keys)if(!blocked.Contains(Appearance.Key(id)))change[id]=null;
                    if(blocked.Count>0)foreach(var id in GetRoster().Keys)
                        if(id!="" && !current.ContainsKey(id) && blocked.Contains(Appearance.Key(id)))change[id]=true;
                    if(change.Count>0)Patch("/dm/guards/"+uid,change);
                }
            }catch(Exception e){TraceEvent("whisper-guard",e);}
        }
    }
}
