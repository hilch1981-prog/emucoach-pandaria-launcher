using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Reflection;
using System.Windows.Forms;

namespace ChatOverlay {
    // The supplied mock-up is a texture atlas. Only the unlettered strips,
    // ornaments, button base and scrollbar are used. Text is always live.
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
        internal static void Frame(Graphics g,int w,int h,bool closed){
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            Piece(g,0,0,w,56,824,109,106,126);
            Piece(g,0,0,w,12,199,109,692,26);
            Piece(g,0,49,w,9,97,218,910,20);
            if(!closed){
                Piece(g,0,56,14,h-56,39,240,32,350);
                Piece(g,w-14,56,14,h-56,1081,240,32,350);
                Piece(g,13,h-68,w-26,63,236,649,537,57);
                Piece(g,13,h-69,w-26,11,154,609,691,22);
                Piece(g,0,h-14,w,14,195,733,741,32);
                Piece(g,0,h-56,19,56,39,642,42,123);
                Piece(g,0,h-18,60,18,39,727,125,38);
                Piece(g,w-19,h-56,19,56,1071,642,42,123);
                Piece(g,w-60,h-18,60,18,989,727,124,38);
            }
            // Avoid the reference caption inside each corner.
            Piece(g,0,0,57,22,38,107,124,48);
            Piece(g,0,0,24,56,38,107,53,124);
            Piece(g,w-57,0,57,22,990,107,124,48);
            Piece(g,w-24,0,24,56,1061,107,53,124);
        }
        internal static void Input(Graphics g,int w,int h){
            Piece(g,20,h-59,w-128,43,82,630,793,96);
        }
        internal static void GoldButton(Graphics g,int w,int h){
            // Split around the original lettering to keep the button localizable.
            int mid=w/2;
            Piece(g,0,0,mid,h,884,632,53,93);
            Piece(g,mid,0,w-mid,h,1021,632,56,93);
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
        internal bool Lamp;
        protected override void OnPaint(PaintEventArgs e){
            var r=ClientRectangle;
            if(Lamp && Text.StartsWith("접속 ")){
                var g=e.Graphics;
                g.SmoothingMode=SmoothingMode.AntiAlias;
                int y=r.Height/2-6;
                g.FillEllipse(Brushes.Black,2,y+1,14,14);
                using(var b=new LinearGradientBrush(new Rectangle(1,y,14,14),Color.FromArgb(127,238,102),Color.FromArgb(23,128,36),90f))
                    g.FillEllipse(b,1,y,13,13);
                g.DrawEllipse(Pens.LightGreen,1,y,13,13);
                r.X+=15;r.Width-=15;
            }
            Bronze.Shadow(e.Graphics,Text,Font,ForeColor,r);
        }
    }
    sealed class BronzeGrip : Panel {
        internal BronzeGrip(){SetStyle(ControlStyles.SupportsTransparentBackColor,true);BackColor=Color.Transparent;}
    }
    sealed class BronzeScroll : Control {
        readonly RichTextBox box;
        readonly Timer timer=new Timer{Interval=135};
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr h,int m,IntPtr w,IntPtr l);
        int first,total,visible,dy,repeat;
        bool moving;
        internal BronzeScroll(RichTextBox text){
            box=text;DoubleBuffered=true;Cursor=Cursors.Hand;AccessibleName="대화 스크롤";
            box.VScroll+=delegate{Invalidate();};
            box.TextChanged+=delegate{Invalidate();};
            box.Resize+=delegate{Invalidate();};
            timer.Tick+=delegate{if(Capture)ScrollBy(repeat);else timer.Stop();};
        }
        Rectangle Thumb(){
            int n=box.TextLength;
            total=Math.Max(1,box.GetLineFromCharIndex(n)+1);
            first=(int)SendMessage(box.Handle,0xce,IntPtr.Zero,IntPtr.Zero);
            visible=Math.Max(1,box.Height/(box.Font.Height+2));
            int track=Math.Max(12,Height-42);
            int length=Math.Min(track,Math.Max(22,track*visible/Math.Max(visible,total)));
            return new Rectangle(2,21+(track-length)*Math.Min(first,Math.Max(0,total-visible))/Math.Max(1,total-visible),Width-4,length);
        }
        internal void ScrollBy(int lines){
            SendMessage(box.Handle,0xb6,IntPtr.Zero,new IntPtr(lines));Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;var t=Thumb();
            Bronze.Piece(g,0,0,Width,Height,1027,412,49,147);
            Bronze.Piece(g,0,0,Width,21,1027,239,49,43);
            Bronze.Piece(g,0,Height-21,Width,21,1027,570,49,42);
            Bronze.Piece(g,t.X,t.Y,t.Width,t.Height,1033,284,39,128);
        }
        protected override void OnMouseDown(MouseEventArgs e){
            if(e.Button!=MouseButtons.Left)return;
            var t=Thumb();Capture=true;
            if(t.Contains(e.Location)){moving=true;dy=e.Y-t.Top;}
            else{
                repeat=e.Y<21?-1:e.Y>Height-21?1:e.Y<t.Top?-visible:visible;
                ScrollBy(repeat);timer.Start();
            }
        }
        protected override void OnMouseMove(MouseEventArgs e){
            if(!moving||!Capture)return;
            var t=Thumb();
            int range=Height-42-t.Height;
            if(range>0)ScrollBy((Math.Max(0,Math.Min(range,e.Y-dy-21))*(total-visible)+range/2)/range-first);
        }
        protected override void OnMouseWheel(MouseEventArgs e){ScrollBy(-3*Math.Sign(e.Delta));}
        protected override void OnMouseCaptureChanged(EventArgs e){moving=false;timer.Stop();base.OnMouseCaptureChanged(e);}
        protected override void Dispose(bool disposing){if(disposing)timer.Dispose();base.Dispose(disposing);}
    }
}
