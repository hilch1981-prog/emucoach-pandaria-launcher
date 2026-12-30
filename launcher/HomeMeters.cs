using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

partial class Main {
  // The sparkline is a rolling CPU history. No placeholder data, interpolation
  // across unreadable samples or random activity is drawn.
  readonly Queue<float> cpuHistory=new Queue<float>();
  double observedAt=-1;
  void ObserveLoad(Health h){
    if(!h.Data.Cpu.HasValue){
      cpuHistory.Clear();observedAt=-1;return;
    }
    if(h.Data.At==observedAt)return;
    if(observedAt>=0&&(h.Data.At<observedAt||h.Data.At-observedAt>7))cpuHistory.Clear();
    observedAt=h.Data.At;
    cpuHistory.Enqueue((float)Math.Min(100,Math.Max(0,h.Data.Cpu.Value)));
    while(cpuHistory.Count>24)cpuHistory.Dequeue();
  }
  void TraceCpu(Graphics g){
    if(cpuHistory.Count<2)return;
    var samples=cpuHistory.ToArray();
    var lines=new PointF[samples.Length];
    for(int i=0;i<lines.Length;i++)
      lines[i]=new PointF(X(1272)-(samples.Length-1-i)*factor*3.55f,Y(416)-samples[i]*.238f*factor);
    using(var p=new Pen(Sand,Math.Max(1,1.3f*factor)){LineJoin=LineJoin.Round})
      g.DrawLines(p,lines);
    using(var b=new SolidBrush(Sand)){
      var dst=lines.Last();
      g.FillEllipse(b,dst.X-1.65f,dst.Y-1.65f,3.3f,3.3f);
    }
  }
  void PaintLoad(Graphics g,bool hot){
    var h=view;var data=h.Data;
    if(hot)PanelAt(g,1019,345,270,199,Color.FromArgb(11,Sand),Color.FromArgb(90,Sand),14);
    LabelAt(g,"실시간 시스템 및 부하",1027,345,171,31,15,Ivory,true);
    LabelAt(g,"측정 기준  ›",1191,345,89,31,13,hot?Ui.Gold:Dim,false,End);
    Color status=h.Overall==Level.High||h.Overall==Level.Medium||h.Overall==Level.Good?Health.Ink(h.Overall):Ivory;
    PanelAt(g,1026,381,256,40,Color.FromArgb(18,209,218,219),Color.FromArgb(40,215,213,200),12);
    bool graph=h.Headline.Length<14&&cpuHistory.Count>=2;
    LabelAt(g,h.Headline,1036,381,graph?160:238,40,h.Headline.Length>15?14:15,status,true);
    if(graph){LabelAt(g,"CPU",1200,382,60,16,10,Dim,false,TextFormatFlags.Left,"Segoe UI");TraceCpu(g);}
    LabelAt(g,h.ModelLine,1027,423,255,30,h.ModelLine.Length>21?12.3f:13.2f,Health.Ink(h.AI),h.AI==Level.High||h.AI==Level.Medium);
    for(int i=0;i<4;i++){
      double? value=i==0?data.Cpu:i==1?data.Ram:i==2?data.Gpu:data.Vram;
      bool checking=i==0?data.CpuPending:i==2?data.GpuPending:data.World==null&&h.Pc==Level.Checking;
      int x=1056+i*65;
      var rect=BoxAt(x-24,458,48,48);
      using(var p=new Pen(Color.FromArgb(68,151,168,171),Math.Max(2,3.5f*factor)))g.DrawEllipse(p,rect);
      if(value.HasValue&&value.Value>0){
        float sweep=(float)(3.6*Math.Min(100,value.Value));
        using(var p=new Pen(Sand,Math.Max(2,3.5f*factor)){StartCap=LineCap.Round,EndCap=LineCap.Round})g.DrawArc(p,rect,-90,sweep);
      }
      var v=Health.Percent(value,checking);
      if(!value.HasValue&&!checking){
        LabelAt(g,"확인",x-24,465,48,18,11.2f,Dim,false,Center);
        LabelAt(g,"불가",x-24,480,48,18,11.2f,Dim,false,Center);
      }else LabelAt(g,v,x-26,458,52,48,v.Length>=5?11.7f:13,value.HasValue?Ivory:Dim,true,Center);
      if(i==1&&factor<.91f){
        LabelAt(g,"시스템",x-33,508,66,16,11.3f,Dim,false,Center);
        LabelAt(g,"RAM",x-33,523,66,16,11.3f,Dim,false,Center);
      }else LabelAt(g,usage[i],x-33,509,66,26,i==1?11.8f:13,Dim,false,Center);
    }
  }
  void Metric(Graphics g,int index,bool hot){
    var data=view.Data;
    string text=index==3?BudgetMetric:runtime.Info[index];
    bool pending=savedState.Pending(fields[index]);
    if(index==2){
      if(hot)PanelAt(g,245,288,124,37,Color.FromArgb(173,27,39,46),Color.FromArgb(90,Sand),10);
      string value="경험치 "+text+"  ›";
      LabelAt(g,value,252,287,113,pending?22:39,value.Length>12?13:15,hot||pending?Ui.Gold:Sand,true);
      if(pending)LabelAt(g,savedState.Unknown?"저장값":"재실행 대기",252,307,113,17,11,Ui.Gold);
      return;
    }
    int y=index==3?589:628;
    Level level=index==3?view.Bot:view.AI;
    Color ink=Health.Ink(level);
    var icon=index==3?"bot":"chat";
    string shortTag=index==3?Health.Label(level):
      data.Model==ModelState.Stopped?"대기":data.Model==ModelState.Off?"":level==Level.High?"경고":
      data.Model==ModelState.Changed?"재시작":data.Model==ModelState.Unknown?"확인 불가":
      data.Model==ModelState.Loaded&&level==Level.Good?"로드 완료":Health.Label(level);
    if(shortTag!=""&&!text.StartsWith("확인"))text+=" · "+shortTag;
    if(pending)text=(index==3?BudgetMetric:runtime.Info[index])+" · "+(savedState.Unknown?"저장값":"재실행 대기");
    PanelAt(g,1026,y,256,35,hot?Color.FromArgb(45,Sand):Color.FromArgb(20,201,207,206),hot?Sand:Color.FromArgb(41,201,207,206),12);
    Ui.Glyph(g,icon,X(1036),Y(y+9),S(17),hot?Ivory:Sand);
    LabelAt(g,metrics[index],1061,y,77,35,14,level==Level.High?Ui.Red:Ivory,true);
    Ui.Dot(g,X(1146),Y(y+17),ink);
    LabelAt(g,text,1157,y,106,35,text.Length>11?11.8f:13f,pending&&level!=Level.High?Ui.Gold:ink,true,End);
    LabelAt(g,"›",1266,y-1,14,35,15,hot?Ui.Gold:Dim,false,Center);
  }
}
