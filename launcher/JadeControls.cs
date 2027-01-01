using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ChatOverlay {
    sealed class JadeButton : Button {
        internal bool Accent,Active;
        internal string Icon;
        bool hover;
        internal JadeButton(string label,string icon=null,bool accent=false){
            Text=label;Icon=icon;Accent=accent;AccessibleName=label;
            FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Cursor=Cursors.Hand;
            SetStyle(ControlStyles.SupportsTransparentBackColor|ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|
                     ControlStyles.AllPaintingInWmPaint,true);
            BackColor=Color.FromArgb(51,43,32);ForeColor=Color.WhiteSmoke;
        }
        protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
        protected override void OnMouseLeave(EventArgs e){hover=false;Invalidate();base.OnMouseLeave(e);}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;
            if(Accent){
                Bronze.GoldButton(g,Width,Height);
                if(!Enabled)using(var shade=new SolidBrush(Color.FromArgb(110,0,0,0)))g.FillRectangle(shade,ClientRectangle);
                Bronze.Shadow(g,Text,Font,hover?Color.White:Color.FromArgb(255,222,140),ClientRectangle);
                return;
            }
            var c=!Enabled?Color.Gray:Active||hover?Color.FromArgb(255,230,168):ForeColor;
            if(Icon==null||Active||hover)g.Clear(hover||Active?Color.FromArgb(89,66,39):BackColor);
            else{
                // A user-painted Button may skip background painting. Paint the matching strip every frame.
                g.Clear(Color.FromArgb(53,46,37));
                g.TranslateTransform(-Left,-Top);
                Bronze.Piece(g,0,0,Parent.ClientSize.Width,56,824,109,106,126);
                g.TranslateTransform(Left,Top);
            }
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
        internal Action<int> Changed;
        public JadeScale(){
            DoubleBuffered=true;Cursor=Cursors.Hand;AccessibleName="불투명도";TabStop=true;
            SetStyle(ControlStyles.Selectable,true);
        }
        protected override bool IsInputKey(Keys key){
            return key==Keys.Left||key==Keys.Right||base.IsInputKey(key);
        }
        protected override void OnKeyDown(KeyEventArgs e){
            if(e.KeyCode==Keys.Left||e.KeyCode==Keys.Right)Changed(Percent+(e.KeyCode==Keys.Left?-5:5));
            base.OnKeyDown(e);
        }
        void Slide(int x){
            Changed(55+5*(int)Math.Round(9.0*(x-9)/Math.Max(1,Width-18)));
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
            int x=9+(Width-18)*(Percent-55)/45,y=Height/2;
            using(var p=new Pen(Color.FromArgb(88,75,61),4))g.DrawLine(p,9,y,Width-9,y);
            using(var p=new Pen(Color.FromArgb(215,157,69),4))g.DrawLine(p,9,y,x,y);
            g.FillEllipse(Brushes.PaleGoldenrod,x-6,y-6,12,12);
            if(Focused)g.DrawEllipse(Pens.Goldenrod,x-8,y-8,16,16);
        }
    }
}
