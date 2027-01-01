using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace ChatOverlay {
    // Per-window history survives network retries. Never store chat in the profile.
    internal sealed class RepeatGuard {
        readonly Stopwatch clock=Stopwatch.StartNew();
        sealed class Line {
            internal string id,body;
            internal long time;
        }
        readonly List<Line> recent=new List<Line>();
        static string Canonical(string text){
            try {
                return Regex.Replace(text.Normalize(NormalizationForm.FormKC).ToUpperInvariant(),@"[\s\p{Cf}]+","");
            }catch(ArgumentException){return "";}
        }
        internal int Check(string id,string text,bool outgoing,bool commit){
            string body=Canonical(text);
            if(body.Length==0)return -1;
            lock(recent){
                long now=clock.ElapsedMilliseconds;
                recent.RemoveAll(x=>now-x.time>=30000);
                long wait=0;
                int burst=0;
                long oldest=0;
                foreach(var line in recent){
                    if(line.id!=id)continue;
                    long age=now-line.time;
                    if(outgoing)wait=Math.Max(wait,1100-age);
                    if(body==line.body)wait=Math.Max(wait,30000-age);
                    if(age<10000){burst++;oldest=Math.Max(oldest,age);}
                }
                if(burst>=5)wait=Math.Max(wait,10000-oldest);
                if(wait>0)return (int)((wait+999)/1000);
                if(commit){
                    if(recent.Count>=2048)recent.RemoveAt(0);
                    recent.Add(new Line{id=id,body=body,time=now});
                }
                return 0;
            }
        }
    }
}
