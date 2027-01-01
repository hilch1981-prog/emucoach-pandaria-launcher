using System;
using System.Drawing;
using System.Windows.Forms;

// Keep the existing forms' validation, focus, modal confirmations and cleanup.
// Only one page owns the body at once. Navigation goes through FormClosing,
// including when the main close button or a keyboard shortcut is used.
partial class Main {
  sealed class PageSurface:Panel {
    internal PageSurface(){
      BackColor=Interior.Deep;AutoScroll=true;TabStop=false;
      SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);
    }
    protected override Point ScrollToControl(Control c){
      if(ClientRectangle.Contains(RectangleToClient(c.RectangleToScreen(c.ClientRectangle))))return DisplayRectangle.Location;
      return base.ScrollToControl(c);
    }
  }
  PageSurface body;
  Form currentPage;
  Btn activePage;
  bool adjustingPage,leavingApp;
  Size initialSheet;
  bool InTab {get{return currentPage!=null;}}
  bool LeavePage(){
    var f=currentPage;
    if(f==null)return !hubOpen;
    if(!f.IsDisposed&&!f.Disposing)f.Close();
    return currentPage==null&&!hubOpen;
  }
  bool Navigate(){
    if(prompting||phase!=0||opening||releaseWriting||switching||!Enabled)return false;
    return LeavePage()&&!switching&&!leavingApp&&!IsDisposed&&Enabled;
  }
  void AccentPage(Btn entry){
    activePage=entry;
    foreach(var b in new[]{bCommunity,bHome,bHub,bAccount,bMap,bCheck,bGuide,bUpdates}){
      bool on=b==(activePage??bHome);
      b.AccessibleDescription=on?"현재 탭":"탭 열기";
      b.Invalidate();
    }
    bUpdates.AccessibleDescription=updateNotice.Text;
  }
  void HomeVisibility(bool show){
    scene.Visible=show;healthCard.Visible=show;
    foreach(var c in links)if(c!=null)c.Visible=show;
    bGame.Visible=show;
    foreach(Control c in Controls)if(c.Tag as string=="home-only")c.Visible=show;
    if(!show)bStop.Visible=bServer.Visible=false;
    else Buttons();
  }
  void FitPage(){
    if(adjustingPage||!InTab||body==null||currentPage.IsDisposed||WindowState==FormWindowState.Minimized)return;
    adjustingPage=true;
    var page=currentPage;
    try{
      var top=Y(111);
      body.Bounds=new Rectangle(0,top,ClientSize.Width,Math.Max(1,ClientSize.Height-top));
      var studio=page as Studio;
      var hub=page as Hub;
      int mw=hub!=null?794:studio!=null?initialSheet.Width:page is MapWin?990:850;
      // The map scrolls its own two lists. An outer vertical bar used to
      // scroll the selected list into view and hide the continent tabs.
      int mh=hub!=null?610:studio!=null?initialSheet.Height:450;
      int width=body.Width,height=body.Height;
      bool vert=height<mh,horz=width-(vert?SystemInformation.VerticalScrollBarWidth:0)<mw;
      if(horz)height-=SystemInformation.HorizontalScrollBarHeight;
      if(height<mh)width-=SystemInformation.VerticalScrollBarWidth;
      int w=Math.Max(mw,width),h=Math.Max(mh,height);
      body.AutoScrollPosition=Point.Empty;
      page.SuspendLayout();
      try{
        page.Bounds=new Rectangle(0,0,w,h);
        if(hub!=null)hub.ArrangeInside();
        else if(studio!=null)studio.CenterSheet(initialSheet);
      }finally{page.ResumeLayout(true);}
      body.AutoScrollMinSize=new Size(w,h);
      page.Invalidate(true);
    }finally{adjustingPage=false;}
  }
  void ShowTab(Form f,Btn nav,Action after=null){
    if(InTab){f.Dispose();return;}
    CancelAudit();
    if(body==null){
      body=new PageSurface{Name="launcherBody",AccessibleName="런처 본문"};
      Controls.Add(body);
    }
    initialSheet=f.ClientSize;
    f.StartPosition=FormStartPosition.Manual;
    f.MinimumSize=Size.Empty;f.MaximumSize=Size.Empty;
    f.ShowInTaskbar=false;f.TopLevel=false;f.FormBorderStyle=FormBorderStyle.None;
    f.ClientSize=initialSheet;f.KeyPreview=true;
    f.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape&&!(f is Studio)&&!(f is DiagnosticsWin)){e.SuppressKeyPress=true;f.Close();}};
    var account=f as AccountDialog;
    EventHandler conceal=(s,e)=>{if(account!=null&&!account.IsDisposed)account.Conceal();};
    if(account!=null)Deactivate+=conceal;
    f.FormClosed+=(s,e)=>{
      if(account!=null)Deactivate-=conceal;
      if(currentPage!=f)return;
      currentHub=null;currentPage=null;hubOpen=false;
      if(leavingApp||IsDisposed||Disposing)return;
      body.Visible=false;body.Controls.Remove(f);body.AutoScrollMinSize=Size.Empty;
      AccentPage(null);HomeVisibility(true);nextReleaseAttempt=DateTime.MinValue;
      if(nav.CanFocus)nav.Focus();
      UpdateMotion();Invalidate();
      if(after!=null)after();
    };
    try{
      hubOpen=true;currentPage=f;currentHub=f as Hub;
      body.SuspendLayout();
      try{
        body.Visible=false;body.Controls.Add(f);body.BringToFront();
        UpdateMotion();HomeVisibility(false);AccentPage(nav);FitPage();
        f.Show();body.Visible=true;
      }finally{body.ResumeLayout(true);}
      if(!f.IsDisposed&&!f.ContainsFocus)f.SelectNextControl(null,true,true,true,false);
    }catch{
      if(account!=null)Deactivate-=conceal;
      if(currentPage==f){
        currentHub=null;currentPage=null;hubOpen=false;body.Visible=false;
        body.Controls.Remove(f);AccentPage(null);HomeVisibility(true);UpdateMotion();
      }
      f.Dispose();throw;
    }
  }
  internal void PageTitle(Hub f,int id){
    if(f!=currentPage)return;
    AccentPage(id==3?bCheck:id==6?bUpdates:id==5?bGuide:bHub);
  }
  void ClosingBody(FormClosingEventArgs e){
    if(!InTab||e.CloseReason!=CloseReason.UserClosing)return;
    leavingApp=true;
    try{if(!LeavePage())e.Cancel=true;}
    finally{if(e.Cancel)leavingApp=false;}
  }
}

