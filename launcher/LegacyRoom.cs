using System;
using System.IO;
using System.Net;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.Text;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace ChatOverlay {
    internal sealed partial class Cloud {
        // Old releases use /room. Keep that channel working while the new rules are unavailable.
        const int LegacyExpiry=45000;
        Dictionary<string,string> previousRoster;
        bool legacy;
        long probeAfter;
        string FeedUrl {get{return legacy?room.Replace("/v2/room","/room"):room;}}
        object Probe(){
            if(legacy && clock.ElapsedMilliseconds<probeAfter)return null;
            try{
                object badge=Scalar(Node("/badge"));
                legacy=false;
                return badge;
            }catch(WebException e){
                var response=e.Response as HttpWebResponse;
                if(response==null || response.StatusCode!=HttpStatusCode.Unauthorized)throw;
                legacy=true;
                probeAfter=clock.ElapsedMilliseconds+300000;
                return null;
            }
        }
        int LegacySnapshot(){
            // Never cache message data or participant identifiers in the launcher.
            var rows=Scalar(Url("")) as Map;
            if(rows==null)return 0;
            long now=serverAt+clock.ElapsedMilliseconds;
            return rows.Values.OfType<Map>().Count(x=>x.ContainsKey("seen") &&
                Num(x,"seen")>=now-LegacyExpiry && Num(x,"seen")<=now+2000);
        }
        void LegacyCleanup(){
            string[] stale;
            lock(members)stale=members.Where(p=>p.Key!=uid && Num((Map)p.Value,"seen")<epoch+clock.ElapsedMilliseconds-90000)
                .Select(x=>x.Key).Take(8).ToArray();
            foreach(var id in stale){
                if(closing||disconnected)return;
                try{Call(Url("/"+id),"DELETE");}catch(WebException){}
            }
        }
        void LegacyEvent(Map packet,bool patch,bool initial,Action<int> count,Action<string,string,string> message){
            var parts=((string)packet["path"]).Split(new[]{'/'},StringSplitOptions.RemoveEmptyEntries);
            var data=packet["data"];
            if(parts.Length==0) {
                if(!patch){
                    var full=data as Map;
                    foreach(string id in members.Keys.ToArray())
                        if(full==null || !full.ContainsKey(id))members.Remove(id);
                }
                if(data!=null)foreach(var kv in (Map)data) LegacyUpdate(kv.Key,kv.Value as Map,patch,initial,message);
            } else if(parts.Length==1) LegacyUpdate(parts[0],data as Map,patch,initial,message);
            else if(parts.Length==2)LegacyUpdate(parts[0],new Map{{parts[1],data}},true,initial,message);
            if(!members.ContainsKey(uid))throw new IOException();
            LegacyCount(count);
        }
        void LegacyCount(Action<int> count){
            if(closing || disconnected || !members.ContainsKey(uid))return;
            long cutoff=epoch+clock.ElapsedMilliseconds-LegacyExpiry;
            // Never resurrect stale rows on an initial snapshot. Only an already
            // visible participant can use the grace period after a missing pulse.
            var next=members.Where(x=>Active(x.Key==uid?"":x.Key,Num((Map)x.Value,"seen"),cutoff,previousRoster))
                .ToDictionary(x=>x.Key==uid?"":x.Key,x=>(string)((Map)x.Value)["nick"]);
            // Compare identities as well as totals. Do not publish heartbeat-only changes.
            if(previousRoster!=null && previousRoster.Count==next.Count &&
                next.All(k=>previousRoster.ContainsKey(k.Key)&&previousRoster[k.Key]==k.Value))return;
            var before=previousRoster;
            previousRoster=next;
            count(next.Count);
            if(before==null || Presence==null)return;
            foreach(var user in before)
                if(user.Key!="" && !next.ContainsKey(user.Key))Presence(user.Key,user.Value,false);
            foreach(var user in next)
                if(user.Key!="" && !before.ContainsKey(user.Key))Presence(user.Key,user.Value,true);
        }
        internal static bool Active(string id,long seen,long cutoff,Dictionary<string,string> previous){
            return seen>=cutoff || (seen>=cutoff-GraceMs && previous!=null && previous.ContainsKey(id));
        }
        void LegacyUpdate(string id,Map changes,bool patch,bool initial,Action<string,string,string> message){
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
        void LegacyJoin(){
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
                if(serverNow==0 || serverNow-seen>=11000){
                    if(serverNow==0)for(int ms=0;ms<11000&&!closing;ms+=100)Thread.Sleep(100);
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
    }
}
