using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

// The work area is replaced with a status view during operations so that disabled labels stay readable.
sealed class ActivityView : Control {
  readonly Stopwatch elapsed=Stopwatch.StartNew();
  readonly Timer timer=new Timer{Interval=800};
  readonly List<string> history=new List<string>();
  readonly List<string> times=new List<string>();
  int percent;
  string title="준비하고 있습니다.",mode="진행 상황",key;
  internal ActivityView() {
    SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint,true);
    BackColor=Design.Canvas;AccessibleName="작업 진행 상황";
    timer.Tick+=(s,e)=>Invalidate();
    VisibleChanged+=(s,e)=>{if(Visible)timer.Start();else timer.Stop();};
    Disposed+=(s,e)=>timer.Dispose();
  }
  static string Clock(TimeSpan t) {return ((int)t.TotalMinutes).ToString("00")+":"+t.Seconds.ToString("00");}
  internal void Reset(string stage) {
    elapsed.Restart();history.Clear();times.Clear();mode=stage;key=null;title="파일과 설치 경로를 확인합니다.";percent=-1;Invalidate();
  }
  internal void UpdateStep(string message,int n) {
    var text=message.Trim();
    string k=text.Split(new[]{"    "},StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()??text;
    if(k.StartsWith("한국어 게임 자료  ·  "))k="한국어 게임 자료 복사";
    if(k.StartsWith("보유한 한국어 파일 확인"))k="보유한 한국어 자료 검사";
    if(k.StartsWith("캐릭터 저장"))k=k.Split(new[]{ "  ·  " },StringSplitOptions.None)[0];
    if(k!=key && !string.IsNullOrEmpty(k)){
      history.Insert(0,k);times.Insert(0,Clock(elapsed.Elapsed));
      if(history.Count>5){history.RemoveAt(5);times.RemoveAt(5);}
      key=k;
    }
    title=text;percent=n;
    AccessibleDescription=message;
    Invalidate();
  }
  protected override void OnPaint(PaintEventArgs e) {
    var g=e.Graphics;Interior.Below(g,this);g.SmoothingMode=SmoothingMode.AntiAlias;
    Design.Shape(g,new RectangleF(.5f,.5f,Width-2,154),Color.FromArgb(233,25,36,40),Interior.Edge,17);
    Design.Shape(g,new RectangleF(.5f,167,Width-2,Height-169),Color.FromArgb(218,18,29,33),Interior.Edge,17);
    Ui.Glyph(g,"check",25,22,22,Ui.Gold);
    Ui.T(g,mode,58,15,503,36,16,Ui.Gold,true);
    Ui.T(g,"경과 시간    "+Clock(elapsed.Elapsed),Width-212,15,185,36,14,Ui.Quiet,true,TextFormatFlags.Right);
    Ui.T(g,title,24,52,Width-149,43,20,Ui.White,true);
    Ui.T(g,percent<0?"진행 중":percent+"%",Width-122,50,97,44,20,Ui.Teal,true,TextFormatFlags.Right);
    int total=Width-54;
    Design.Shape(g,new RectangleF(26,114,total,8),Design.Line,Design.Line,8);
    int fill=percent<0?140:(int)(total*(percent/100d));
    if(fill>8) {
      float x=percent<0?(float)((1.0+Math.Sin(elapsed.Elapsed.TotalSeconds*1.6))*(total-fill)/2):0;
      Design.Shape(g,new RectangleF(26+x,114,fill,8),Ui.Teal,Ui.Teal,8);
    }
    Ui.T(g,"최근 작업",15,174,230,35,18,Ui.White,true);
    Ui.T(g,"가장 최근 단계가 위에 표시됩니다.",Width-345,174,329,35,14,Ui.Quiet,false,TextFormatFlags.Right);
    for(int i=0;i<history.Count;i++){
      int y=218+i*40;
      Ui.Rule(g,11,y,Width-12,y,Design.Line);
      Ui.Dot(g,13,y+20,history[i].StartsWith("작업 중단",StringComparison.Ordinal)?Ui.Red:i==0?Ui.Teal:Ui.Quiet);
      Ui.T(g,times[i],34,y+1,78,38,14,Ui.Quiet,false,TextFormatFlags.Left,"Consolas");
      Ui.T(g,history[i],113,y,Width-120,40,15,i==0?Ui.White:Design.Sub,i==0);
    }
  }
}

static class ModelLog {
  internal static bool Loaded(ServerRuntime rt){
    return rt.World.Ready&&new LiveWorld(rt).InspectModel()==ModelState.Loaded;
  }
  internal static ModelState Read(string path,DateTime since){
    try{
      if(!File.Exists(path)||File.GetLastWriteTimeUtc(path)<since.ToUniversalTime().AddSeconds(-2))return ModelState.Unknown;
      using(var fs=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
      using(var r=new StreamReader(fs,System.Text.Encoding.UTF8,true))return Parse(r);
    }catch(IOException){}catch(UnauthorizedAccessException){}
    return ModelState.Unknown;
  }
  internal static ModelState Parse(TextReader input){
    bool selected=false,oom=false,video=false;
    ModelState result=ModelState.Unknown;
    string line;
    int remaining=4*1024*1024;
    while(remaining>0&&(line=input.ReadLine())!=null){
      remaining-=line.Length+1;
      if(line.IndexOf("World initialized in ",StringComparison.OrdinalIgnoreCase)>=0)break;
      string l=line.ToLowerInvariant();
      if(l.Contains("using configuration file ")||l.Contains("model name from config:")){
        selected=false;oom=video=false;result=ModelState.Unknown;
      }
      if(l.Contains(Core.Model.ToLowerInvariant())&&(l.Contains("model")||l.Contains("llm")))selected=true;
      if(!selected)continue;
      if(l.Contains("embedded llm initialized successfully with model: "+Core.Model.ToLowerInvariant())){
        result=ModelState.Loaded;oom=video=false;continue;
      }
      if(result==ModelState.Loaded)continue;
      if(l.Contains("out of memory")||l.Contains("not enough memory")||l.Contains("insufficient memory")||l.Contains("insufficient vram")||l.Contains("out of video memory")){
        oom=true;
        if(l.Contains("cuda")||l.Contains("gpu")||l.Contains("vram")||l.Contains("video memory"))video=true;
      }
      if(l.Contains("failed to load model")||l.Contains("model load failed")||l.Contains("failed to initialize embedded llm")||
        l.Contains("embedded llm initialization failed")||l.Contains("ai model not found")||l.Contains("failed to load ai model"))
        result=video?ModelState.VideoMemoryError:oom?ModelState.MemoryError:ModelState.Error;
    }
    return result;
  }
}
