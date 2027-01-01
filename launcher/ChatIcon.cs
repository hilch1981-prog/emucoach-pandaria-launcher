using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ChatOverlay {
    // A button in the existing owned overlay. No taskbar integration or second session.
    sealed class ChatIcon : Button {
        internal const int Side=48;
        bool hover,online;
        int unread;
        readonly Font badgeFont=new Font("Malgun Gothic",8,FontStyle.Bold);
        internal ChatIcon(){
            SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);
            Text="통합 채팅 열기";AccessibleName=Text;
            FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Cursor=Cursors.Hand;
            BackColor=Color.FromArgb(33,27,19);
            Size=new Size(Side,Side);
        }
        internal void UpdateBadge(int n,bool connected){
            if(n==unread && online==connected)return;
            unread=n;online=connected;
            AccessibleDescription=(online?"연결됨":"연결 중")+" · 읽지 않은 글 "+n+"개";
            Invalidate();
        }
        protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
        protected override void OnMouseLeave(EventArgs e){hover=false;Invalidate();base.OnMouseLeave(e);}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            using(var fill=new LinearGradientBrush(new Rectangle(1,1,46,46),
                hover?Color.FromArgb(48,115,90):Color.FromArgb(34,81,71),Color.FromArgb(12,22,24),90f))
                g.FillRectangle(fill,1,1,46,46);
            using(var pen=new Pen(hover?Color.FromArgb(255,229,145):Color.FromArgb(177,133,65),2))
                g.DrawRectangle(pen,2,2,44,44);
            Bronze.Piece(g,0,0,12,12,39,108,39,39);
            Bronze.Piece(g,36,0,12,12,1073,108,39,39);
            Bronze.Piece(g,0,36,12,12,39,725,39,39);
            Bronze.Piece(g,36,36,12,12,1073,725,39,39);
            using(var bubble=new GraphicsPath()){
                bubble.AddArc(10,12,28,21,136,315);
                bubble.AddLine(23,33,15,38);
                bubble.AddLine(15,38,16,31);
                bubble.CloseFigure();
                using(var shade=new LinearGradientBrush(new Rectangle(9,12,30,26),
                    Color.FromArgb(255,239,179),Color.FromArgb(213,140,48),90f))
                    g.FillPath(shade,bubble);
                g.DrawPath(Pens.SaddleBrown,bubble);
                for(int x=16;x<=28;x+=6)g.FillEllipse(Brushes.SaddleBrown,x,21,4,4);
            }
            if(unread==0){
                g.FillEllipse(online?Brushes.LimeGreen:Brushes.Orange,32,31,9,9);
                g.DrawEllipse(Pens.PaleGoldenrod,32,31,9,9);
            }else{
                int w=unread<10?18:unread<100?22:29;
                var badge=new Rectangle(Side-w-1,0,w,18);
                g.FillEllipse(Brushes.Firebrick,badge);g.DrawEllipse(Pens.Gold,badge);
                TextRenderer.DrawText(g,unread>=100?"99+":unread.ToString(),badgeFont,badge,Color.White,
                    TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
            }
        }
        protected override void Dispose(bool disposing){
            if(disposing)badgeFont.Dispose();
            base.Dispose(disposing);
        }
    }

    sealed partial class Overlay {
        readonly ChatIcon chatIcon=new ChatIcon();
        readonly ContextMenuStrip iconMenu=new ContextMenuStrip();
        bool iconOnly;
        void BuildIcon(){
            Put(this,chatIcon,0,0,ChatIcon.Side,ChatIcon.Side,"통합 채팅 열기 · 우클릭으로 종료");
            chatIcon.Visible=false;
            chatIcon.Click+=delegate{SetIconMode(false);};
            iconMenu.Items.Add("채팅창 열기",null,delegate{SetIconMode(false);});
            iconMenu.Items.Add("통합 채팅 종료",null,delegate{Close();});
            chatIcon.ContextMenuStrip=iconMenu;
        }
        void SetIconMode(bool small){
            if(iconOnly==small || ended)return;
            if(small)ReturnFocus();
            SuspendLayout();
            try{
                iconOnly=collapsed=small;
                title.Visible=count.Visible=selfName.Visible=positionLock.Visible=options.Visible=fold.Visible=close.Visible=!small;
                if(small){
                    chatIcon.UpdateBadge(unread,online);
                    chatIcon.Visible=true;chatIcon.BringToFront();
                }else chatIcon.Visible=false;
                ShowPage(0);
                Position();
                Opacity=small?1.0:view.Opacity/100.0;
            }finally{ResumeLayout(true);}
            Invalidate(true);
        }
    }
}
