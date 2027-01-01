using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Studio {
  protected sealed class InstallRow {
    internal Panel Panel;
    internal Label State,Path;
    internal Btn Install,Select;
  }
  protected InstallRow Card(Panel container,int top,bool server,Action create,Action select){
    var row=new InstallRow();
    row.Panel=Box(container,0,top,780,96,Design.Card);
    row.Panel.Paint+=(s,e)=>Ui.Glyph(e.Graphics,server?"db":"pc",14,12,23,Interior.Gold);
    string title=server?"게임 서버":"게임 클라이언트";
    L(row.Panel,server?"서버 받기":"게임 받기",43,4,97,39,19,Ui.White,true);
    row.State=Badge(row.Panel,139,6,113,34,13);
    row.Install=B(row.Panel,server?"서버 설치":"클라이언트 설치","get",2,476,5,157,38,create,14);
    row.Select=B(row.Panel,"폴더 선택","folder",2,639,5,129,38,select,14);
    row.Select.Name=server?"serverFolder":"clientFolder";
    row.Select.AccessibleName=title+" 폴더 선택";
    var pathBand=Box(row.Panel,46,45,720,43,Interior.Well);
    row.Path=PathLabel(pathBand,null,"",6,0,707,43);
    row.Path.AccessibleName=title+" 경로";
    Tips.SetToolTip(row.Install,(server?"새 폴더에 서버와 한글 패치를 설치합니다.":"게임을 설치하고 GM 미니바, 봇 대화, 봇 제어를 자동으로 받습니다.")+"\n새 설치에는 여유 공간이 50 GB 이상 필요합니다.");
    Tips.SetToolTip(row.Select,server?"기존 MOPPREMIUM 또는 서버 7z 파일이 있는 폴더를 선택하세요.":"빌드 18414 게임 실행 파일과 Data 폴더가 있는 위치를 선택하세요.");
    return row;
  }
  protected void ShowPresence(InstallRow row,Present state){
    row.State.Text=InstallState.Text(state);
    row.State.ForeColor=InstallState.Ink(state);
  }
  protected void RenderFolder(Label l,string folder,string empty){
    string cache=(folder??"")+"\n"+empty+"\n"+l.Width;
    if(cache==l.Tag as string)return;
    l.Tag=cache;
    SetPath(l,folder,empty);
    if(!string.IsNullOrWhiteSpace(folder))l.ForeColor=Design.Sub;
    if(string.IsNullOrWhiteSpace(folder))return;
    // Keep both ends visible, and show the complete path on two lines whenever it fits.
    if(l.Text==folder)return;
    Func<string,bool> fits=value=>TextRenderer.MeasureText(value,l.Font).Width<l.Width-5;
    int at=folder.Select((ch,i)=>ch=='\\'?i:-1).Where(i=>i>2)
      .OrderBy(i=>Math.Abs(i-folder.Length/2)).FirstOrDefault(i=>fits(folder.Substring(0,i+1))&&fits(folder.Substring(i+1)));
    if(at>0)l.Text=folder.Substring(0,at+1)+"\r\n"+folder.Substring(at+1);
  }
  protected string PickLocation(bool server,string current){
    return Folder(server?"기존 MOPPREMIUM 또는 서버 7z 파일이 있는 폴더를 선택하세요.":"32비트 Wow.exe와 Data가 있는 폴더를 선택하세요.",current);
  }
  protected async Task<string> ResolveFolder(bool server,string path,WorkReport w){
    string[] found=await Task.Run(()=>Discovery.InFolder(server,path,w));
    w.Check();
    return PickList(found,server?"연결할 서버를 선택하세요":"연결할 클라이언트를 선택하세요");
  }
}
static partial class Discovery {
  internal static string[] InFolder(bool server,string dir,WorkReport w){
    w.Check();
    if(!Directory.Exists(dir))return new string[0];
    string path=SafeFiles.Full(dir);
    string immediate=server?Normalize(path):ClientAt(path);
    if(!server&&immediate==null){
      if(Path.GetFileName(path).Equals("Data",SafeFiles.Ci)){
        path=Path.GetDirectoryName(path);
        immediate=ClientAt(path);
      }
      if(immediate==null&&(GameFolder(path)||Directory.Exists(Path.Combine(path,"Data"))))
        throw new InvalidDataException(MissingGameExe);
    }
    if(immediate==null)return Scan(!server,path,w);
    if(server)ServerFiles.RequireBase(immediate,false);
    return new[]{immediate};
  }
}
