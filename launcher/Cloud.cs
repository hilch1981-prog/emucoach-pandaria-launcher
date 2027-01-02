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
    internal sealed partial class Cloud {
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
                room=url.TrimEnd('/')+"/v2/room";query="?auth=";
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
        internal Action<string,string,bool> Presence;
        const int PresenceMs=60000, PulseMs=25000;
        internal const int GraceMs=15000;
        volatile bool sweepOwner;
        long lastChange,nextSweep,serverAt;
        readonly Random jitter=new Random(Guid.NewGuid().GetHashCode());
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
        internal Cloud(string name,RepeatGuard filter):this(name,filter,false){}
        internal static Cloud Counter(){return new Cloud("",null,true);}
        Cloud(string name,RepeatGuard filter,bool readOnly){
            if(!readOnly){
                // Only the separate, consented chat process changes HTTP defaults.
                ServicePointManager.DefaultConnectionLimit=12;
                ServicePointManager.Expect100Continue=false;
                ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            }
            incoming=filter;
            nick=name;
            cache=Path.Combine(ChatOptions.Folder,Project+(readOnly?"-count":"")+
            ".bin");
        }
        // A snapshot neither registers the launcher in /room nor opens an SSE connection.
        internal int Snapshot(){
            if(!Ready || !ChatOptions.Load().LauncherCount)throw new InvalidOperationException();
            if(token==null || clock.ElapsedMilliseconds>=renewAt){
                Authenticate(true);
                clock.Restart();
            }
            try{
                if(!ChatOptions.Load().LauncherCount)throw new InvalidOperationException();
                // Read only two numbers. The lease prevents a phantom audience if the entire room crashes.
                object value=Probe();
                if(legacy)return LegacySnapshot();
                if(value==null)return 0;
                var row=value as Map;
                if(row==null || row.Count!=2 || !(row["n"] is int) || !(row["at"] is long))throw new InvalidDataException();
                int n=(int)row["n"];
                if(n<0 || n>100)throw new InvalidDataException();
                return serverAt+clock.ElapsedMilliseconds-Num(row,"at")>PresenceMs ? 0 : n;
            }catch(WebException ex){
                using(var r=ex.Response as HttpWebResponse){
                    if(r!=null && r.StatusCode==HttpStatusCode.Unauthorized)token=null;
                }
                throw;
            }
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
                if(res.StatusCode==HttpStatusCode.OK || (method=="PATCH" && url.EndsWith("&print=silent",StringComparison.Ordinal) && res.StatusCode==HttpStatusCode.NoContent))return res;
                using(res){
                    Uri next;
                    if((int)res.StatusCode==307 && listen && url.StartsWith("https://",StringComparison.Ordinal) &&
                      Uri.TryCreate(res.Headers["Location"],UriKind.Absolute,out next) && next.Scheme=="https" &&
                      next.IsDefaultPort && next.UserInfo=="" && next.AbsolutePath==(legacy?"/room.json":"/v2/room.json") && (next.Host.EndsWith(".firebaseio.com",StringComparison.Ordinal)||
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
        void Authenticate(bool readOnly){
            bool cached=File.Exists(cache);
            try{Auth();}
            catch(WebException){
                // Only retry a rejected refresh token removed by Auth, once and with current consent.
                if(!cached||File.Exists(cache)||closing)throw;
                var settings=ChatOptions.Load();
                if(!(readOnly ? settings.LauncherCount : settings.Enabled))throw;
                Auth();
            }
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
        string Url(string path){return FeedUrl+path+".json"+query+Uri.EscapeDataString(token);}
        static readonly Map stamp=new Map{{".sv","timestamp"}};
        internal bool Say(string text){
            lock(gate){
                if(!joined||closing||disconnected||!ValidText(text))return false;
                try{
                    if(legacy){
                        Call(Url("/"+uid),"PATCH",new {seen=stamp,posted=stamp,body=text});
                        lastWrite=clock.ElapsedMilliseconds;
                    }else Call(Url("/"+uid),"PUT",new {nick=nick,posted=stamp,body=text});
                    return true;
                }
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
                if(closing||disconnected||!joined||clock.ElapsedMilliseconds-lastWrite<PulseMs)return;
                try{
                    if(legacy){
                        using(Request(Url("/"+uid)+"&print=silent","PATCH",Json.Serialize(new {seen=stamp}))){}
                    }else Pulse();
                    lastWrite=clock.ElapsedMilliseconds;
                    if(!legacy && (sweepOwner || lastWrite>=nextSweep))Sweep();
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
            if(legacy){LegacyEvent(packet,patch,initial,count,message);return;}
            var parts=((string)packet["path"]).Split(new[]{'/'},StringSplitOptions.RemoveEmptyEntries);
            var data=packet["data"];
            if(parts.Length==0){
                var full=data as Map;
                if(full==null)throw new IOException();
                if(!patch)foreach(string id in members.Keys.ToArray())
                    if(!full.ContainsKey(id))members.Remove(id);
                foreach(var kv in full)Update(kv.Key,kv.Value as Map,patch,initial,count,message);
            }else if(parts.Length==1)Update(parts[0],data as Map,patch,initial,count,message);
            else if(parts.Length==2)Update(parts[0],new Map{{parts[1],data}},true,initial,count,message);
        }
        void Update(string id,Map changes,bool patch,bool initial,Action<int> count,Action<string,string,string> message){
            object obj;members.TryGetValue(id,out obj);
            Map previous=obj as Map;
            if(changes==null){members.Remove(id);return;}
            Map row=patch&&previous!=null?new Map(previous):new Map();
            foreach(var pair in changes)row[pair.Key]=pair.Value;
            string sender=(string)row["nick"];
            if(id=="_"){
                long at=Num(row,"at");
                if(at<lastChange)return;
                string who=(string)row["id"];
                bool up=(bool)row["up"];
                int n=Convert.ToInt32(row["n"]);
                if(previous!=null && at==lastChange && (string)previous["id"]==who &&
                    (bool)previous["up"]==up && Num(previous,"n")==n)return;
                if(!up && who==uid)throw new IOException();
                members[id]=row;lastChange=at;
                sweepOwner=n==1 || (up && who==uid);
                count(n);
                if(!initial && Presence!=null && who!=uid)Presence(who,sender,up);
                return;
            }
            long posted=Num(row,"posted");
            if(previous!=null && posted<=Num(previous,"posted"))return;
            members[id]=row;
            string body=(string)row["body"];
            if((!initial || posted>epoch) && ValidText(body) && ChatOptions.Valid(sender) &&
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
            feed.response=Request(FeedUrl+".json"+query+Uri.EscapeDataString(auth),"GET",null,feed);
            feed.reader=new StreamReader(feed.response.GetResponseStream(),Encoding.UTF8);
            bool patch;
            feed.first=ReadPacket(feed,out patch);
            var rows=feed.first["data"] as Map;
            if(patch || (string)feed.first["path"]!="/" || rows==null || !rows.ContainsKey(legacy?uid:"_"))throw new InvalidDataException();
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
        string Node(string path){
            return room.Substring(0,room.Length-5)+path+".json"+query+Uri.EscapeDataString(token);
        }
        object Scalar(string url){
            using(var res=Request(url,"GET"))
            using(var input=new StreamReader(res.GetResponseStream(),Encoding.UTF8)){
                DateTimeOffset when;
                if(!DateTimeOffset.TryParse(res.Headers["Date"],out when))when=DateTimeOffset.UtcNow;
                serverAt=(when.UtcDateTime.Ticks-621355968000000000L)/TimeSpan.TicksPerMillisecond-clock.ElapsedMilliseconds;
                return Json.DeserializeObject(input.ReadToEnd());
            }
        }
        internal Dictionary<string,string> GetRoster(){
            if(legacy)lock(members)return previousRoster==null?new Dictionary<string,string>():new Dictionary<string,string>(previousRoster);
            var rows=Call(Node("/members"),"GET")??new Map();
            return rows.ToDictionary(x=>x.Key==uid?"":x.Key,x=>(string)x.Value);
        }
        void Pulse(){
            var body=new Map{{"pulse/"+uid,stamp},{"badge/at",stamp}};
            using(Request(Node("")+"&print=silent","PATCH",Json.Serialize(body))){}
        }
        long Move(string id,string name,bool up){
            var change=new {id=id,nick=name,up=up,at=stamp,n=new Map{{".sv",new {increment=up?1:-1}}}};
            var body=new Map{{"badge/n",change.n},{"badge/at",stamp},{"room/_",change},{"members/"+id,up?name:null},{"pulse/"+id,up?stamp:null}};
            if(!up)body["room/"+id]=null;
            Map result=Call(Node(""),"PATCH",body);
            object meta;
            if(result.TryGetValue("room/_",out meta) && meta is Map)return Num((Map)meta,"at");
            return serverAt+clock.ElapsedMilliseconds;
        }
        void Sweep(){
            nextSweep=clock.ElapsedMilliseconds+jitter.Next(50000,85000);
            try{
                long cutoff=serverAt+clock.ElapsedMilliseconds-PresenceMs-1;
                var stale=Call(Node("/pulse")+"&orderBy=%22%24value%22&endAt="+cutoff+"&limitToFirst=100","GET");
                if(stale==null)return;
                foreach(var id in stale.Keys){
                    if(closing||disconnected)return;
                    if(id==uid)continue;
                    try{
                        string name=Scalar(Node("/members/"+id)) as string;
                        if(name!=null)Move(id,name,false);
                    }catch(WebException){/* A resumed peer or another sweeper won the race. */}
                }
            }catch(Exception error){TraceEvent("sweep",error);}
        }
        void JoinOrResume(){
            clock.Start();
            string old=Scalar(Node("/members/"+uid)) as string;
            if(old==nick){
                object value=Scalar(Node("/pulse/"+uid));
                if(value!=null){
                    long seen=Convert.ToInt64(value);
                    epoch=Math.Max(seen,serverAt+clock.ElapsedMilliseconds);
                    if(epoch-seen>=11000)Pulse();
                    lastWrite=clock.ElapsedMilliseconds;
                    Sweep();TraceEvent("resume");
                    return;
                }
            }else if(old!=null)Move(uid,old,false);
            Sweep();
            if(closing)throw new IOException();
            epoch=Move(uid,nick,true);
            serverAt=epoch-clock.ElapsedMilliseconds;
            lastWrite=clock.ElapsedMilliseconds;
        }
        internal void Listen(Action<int> count,Action<string,string,string> message){
            Authenticate(false);
            lock(gate){
                if(closing)return;
                Probe();
                if(legacy)LegacyJoin();else JoinOrResume();
                joined=true;clock.Start();
            }
            Feed current=new Feed();
            lock(feeds)active=current;
            try {
                Open(current,token);
                lock(members)Event(current.first,false,true,count,message);
                current.first=null;
                if(legacy)LegacyCleanup();
                using(var tick=legacy?new Timer(delegate{lock(members)LegacyCount(count);},null,1000,1000):null)
                using(var heartbeat=new Timer(Heartbeat,null,PulseMs,500))
                using(var renew=new Timer(Renew,null,1000,1000))
                using(var post=new Timer(PollWhispers,null,1000,500)){
                    ThreadPool.QueueUserWorkItem(delegate{StartWhisper();});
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
                    if(leave)try{if(legacy)Call(Url("/"+uid),"DELETE");else Move(uid,nick,false);}catch(Exception){}
                }
            }finally{Monitor.Exit(gate);}
        }
    }
}
