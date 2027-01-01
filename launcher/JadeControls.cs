using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ChatOverlay {
    sealed class JadeButton : Button {
        internal bool Active;
        internal string Icon;
        bool hover;
        internal JadeButton(string label,string icon=null){
            Text=label;Icon=icon;AccessibleName=label;
            FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Cursor=Cursors.Hand;
            SetStyle(ControlStyles.SupportsTransparentBackColor|ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|
                     ControlStyles.AllPaintingInWmPaint,true);
            BackColor=Color.FromArgb(51,43,32);ForeColor=Color.WhiteSmoke;
        }
        protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
        protected override void OnMouseLeave(EventArgs e){hover=false;Invalidate();base.OnMouseLeave(e);}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;
            if(Icon=="chat"||Icon=="up"||Icon=="down"||Icon=="latest"){
                g.Clear(Color.Black);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                Bronze.Rim(g,new Rectangle(2,2,Width-4,Height-4),hover&&Enabled,false);
                g.TranslateTransform(Width/2,Height/2);
                g.ScaleTransform(Width/34f,Height/34f);
                using(var b=new LinearGradientBrush(new Rectangle(-12,-10,24,22),
                    !Enabled?Color.DarkKhaki:hover?Color.LightYellow:Color.FromArgb(255,231,58),
                    !Enabled?Color.Olive:Color.FromArgb(183,119,0),90f)){
                    if(Icon=="chat"){
                        g.FillEllipse(b,-10,-8,20,13);
                        g.FillPolygon(b,new[]{new Point(-2,3),new Point(5,2),new Point(7,9)});
                    }else{
                        if(Icon=="up")g.ScaleTransform(1,-1);
                        if(Icon=="latest"){g.FillRectangle(b,-9,9,18,2);g.TranslateTransform(0,-3);}
                        g.FillPolygon(b,new[]{new Point(-5,-7),new Point(5,-7),new Point(5,-2),
                            new Point(10,-2),new Point(0,8),new Point(-10,-2),new Point(-5,-2)});
                    }
                }
                return;
            }
            var c=!Enabled?Color.Gray:Active||hover?Color.FromArgb(255,230,168):ForeColor;
            if(Icon==null||Active||hover)g.Clear(hover||Active?Color.FromArgb(89,66,39):BackColor);
            else g.Clear(Color.Black);
            bool symbol=Icon!=null&&!(Icon=="fold"&&Text!="−"&&Text!="+");
            if(Icon==null||Active||Focused&&ShowFocusCues){
                using(var line=new Pen(Active||Focused?Color.FromArgb(227,183,102):Color.FromArgb(132,103,64)))
                    g.DrawRectangle(line,0,0,Width-1,Height-1);
            }
            if(!symbol){
                TextRenderer.DrawText(g,Text,Font,ClientRectangle,c,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
                return;
            }
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TranslateTransform(Width/2,Height/2);
            using(var p=new Pen(c,Icon=="settings"?1.6f:2.9f)){
                p.StartCap=p.EndCap=LineCap.Round;
                switch(Icon){
                    case "lock":
                        p.Width=1.8f;
                        if(Active)g.DrawArc(p,-4,-8,8,9,180,180);
                        else g.DrawArc(p,-4,-8,9,9,165,165);
                        g.DrawLine(p,-4,-4,-4,-1);
                        if(Active)g.DrawLine(p,4,-4,4,-1);
                        using(var fill=new SolidBrush(c))g.FillRectangle(fill,-7,-2,14,10);
                        g.FillEllipse(Brushes.Black,-2,0,4,4);
                        g.FillRectangle(Brushes.Black,-1,3,2,3);
                        break;
                    case "users":
                        g.DrawEllipse(p,-6,-7,7,7);g.DrawArc(p,-9,2,13,10,186,168);
                        g.DrawArc(p,1,-6,6,6,-75,150);g.DrawArc(p,2,2,7,9,-80,76);break;
                    case "settings":
                        for(int i=0;i<3;i++){
                            int y=i*6-6,x=i==1?4:-3;
                            g.DrawLine(p,-8,y,x-3,y);g.DrawLine(p,x+3,y,8,y);g.DrawEllipse(p,x-2,y-2,4,4);
                        }break;
                    case "fold":
                        g.DrawLine(p,-6,0,6,0);if(Text=="+")g.DrawLine(p,0,-6,0,6);break;
                    case "close":g.DrawLine(p,-5,-5,5,5);g.DrawLine(p,-5,5,5,-5);break;
                }
            }
        }
    }
    sealed class JadeScale : Control {
        internal int Percent=95;
        internal int Minimum=55,Maximum=100,Step=5;
        internal Action<int> Changed;
        public JadeScale(){
            DoubleBuffered=true;Cursor=Cursors.Hand;AccessibleName="불투명도";TabStop=true;
            SetStyle(ControlStyles.Selectable,true);
        }
        protected override bool IsInputKey(Keys key){
            return key==Keys.Left||key==Keys.Right||base.IsInputKey(key);
        }
        protected override void OnKeyDown(KeyEventArgs e){
            if(e.KeyCode==Keys.Left||e.KeyCode==Keys.Right)Changed(Percent+(e.KeyCode==Keys.Left?-Step:Step));
            base.OnKeyDown(e);
        }
        void Slide(int x){
            Changed(Minimum+Step*(int)Math.Round((double)(Maximum-Minimum)/Step*(x-9)/Math.Max(1,Width-18)));
        }
        protected override void OnMouseDown(MouseEventArgs e){
            if(e.Button==MouseButtons.Left){Capture=true;Focus();Slide(e.X);}
            base.OnMouseDown(e);
        }
        protected override void OnMouseMove(MouseEventArgs e){
            if(Capture)Slide(e.X);
            base.OnMouseMove(e);
        }
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            int x=9+(Width-18)*(Percent-Minimum)/(Maximum-Minimum),y=Height/2;
            using(var p=new Pen(Color.FromArgb(88,75,61),4))g.DrawLine(p,9,y,Width-9,y);
            using(var p=new Pen(Color.FromArgb(215,157,69),4))g.DrawLine(p,9,y,x,y);
            g.FillEllipse(Brushes.PaleGoldenrod,x-6,y-6,12,12);
            if(Focused)g.DrawEllipse(Pens.Goldenrod,x-8,y-8,16,16);
        }
    }
}
