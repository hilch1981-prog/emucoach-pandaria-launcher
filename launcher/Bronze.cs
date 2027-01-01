using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Reflection;
using System.Windows.Forms;

namespace ChatOverlay {
    // Texture corners are retained for the minimized icon.
    static class Bronze {
        static readonly Bitmap texture=Load();
        static Bitmap Load(){
            using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("chat-art.png"))
            using(var b=new Bitmap(s))return new Bitmap(b);
        }
        internal static void Piece(Graphics g,int x,int y,int w,int h,int sx,int sy,int sw,int sh){
            if(w<=0||h<=0)return;
            g.DrawImage(texture,new Rectangle(x,y,w,h),sx,sy,sw,sh,GraphicsUnit.Pixel);
        }
        internal static void Rim(Graphics g,Rectangle r,bool active,bool tab){
            int x=r.Left,y=r.Top,a=r.Right-1,b=r.Bottom-1;
            if(a-x<10||b-y<10)return;
            var points=new[]{new Point(x,b),new Point(x,y+4),new Point(x+4,y),new Point(a-4,y),
                new Point(a,y+4),new Point(a,b)};
            if(!tab)points=new[]{new Point(x,y+4),new Point(x+4,y),new Point(a-4,y),new Point(a,y+4),
                new Point(a,b-4),new Point(a-4,b),new Point(x+4,b),new Point(x,b-4),new Point(x,y+4)};
            using(var fill=new LinearGradientBrush(r,active?Color.FromArgb(154,82,17):Color.FromArgb(17,17,17),
                    Color.Black,90f))g.FillPolygon(fill,points);
            using(var bevel=new Pen(active?Color.FromArgb(115,73,35):Color.FromArgb(51,51,49),3))
                g.DrawLines(bevel,points);
            using(var shine=new LinearGradientBrush(r,active?Color.FromArgb(255,227,167):Color.FromArgb(161,161,151),
                    active?Color.FromArgb(96,52,20):Color.FromArgb(64,64,64),90f))
            using(var p=new Pen(shine))g.DrawLines(p,points);
        }
        internal static void Input(Graphics g,Rectangle r){
            Rim(g,r,false,false);
            r.Inflate(-3,-3);
            g.DrawRectangle(Pens.DimGray,r.X,r.Y,r.Width-1,r.Height-1);
            foreach(int x in new[]{r.Left,r.Right-1})foreach(int y in new[]{r.Top,r.Bottom-1}){
                var gem=new[]{new Point(x-4,y),new Point(x,y-4),new Point(x+4,y),new Point(x,y+4)};
                g.FillPolygon(Brushes.Black,gem);g.DrawPolygon(Pens.Gray,gem);
                g.FillRectangle(Brushes.DimGray,x-1,y-1,3,3);
            }
        }
        internal static void Shadow(Graphics g,string text,Font font,Color color,Rectangle area){
            const TextFormatFlags flags=TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|
                TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine;
            var shadow=area;shadow.Offset(1,2);
            TextRenderer.DrawText(g,text,font,shadow,Color.FromArgb(22,14,4),flags);
            TextRenderer.DrawText(g,text,font,area,color,flags);
        }
    }
    sealed class BronzeLabel : Label {
        internal bool Lamp,Selected;
        protected override void OnPaint(PaintEventArgs e){
            var r=ClientRectangle;
            r.Inflate(-2,-2);
            Bronze.Rim(e.Graphics,r,Selected,true);
            r.Inflate(-4,0);
            if(Lamp && Text.StartsWith("접속 ")){
                var g=e.Graphics;
                g.SmoothingMode=SmoothingMode.AntiAlias;
                int y=r.Height/2-6;
                g.FillEllipse(Brushes.Black,r.X+3,y+1,14,14);
                using(var b=new LinearGradientBrush(new Rectangle(r.X+2,y,14,14),Color.FromArgb(127,238,102),Color.FromArgb(23,128,36),90f))
                    g.FillEllipse(b,r.X+2,y,13,13);
                g.DrawEllipse(Pens.LightGreen,r.X+2,y,13,13);
                r.X+=15;r.Width-=15;
            }
            Bronze.Shadow(e.Graphics,Text,Font,ForeColor,r);
        }
    }
    sealed class BronzeGrip : Panel {
        internal BronzeGrip(){SetStyle(ControlStyles.SupportsTransparentBackColor,true);BackColor=Color.Transparent;}
    }
}
