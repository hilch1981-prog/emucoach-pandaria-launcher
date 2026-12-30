using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

sealed class DashboardButton:Button {
  internal Action<Graphics,bool> PaintContent;
  bool hot,down;
  internal DashboardButton(string text,Rectangle bounds,Action click){
    Name=text;AccessibleName=text;Bounds=bounds;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;
    Cursor=Cursors.Hand;TabStop=true;
    SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.Opaque,true);
    Click+=(s,e)=>click();
  }
  protected override void OnMouseEnter(EventArgs e){hot=true;Invalidate();base.OnMouseEnter(e);}
  protected override void OnMouseLeave(EventArgs e){hot=false;Invalidate();base.OnMouseLeave(e);}
  protected override void OnMouseDown(MouseEventArgs e){down=e.Button==MouseButtons.Left;Invalidate();base.OnMouseDown(e);}
  protected override void OnMouseUp(MouseEventArgs e){down=false;Invalidate();base.OnMouseUp(e);}
  protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)down=false;Invalidate();base.OnMouseCaptureChanged(e);}
  protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
  protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);down=false;Invalidate();}
  protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Space||e.KeyCode==Keys.Enter){down=true;Refresh();}base.OnKeyDown(e);}
  protected override void OnKeyUp(KeyEventArgs e){down=false;Invalidate();base.OnKeyUp(e);}
  protected override void OnPaint(PaintEventArgs e){
    var main=Parent as Main;
    if(main==null||main.Back==null)return;
    var g=e.Graphics;
    g.DrawImage(main.Back,ClientRectangle,Bounds,GraphicsUnit.Pixel);
    g.SmoothingMode=SmoothingMode.AntiAlias;
    bool focused=Focused&&ShowFocusCues;
    var save=g.Save();g.TranslateTransform(-Left,-Top);
    if(PaintContent!=null)PaintContent(g,hot||focused);
    g.Restore(save);
    if(down&&Enabled)using(var b=new SolidBrush(Color.FromArgb(45,Ui.Accent)))g.FillRectangle(b,ClientRectangle);
    if(focused)Design.FocusRing(g,new RectangleF(2,2,Width-5,Height-5),false);
  }
}

