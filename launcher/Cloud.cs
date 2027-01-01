using System;
using System.IO;
using System.Collections.Generic;
using System.Net;
using System.Text;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace ChatOverlay {
    // Client credentials only. This process has no administrator privileges on Firebase.
    internal sealed class Cloud {
        internal static readonly string Project="offline";
        internal static readonly bool Ready;
        static readonly string signup,refresh,room,query;
        static JavaScriptSerializer Json { get {return new JavaScriptSerializer{MaxJsonLength=512000,RecursionLimit=12};} }
        static Cloud(){
            try {
                Map c;
                using(var input=typeof(Cloud).Assembly.GetManifestResourceStream("lounge.json")){
                    if(input==null||input.Length>2048)return;
                    using(var reader=new StreamReader(input,Encoding.UTF8))c=Json.Deserialize<Map>(reader.ReadToEnd());
                }
                string project=(string)c["projectId"], key=(string)c["apiKey"], url=(string)c["databaseURL"];
                if(c.Count!=3 || !Regex.IsMatch(project,@"\A[a-z][a-z0-9-]{4,28}[a-z0-9]\z") ||
                    !Regex.IsMatch(key,@"\AAIza[0-9A-Za-z_-]{35}\z") ||
                    !Regex.IsMatch(url,@"\Ahttps://"+project+@"(-default-rtdb)?(\.firebaseio\.com|\.(asia-southeast1|europe-west1)\.firebasedatabase\.app)/?\z"))return;
                if(project!="panda-lounge-chat")return;
                signup="https://identitytoolkit.googleapis.com/v1/accounts:signUp?key="+key;
                refresh="https://securetoken.googleapis.com/v1/token?key="+key;
                room=url.TrimEnd('/')+"/room";query="?auth=";
                Project=project;
                Ready=true;
            } catch(Exception){return;}
        }
        readonly string nick,cache;
        readonly object gate=new object();
        string uid,token;
        volatile bool closing;
        sealed class Feed : IDisposable {
            internal volatile HttpWebRequest request;
            internal HttpWebResponse response;
            internal StreamReader reader;
            internal Map first;
            internal void Abort(){var r=request;if(r!=null)r.Abort();}
            public void Dispose(){
                Abort();
                if(reader!=null)reader.Dispose();
                if(response!=null)response.Close();
            }
        }
        readonly object feeds=new object();
        Feed active,preparing,pending;
        readonly RepeatGuard incoming;
        long renewAt;
        int renewing,beating;
        System.Collections.Generic.Dictionary<string,string> previousRoster;
        internal Action<System.Collections.Generic.Dictionary<string,string>> Roster;
        const int PresenceMs=45000, PulseMs=10500;
        internal const int GraceMs=15000;
        internal string[] Expired=new string[0];
        static readonly object traceLock=new object();
        // Never persist identifiers, URLs, exception text, credentials or messages.
        internal static void TraceEvent(string stage,Exception error=null){
            try{
                lock(traceLock){
                    var file=Path.Combine(ChatOptions.Folder,"connection.log");
                    if(File.Exists(file)&&new FileInfo(file).Length>=65536)File.WriteAllText(file,"");
                    var web=error as WebException;
                    string why=web!=null?web.Status.ToString():error==null?"":error.GetType().Name;
                    var response=web==null?null:web.Response as HttpWebResponse;
                    if(response!=null)why+=" "+(int)response.StatusCode;
                    File.AppendAllText(file,DateTime.UtcNow.ToString("s")+"Z "+stage+" "+why+Environment.NewLine);
                }
            }catch(Exception){}
        }
        volatile bool disconnected;
        static long RenewalDelay(Map result,string field){
            long ttl=Convert.ToInt64(result[field]);
            if(ttl<60 || ttl>86400)throw new InvalidDataException();
            return (ttl-Math.Min(ttl/5,300))*1000L;
        }
        void Save(string saved){
            string tmp=cache+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                File.WriteAllBytes(tmp,ProtectedData.Protect(Encoding.UTF8.GetBytes(saved),null,DataProtectionScope.CurrentUser));
                if(File.Exists(cache))File.Replace(tmp,cache,null);else File.Move(tmp,cache);
            }finally{if(File.Exists(tmp))File.Delete(tmp);}
        }
        bool joined;
        readonly Stopwatch clock=new Stopwatch();
        long epoch,lastWrite;
        readonly Map members=new Map();
        internal Cloud(string name,RepeatGuard filter){
            // Only the separate, consented chat process changes HTTP defaults.
            ServicePointManager.DefaultConnectionLimit=12;
            ServicePointManager.Expect100Continue=false;
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            incoming=filter;
            nick=name;
            cache=Path.Combine(ChatOptions.Folder,Project+
            ".bin");
        }
        internal static bool ValidText(string s){
            return !String.IsNullOrWhiteSpace(s)&&s.Length<=200&&!Regex.IsMatch(s,@"[\x00-\x1f\x7f-\x9f\u2028-\u202e\u2066-\u2069]");
        }
        HttpWebResponse Request(string url,string method,string body=null,Feed feed=null,bool form=false){
            bool listen=feed!=null;
            int limit=4;
            for(int i=0;i<limit;i++){
                var q=(HttpWebRequest)WebRequest.Create(url);
                q.Method=method;q.AllowAutoRedirect=false;q.Timeout=method=="DELETE"?2000:6500;
                q.ReadWriteTimeout=listen?65000:q.Timeout;
                if(listen){
                    feed.request=q;q.Accept="text/event-stream";
                    if(closing||disconnected)throw new IOException();
                }
                if(body!=null){
                    var bytes=Encoding.UTF8.GetBytes(body);
                    q.ContentType=form?"application/x-www-form-urlencoded":"application/json; charset=utf-8";
                    q.ContentLength=bytes.Length;
                    using(var dst=q.GetRequestStream())dst.Write(bytes,0,bytes.Length);
                }
                HttpWebResponse res;
                try{res=(HttpWebResponse)q.GetResponse();}
                catch(WebException e){if(e.Response!=null)e.Response.Close();throw;}
                if(res.StatusCode==HttpStatusCode.OK)return res;
                using(res){
                    Uri next;
                    if((int)res.StatusCode==307 && listen && url.StartsWith("https://",StringComparison.Ordinal) &&
                      Uri.TryCreate(res.Headers["Location"],UriKind.Absolute,out next) && next.Scheme=="https" &&
                      next.IsDefaultPort && next.UserInfo=="" && next.AbsolutePath=="/room.json" && (next.Host.EndsWith(".firebaseio.com",StringComparison.Ordinal)||
                      next.Host.EndsWith(".firebasedatabase.app",StringComparison.Ordinal))){
                        url=next.AbsoluteUri;continue;
                    }
                    throw new InvalidDataException();
                }
            }
            throw new IOException();
        }
        Map Call(string url,string method,object body=null,bool form=false){
            using(var res=Request(url,method,form?(string)body:body==null?null:Json.Serialize(body),null,form))
            using(var reader=new StreamReader(res.GetResponseStream(),Encoding.UTF8))
                return Json.Deserialize<Map>(reader.ReadToEnd());
        }
        void Auth(){
            Directory.CreateDirectory(ChatOptions.Folder);
            string saved=null;
            if(File.Exists(cache)){
                try{saved=Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(cache),null,DataProtectionScope.CurrentUser));}
                catch(CryptographicException){File.Delete(cache);}
            }
            Map result;
            if(saved!=null){
                try{ result=Call(refresh,"POST","grant_type=refresh_token&refresh_token="+Uri.EscapeDataString(saved),true); }
                catch(WebException e) {
                    using(var r=e.Response as HttpWebResponse){
                        if(r!=null && (int)r.StatusCode==400)File.Delete(cache);
                    }
                    throw;
                }
                uid=(string)result["user_id"];token=(string)result["id_token"];saved=(string)result["refresh_token"];
            }else{
                result=Call(signup,"POST",new{returnSecureToken=true});
                uid=(string)result["localId"];token=(string)result["idToken"];saved=(string)result["refreshToken"];
            }
            if(!Regex.IsMatch(uid,@"\A[A-Za-z0-9_-]{6,128}\z"))throw new InvalidDataException();
            renewAt=RenewalDelay(result,result.ContainsKey("expires_in")?"expires_in":"expiresIn");
            Save(saved);
        }
        string Url(string path){return room+path+".json"+query+Uri.EscapeDataString(token);}
        static readonly Map stamp=new Map{{".sv","timestamp"}};
        internal bool Say(string text){
            lock(gate){
                if(!joined||closing||disconnected||!ValidText(text))return false;
                try{Call(Url("/"+uid),"PATCH",new {seen=stamp,posted=stamp,body=text});lastWrite=clock.ElapsedMilliseconds;return true;}
                catch(WebException e){if(e.Response!=null)e.Response.Close();return false;}
                catch(Exception){return false;}
            }
        }
        void Disconnect(){
            lock(feeds){
                disconnected=true;
                if(active!=null)active.Abort();
                if(preparing!=null)preparing.Abort();
            }
        }
        void Heartbeat(object unused){
            if(Interlocked.Exchange(ref beating,1)!=0)return;
            try{Beat();}catch(Exception){Disconnect();}
            finally{Interlocked.Exchange(ref beating,0);}
        }
        void Beat(){
            lock(gate){
                if(closing||disconnected||!joined||clock.ElapsedMilliseconds-lastWrite<10250)return;
                try{
                    Call(Url("/"+uid),"PATCH",new {seen=stamp});
                    lastWrite=clock.ElapsedMilliseconds;
                }catch(Exception e){
                    TraceEvent("heartbeat",e);
                    var w=e as WebException;
                    if(w!=null&&w.Response!=null)w.Response.Close();
                    Disconnect();
                }
            }
        }
        static long Num(Map row,string k){return Convert.ToInt64(row[k]);}
        void Event(Map packet,bool patch,bool initial,Action<int> count,Action<string,string,string> message){
            var parts=((string)packet["path"]).Split(new[]{'/'},StringSplitOptions.RemoveEmptyEntries);
            var data=packet["data"];
            if(parts.Length==0) {
                if(!patch){
                    var full=data as Map;
                    foreach(string id in members.Keys.ToArray())
                        if(full==null || !full.ContainsKey(id))members.Remove(id);
                }
                if(data!=null)foreach(var kv in (Map)data) Update(kv.Key,kv.Value as Map,patch,initial,message);
            } else if(parts.Length==1) Update(parts[0],data as Map,patch,initial,message);
            else if(parts.Length==2)Update(parts[0],new Map{{parts[1],data}},true,initial,message);
            if(!members.ContainsKey(uid))throw new IOException();
            PublishCount(count);
        }
        void PublishCount(Action<int> count){
            if(closing || disconnected || !members.ContainsKey(uid))return;
            long cutoff=epoch+clock.ElapsedMilliseconds-PresenceMs;
            // Never resurrect stale rows on an initial snapshot. Only an already
            // visible participant can use the grace period after a missing pulse.
            var next=members.Where(x=>Active(x.Key==uid?"":x.Key,Num((Map)x.Value,"seen"),cutoff,previousRoster))
                .ToDictionary(x=>x.Key==uid?"":x.Key,x=>(string)((Map)x.Value)["nick"]);
            // Compare identities as well as totals. Do not publish heartbeat-only changes.
            if(previousRoster!=null && previousRoster.Count==next.Count &&
                next.All(k=>previousRoster.ContainsKey(k.Key)&&previousRoster[k.Key]==k.Value))return;
            Expired=previousRoster==null?new string[0]:previousRoster.Keys.Where(id=>
                id!=""&&!next.ContainsKey(id)&&members.ContainsKey(id)).ToArray();
            previousRoster=next;
            count(next.Count);
            if(Roster!=null)Roster(next);
        }
        internal static bool Active(string id,long seen,long cutoff,Dictionary<string,string> previous){
            return seen>=cutoff || (seen>=cutoff-GraceMs && previous!=null && previous.ContainsKey(id));
        }
        void Update(string id,Map changes,bool patch,bool initial,Action<string,string,string> message){
            object obj;members.TryGetValue(id,out obj);
            Map previous=obj as Map;
            long last=previous==null?0:Num(previous,"posted");
            if(changes==null){members.Remove(id);return;}
            // The replacement snapshot may predate the last packet on the retiring stream.
            if(previous!=null && changes.ContainsKey("seen") && Num(changes,"seen")<Num(previous,"seen"))return;
            Map row=patch&&previous!=null?previous:new Map();
            foreach(var pair in changes)row[pair.Key]=pair.Value;
            members[id]=row;
            string sender=(string)row["nick"],body=(string)row["body"];
            // A peer can see our registration before the first SSE snapshot arrives.
            // Compare server timestamps, not the local wall clock, to omit only pre-join history.
            long posted=Num(row,"posted");
            if((!initial || posted>epoch) && posted>last && ValidText(body) && ChatOptions.Valid(sender) &&
                (id==uid||(!ChatOptions.Load().Muted.Contains(sender,StringComparer.OrdinalIgnoreCase) &&
                 incoming.Check(id,body,false,true)==0)))
                message(id==uid?"":id,sender,body);
        }
        Map ReadPacket(Feed feed,out bool patch){
            patch=false;
            string kind="",line;
            while(!closing && !disconnected && (line=feed.reader.ReadLine())!=null){
                if(line.StartsWith("event:"))kind=line.Substring(6).Trim();
                if(kind=="cancel"||kind=="auth_revoked")throw new IOException();
                if(!line.StartsWith("data:")||(kind!="put"&&kind!="patch"))continue;
                patch=kind=="patch";
                return Json.Deserialize<Map>(line.Substring(5));
            }
            throw new IOException();
        }
        void Open(Feed feed,string auth){
            feed.response=Request(room+".json"+query+Uri.EscapeDataString(auth),"GET",null,feed);
            feed.reader=new StreamReader(feed.response.GetResponseStream(),Encoding.UTF8);
            bool patch;
            feed.first=ReadPacket(feed,out patch);
            var rows=feed.first["data"] as Map;
            if(patch || (string)feed.first["path"]!="/" || rows==null || !rows.ContainsKey(uid))throw new InvalidDataException();
        }
        // Prepare a second stream before releasing the first. Only Listen consumes events.
        void Renew(object unused){
            if(Interlocked.Exchange(ref renewing,1)!=0)return;
            Feed next=null;
            try{
                lock(feeds){
                    if(closing||disconnected||active==null||pending!=null||clock.ElapsedMilliseconds<renewAt)return;
                    next=preparing=new Feed();
                }
                string saved=Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(cache),null,DataProtectionScope.CurrentUser));
                var result=Call(refresh,"POST","grant_type=refresh_token&refresh_token="+Uri.EscapeDataString(saved),true);
                if((string)result["user_id"]!=uid)throw new InvalidDataException();
                string fresh=(string)result["id_token"];
                long due=clock.ElapsedMilliseconds+RenewalDelay(result,"expires_in");
                Open(next,fresh);
                lock(gate){
                    lock(feeds){
                        if(closing||disconnected||active==null)return;
                        Save((string)result["refresh_token"]);
                        token=fresh;renewAt=due;
                        pending=next;preparing=null;next=null;
                        active.Abort();
                    }
                }
            }catch(Exception ex){
                lock(feeds)renewAt=clock.ElapsedMilliseconds+15000;
                TraceEvent("renew",ex);
            }finally{
                lock(feeds){if(preparing==next)preparing=null;}
                if(next!=null)next.Dispose();
                Interlocked.Exchange(ref renewing,0);
            }
        }
        void JoinOrResume(){
            string url=Url("/"+uid);
            Map row;
            long serverNow=0;
            using(var res=Request(url,"GET"))
            using(var reader=new StreamReader(res.GetResponseStream(),Encoding.UTF8)){
                DateTimeOffset date;
                if(DateTimeOffset.TryParse(res.Headers["Date"],out date))
                    serverNow=(date.UtcDateTime.Ticks-621355968000000000L)/TimeSpan.TicksPerMillisecond;
                row=Json.Deserialize<Map>(reader.ReadToEnd());
            }
            if(row!=null && (string)row["nick"]==nick){
                // Preserve the existing body and posted watermark. Firebase requires
                // ten seconds between presence writes. HTTP Date has second precision.
                long seen=Num(row,"seen");
                if(serverNow==0 || serverNow-seen>=PulseMs){
                    if(serverNow==0)for(int ms=0;ms<PulseMs&&!closing;ms+=100)Thread.Sleep(100);
                    if(closing)throw new IOException();
                    epoch=Num(Call(url,"PATCH",new {seen=stamp}),"seen");
                }else epoch=Math.Max(seen,serverNow);
                TraceEvent("resume");
                return;
            }
            // A nickname change requires a fresh row under the existing rules.
            if(row!=null)Call(url,"DELETE");
            if(closing)throw new IOException();
            epoch=Num(Call(url,"PUT",new {nick=nick,seen=stamp,posted=0,body=""}),"seen");
        }
        internal void Listen(Action<int> count,Action<string,string,string> message){
            Auth();
            lock(gate){
                if(closing)return;
                JoinOrResume();
                joined=true;clock.Start();
            }
            Feed current=new Feed();
            lock(feeds)active=current;
            try {
                Open(current,token);
                lock(members)Event(current.first,false,true,count,message);
                current.first=null;
                using(var heartbeat=new Timer(Heartbeat,null,PulseMs,500))
                using(var renew=new Timer(Renew,null,1000,1000))
                using(var tick=new Timer(delegate{lock(members)PublishCount(count);},null,1000,1000)){
                    // The existing database policy permits removal only after 90 seconds.
                    foreach(var old in members.Where(kv=>Num((Map)kv.Value,"seen")<epoch-90000).Take(8).ToArray())
                        try{Call(Url("/"+old.Key),"DELETE");}catch(WebException e){if(e.Response!=null)e.Response.Close();}
                    while(!closing && !disconnected){
                        try{
                            bool patch;
                            var packet=ReadPacket(current,out patch);
                            lock(members)Event(packet,patch,false,count,message);
                        }catch(Exception){
                            lock(feeds){if(pending==null||closing||disconnected)throw;}
                        }
                        Feed previous;
                        lock(feeds){
                            if(pending==null)continue;
                            previous=current;
                            active=current=pending;pending=null;
                        }
                        previous.Dispose();
                        // Keep watermarks across the overlapping snapshots to avoid replays.
                        lock(members)Event(current.first,false,false,count,message);
                        current.first=null;
                    }
                }
            }finally{
                lock(feeds){
                    active=null;
                    if(pending!=null){pending.Dispose();pending=null;}
                    if(preparing!=null)preparing.Abort();
                }
                current.Dispose();
            }
        }
        internal void Close(bool leave=true){
            closing=true;Disconnect();
            if(!Monitor.TryEnter(gate,500))return;
            try {
                if(joined){
                    joined=false;
                    if(leave)try{Call(Url("/"+uid),"DELETE");}catch(Exception){}
                }
            }finally{Monitor.Exit(gate);}
        }
    }
}