partial class Studio {
  Point centerOffset;
  internal void CenterSheet(Size original){
    var offset=new Point((ClientSize.Width-original.Width)/2,(ClientSize.Height-original.Height)/2);
    int dx=offset.X-centerOffset.X,dy=offset.Y-centerOffset.Y;
    if(dx!=0||dy!=0)foreach(Control c in Controls)c.Location=new Point(c.Left+dx,c.Top+dy);
    centerOffset=offset;
  }
}

// Keep the bottom actions in view at 1280 x 720. Smaller screens can
// scroll the document, while the launcher's navigation bar stays fixed.
sealed partial class Hub {
  internal void ArrangeInside(){
    if(TopLevel||heading==null)return;
    int x=(ClientSize.Width-780)/2;
    int y=(ClientSize.Height-610)/2;
    bool compact=ClientSize.Height<682;
    int gap=compact?0:31;
    y-=gap/2;
    int top=y+47+gap;
    bool wide=page==3&&(showCatalogue||botsOnly)&&!Busy;
    int extra=wide?Math.Min(240,Math.Max(0,ClientSize.Height-652)):0;
    y-=extra/2;top-=extra/2;
    int regionSpace=wide&&botsOnly&&!showCatalogue&&draft.Count==0&&!manualModel?46:0;
    int foot=top+(easy?506:436)+extra+regionSpace;
    int inner=wide?Math.Max(780,Math.Min(1260,ClientSize.Width-48)):780;
    int edge=(ClientSize.Width-inner)/2;
    guide.Visible=page==4||page==5;
    if(page==3)x=edge;
    bool shifted=page==3&&Visible&&panels[3].Location!=new Point(x,top);
    heading.Bounds=new Rectangle(x,y,176,45);
    if(heading.Font.Size!=24)heading.Font=Ui.F(24,true);
    subhead.Bounds=new Rectangle(x+(compact?173:0),y+(compact?1:40),compact?466:640,compact?44:29);
    if(subhead.Font.Size!=(compact?13:14))subhead.Font=Ui.F(compact?13:14);
    guide.Bounds=new Rectangle(x+650,y+3,130,39);
    foreach(var p in panels)p.Location=new Point(x,top);
    if(easyPage!=null)easyPage.Location=new Point(x,top);
    Activity.Location=new Point(x,top);
    divider.Location=new Point(x,foot);
    footerOptions.Location=new Point(x,foot+1);
    int buttons=foot+(easy?2:48)-regionSpace;
    MessageLine.Bounds=new Rectangle(x,buttons+4,easy?(Busy?595:331):366,35);
    Meter.Bounds=new Rectangle(x,buttons+40,MessageLine.Width,4);
    apply.Bounds=new Rectangle(x+(easy?342:494),buttons,easy?151:174,48);
    if(easyStart!=null)easyStart.Bounds=new Rectangle(x+505,buttons,156,48);
    preview.Bounds=new Rectangle(x+378,buttons,107,48);
    CloseButton.Bounds=new Rectangle(x+677,buttons,103,48);
    if(page==3){
      panels[3].Bounds=new Rectangle(edge,top,inner,434+extra+regionSpace);
      if(resetWorld!=null&&reloadWorld!=null){
        reloadWorld.Left=inner-337;resetWorld.Left=inner-191;
      }
      if(catalogue!=null)LayoutCatalogue();
      if(botsOnly){
        SizeFields();
        if(!Busy)apply.Visible=preview.Visible=footerOptions.Visible=regionSpace==0;
      }
      divider.Width=inner;
      footerOptions.Width=inner;
      selectionInfo.Width=inner-2;
      apply.Left=edge+inner-286;CloseButton.Left=edge+inner-103;preview.Left=edge+inner-402;
      MessageLine.Width=Meter.Width=inner-414;
      Activity.Left=(ClientSize.Width-780)/2;
      subhead.Width=compact?inner-178:inner;
      // WinForms copies child pixels when a panel moves. The custom controls
      // paint an absolute crop of the room, so those pixels have a new origin.
      if(shifted){
        foreach(Control c in panels[3].Controls)if(c is Btn&&c.Visible)c.Invalidate();
        foreach(Control c in new Control[]{heading,subhead,footerOptions,MessageLine,preview,apply,CloseButton})
          if(c.Visible)c.Invalidate(true);
      }
    }else{
      divider.Width=780;footerOptions.Width=786;
    }
  }
}