partial class Main {
  MonitorLoop monitor;
  readonly SavedWorldState savedState=new SavedWorldState();
  readonly string[] fields={"GameType","MaxPlayerLevel","Rate.XP.Kill","PlayerBots.PlayerbotAmount",Kanana.Flag};
  DateTime configWritten;
  void CheckConfigFile(){
    try{
      var d=System.IO.File.GetLastWriteTimeUtc(runtime.WorldConf);
      if(d!=configWritten){
        if(configWritten!=DateTime.MinValue&&phase==0&&!releaseWriting)runtime.Reload(false);
        else if(configWritten!=DateTime.MinValue)return;
        configWritten=d;
      }
    }catch{configWritten=DateTime.MinValue;}
  }
  Health view=new Health(new LoadSample{CpuPending=true,GpuPending=true});
  readonly DashboardButton[] links=new DashboardButton[6];
  DashboardButton healthCard;
  readonly string[] usage={"CPU","시스템 RAM","GPU","VRAM"};
  void LiveControls(){
    foreach(int id in new[]{2,3,4}){
      int k=id;
      string key=k==2?"Rate.XP.Kill":k==3?"@bots":Kanana.Flag;
      var target=new DashboardButton(metrics[k]+" 변경",Rectangle.Empty,()=>OpenTarget(3,key));
      target.PaintContent=(g,hot)=>Metric(g,k,hot);
      Controls.Add(target);links[k]=target;
    }
    links[5]=new DashboardButton("지역별 봇 배치",Rectangle.Empty,()=>OpenTarget(3,"@placement"));
    links[5].PaintContent=DrawRegions;Controls.Add(links[5]);
    tips.SetToolTip(links[5],"실제 접속한 봇의 얼라이언스·호드 인원과 지역별 배치를 봅니다.");
    healthCard=new DashboardButton("부하와 AI 측정 기준",Rectangle.Empty,ShowLoadGuide);
    healthCard.PaintContent=PaintLoad;
    Controls.Add(healthCard);
    tips.SetToolTip(healthCard,"현재 수치, 측정 방법과 주의 기준을 봅니다.");
    Shown+=(s,e)=>StartMonitor();
    Disposed+=(s,e)=>{if(monitor!=null)monitor.Dispose();};
  }
  void StartMonitor(){
    if(monitor==null)monitor=new MonitorLoop();
    UpdateMonitor();
  }
  void UpdateMonitor(){
    savedState.Refresh(runtime);
    var target=new LiveWorld(runtime,savedState);
    var h=monitor==null?null:monitor.Last;
    if(monitor!=null)TrackFieldLayout();
    if(monitor!=null)monitor.Context=new MeterPoint(runtime,target,savedState,FieldSample,client,light,ActiveLayout,OnlineBudget);
    bool stale=h!=null&&LoadSampler.Now-h.Data.At>7;
    if(h==null||stale||!target.Same(h.Data.World)){
      h=new Health(new LoadSample{CpuPending=!stale,GpuPending=!stale,Model=target.Enabled=="0"?ModelState.Off:
        target.Enabled!="1"?ModelState.Unknown:target.Stopped?ModelState.Stopped:stale?ModelState.Unknown:ModelState.Checking});
      if(stale)h.Pc=h.Memory=h.Server=Level.Unknown;
      if(target.Stopped)h.Server=Level.Idle;
    }
    view=h;
    ObserveLoad(h);
    if(healthCard==null)return;
    healthCard.AccessibleDescription=h.Headline+"  "+h.Evidence+"  "+h.ModelLine;
    healthCard.Invalidate();
    var people=OnlineSample;
    if(people.Off||people.Unverified||!GameOnline)FieldMonitor.Clear();
    else FieldMonitor.Observe(people,DateTime.UtcNow,false);
    links[5].AccessibleDescription=FactionText(false);links[5].Invalidate();
    if(currentHub!=null)currentHub.PulseFields();
    foreach(int i in new[]{2,3,4}){
      var button=links[i];
      string detail=metrics[i]+"  "+runtime.Info[i]+(savedState.Pending(fields[i])?(savedState.Unknown?"  ·  저장값만 확인, 현재 적용 미확인":"  ·  저장값, 재실행 대기"):"")+(i==3?"  ·  "+Health.Label(h.Bot)+"  ·  "+h.Evidence:i==4?"  ·  "+h.ModelLine:"");
      if(i==3){
        var now=BotLive.From(FieldSample,DateTime.UtcNow);var budget=OnlineBudget;
        detail=(now==null?OnlineBots:now.Text)+"\n"+(budget==null?"저장 배치는 인원 설정에서 확인하세요.":budget.Summary)+
          "\n현재 부하   "+Health.Label(h.Bot)+"  ·  "+h.Evidence;
      }
      if(button.AccessibleDescription!=detail){
        button.AccessibleDescription=detail;
        tips.SetToolTip(button,detail+(i==3?"\n눌러서 세 종류의 인원이나 유저 위치 우선 배치를 조정합니다.":"\n누르면 월드 설정에서 조정합니다. 저장 전에는 바뀌지 않습니다."));
      }
      button.Invalidate();
    }
  }
  void ShowLoadGuide(){
    if(phase!=0||opening||hubOpen||releaseWriting||switching||prompting)return;
    var h=view;var s=h.Data;
    var t=new StringBuilder();
    t.AppendLine("측정 당시 상태   ·   "+h.Headline).AppendLine(h.Evidence).AppendLine();
    t.AppendLine("접속이 느리면 F5 → 월드 지연 조회에서 실제 서버의 갱신 간격과 평균 처리 시간을 확인하세요.").AppendLine();
    t.AppendLine("PC 전체");
    t.AppendLine("CPU "+Health.Percent(s.Cpu,s.CpuPending)+"    ·    시스템 RAM "+Health.Percent(s.Ram)+"   "+Health.Bytes(s.RamUsed)+" / "+Health.Bytes(s.RamTotal>0?(double?)s.RamTotal:null));
    t.AppendLine((s.Card??"GPU 확인 불가")+"   ·   "+Health.Percent(s.Gpu,s.GpuPending));
    t.AppendLine("전용 VRAM   "+Health.Bytes(s.VramUsed)+" / "+Health.Bytes(s.VramTotal>0?(double?)s.VramTotal:null)+"    ·    공유 사용량   "+Health.Bytes(s.SharedUsed));
    t.AppendLine("공유 한도   "+Health.Bytes(s.SharedLimit>0?(double?)s.SharedLimit:null)+"   ·   공유 메모리는 시스템 RAM을 사용합니다.");
    t.AppendLine("여러 GPU 중 전용 메모리가 가장 큰 장치에서 가장 바쁜 엔진을 봅니다. 이 장치가 AI를 실행한다고 가정하지 않습니다.").AppendLine();
    t.AppendLine("월드 프로세스와 AI");
    t.AppendLine(h.Server==Level.Idle?"서버 꺼짐":"전체 CPU 중 "+Health.Percent(s.WorldCpu,s.WorldPending)+"    ·    물리 RAM 중 "+Health.Percent(s.WorldRam,s.WorldPending));
    t.AppendLine(h.ModelLine);
    t.AppendLine("현재 모델은 카나나 1.5 2.1B Q4_K_M입니다. 파일 크기 "+Health.Bytes(Package.Model.Bytes)+"는 최소 VRAM 요구량을 뜻하지 않습니다. 전용 메모리가 매우 높으면 모델을 불러올 여유가 부족할 수 있습니다.");
    t.AppendLine("현재 월드 로그에서 이 모델의 초기화 결과를 확인합니다. 로드 성공만으로 응답 속도나 GPU 사용 여부는 알 수 없습니다.").AppendLine();
    t.AppendLine("표시 기준   ·   약 2초 간격으로 측정");
    t.AppendLine("초록   충분한 측정값이 약 10초 이상 쌓였고 현재 중간 기준 미만입니다.");
    t.AppendLine("노랑   같은 항목이 15초 이상 높은 경우입니다. PC CPU 70%, RAM·GPU·VRAM 75%부터입니다.");
    t.AppendLine("빨강   같은 항목이 30초 이상 높은 경우입니다. PC CPU·RAM·VRAM 90%, GPU 95%부터입니다.");
    t.AppendLine("월드는 전체 CPU의 45% / 70% 또는 물리 RAM의 35% / 50% 이상입니다. RAM은 PC 전체도 각각 75% / 90% 이상일 때만 경고합니다.");
    t.AppendLine("회색   확인 중, 측정 불가 또는 서버 대기입니다. AI 초기화 실패는 부하와 별개로 빨간색으로 표시합니다.").AppendLine();
    t.AppendLine("봇 옆 색상은 현재 부하 표시입니다. 봇이 원인인지, 몇 명이 적정한지, 다른 설정에서 구동 가능한지는 판단하지 않습니다. 필요하면 봇 설정에서 인원을, 월드 설정에서 AI 대화를 직접 조정하세요. 자동으로 변경하지 않습니다.");
    using(var dlg=new Review("현재 부하와 측정 기준","카드를 누른 시점의 측정값입니다. 지연 시간이나 게임 성능을 보장하지 않습니다.",t.ToString(),null,null))dlg.ShowDialog(this);
  }
}
