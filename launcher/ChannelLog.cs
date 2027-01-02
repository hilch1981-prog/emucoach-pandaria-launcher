using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.Drawing.Imaging;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ChatOverlay {
    // MoP koKR ChatFrame1 at a 768-high viewport: font size 13, 16px baseline, (+1,+1) shadow.
    // Draw from the bottom so a single line and a full history share the same baseline.
    internal sealed class ChannelLog : Control {
        internal static readonly Color Channel=Color.FromArgb(255,192,192);
        internal static readonly Color Whisper=Color.FromArgb(255,128,255);
        internal static readonly Color Presence=Color.FromArgb(192,128,128);
        sealed class Row {
            internal string Value;
            internal int Start;
            internal Color Ink;
            internal int[] Starts, X;
            internal string[] Glyphs;
        }
        readonly List<Row> messages=new List<Row>(), rows=new List<Row>();
        readonly StringFormat format=(StringFormat)StringFormat.GenericTypographic.Clone();
        int lineHeight=16,offset,anchor,caret;
        bool gameFace;
        readonly Dictionary<string,int> advances=new Dictionary<string,int>();
        internal int LineHeight {get{return lineHeight;}}
        internal ChannelLog(){
            DoubleBuffered=true;TabStop=false;Cursor=Cursors.IBeam;
            AccessibleName="통합 채팅 내용";AccessibleRole=AccessibleRole.Text;
            format.FormatFlags|=StringFormatFlags.MeasureTrailingSpaces|StringFormatFlags.NoWrap;
            SetStyle(ControlStyles.ResizeRedraw|ControlStyles.Selectable,true);
        }
        internal void SetMetrics(Font font,int step,bool useGameFace=false){
            gameFace=useGameFace;advances.Clear();
            Font=font;lineHeight=step;Reflow();
        }
        int Capacity {get{return Math.Max(1,Height/lineHeight);}}
        int First {get{return Math.Max(0,rows.Count-Capacity-offset);}}
        int TopLine {get{return Height-Math.Min(rows.Count,Capacity)*lineHeight;}}
        internal void ScrollBy(int delta){
            offset=Math.Max(0,Math.Min(rows.Count-Capacity,offset-delta));Invalidate();
        }
        internal void Latest(){offset=0;Invalidate();}
        internal void Clear(){
            messages.Clear();rows.Clear();anchor=caret=offset=0;Text="";Invalidate();
        }
        internal void Append(string text,Color ink){
            var item=new Row{Start=Text.Length,Value=text,Ink=ink};
            messages.Add(item);Text+=text+"\n";
            int previous=rows.Count;
            if(IsHandleCreated)using(var g=CreateGraphics())Wrap(g,item);
            if(offset>0)offset+=rows.Count-previous;
            Invalidate();
        }
        float Measure(Graphics g,string s){
            return g.MeasureString(s,Font,PointF.Empty,format).Width;
        }
        // The 18414 client rounds each advance up to a whole pixel, including
        // spaces. Keep one set of positions for wrapping, painting and selection.
        void WrapGame(Graphics g,Row item,int limit){
            var text=item.Value;
            int[] starts=StringInfo.ParseCombiningCharacters(text);
            var glyphs=new List<string>();
            var indices=new List<int>();
            var positions=new List<int>();
            int x=0,begin=0;
            for(int i=0;i<=starts.Length;i++){
                string glyph=null;
                int width=0;
                bool last=i==starts.Length;
                if(!last){
                    int end=i+1==starts.Length?text.Length:starts[i+1];
                    glyph=text.Substring(starts[i],end-starts[i]);
                    if(!advances.TryGetValue(glyph,out width)){
                        width=(int)Math.Ceiling(Measure(g,glyph));
                        if(advances.Count<4096)advances[glyph]=width;
                    }
                }
                int index=last?text.Length:starts[i];
                if(glyphs.Count>0 && (last || x+width>limit)){
                    indices.Add(index-begin);positions.Add(x);
                    rows.Add(new Row{Value=text.Substring(begin,index-begin),Start=item.Start+begin,Ink=item.Ink,
                        Starts=indices.ToArray(),X=positions.ToArray(),Glyphs=glyphs.ToArray()});
                    begin=index;x=0;indices.Clear();positions.Clear();glyphs.Clear();
                }
                if(last)break;
                indices.Add(index-begin);positions.Add(x);glyphs.Add(glyph);
                x+=width;
            }
        }
        void Wrap(Graphics g,Row item){
            int limit=Width-4;
            if(limit<12)return;
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            if(gameFace){WrapGame(g,item,limit);return;}
            string value=item.Value;
            if(Measure(g,value)<=limit){rows.Add(item);return;}
            int[] starts=StringInfo.ParseCombiningCharacters(value);
            for(int i=0;i<starts.Length;){
                int lo=i+1,hi=starts.Length;
                while(lo<hi){
                    int mid=(lo+hi+1)/2;
                    int end=mid==starts.Length?value.Length:starts[mid];
                    if(Measure(g,value.Substring(starts[i],end-starts[i]))<=limit)lo=mid;
                    else hi=mid-1;
                }
                int stop=lo==starts.Length?value.Length:starts[lo];
                rows.Add(new Row{Value=value.Substring(starts[i],stop-starts[i]),Start=item.Start+starts[i],Ink=item.Ink});
                i=lo;
            }
        }
        void Reflow(){
            if(!IsHandleCreated||rows==null||IsDisposed)return;
            rows.Clear();
            using(var g=CreateGraphics())foreach(var m in messages)Wrap(g,m);
            ScrollBy(0);
        }
        protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);Reflow();}
        protected override void OnResize(EventArgs e){base.OnResize(e);Reflow();}
        protected override void OnMouseWheel(MouseEventArgs e){ScrollBy(-3*Math.Sign(e.Delta));}
        float At(Graphics g,Row row,int index){
            if(row.X==null)return Measure(g,row.Value.Substring(0,index));
            int i=Array.BinarySearch(row.Starts,index);
            return row.X[i<0?~i:i];
        }
        // A transparency key cannot represent fractional alpha. Drawing a
        // black antialiased shadow directly onto it turns even faint edges
        // opaque. Use the same coverage mask for the letters and their shadow.
        const float InkGamma=.56f;
        static float Tone(byte value){return (float)Math.Pow(value/255.0,1.0/InkGamma);}
        // Keep only solid shadow pixels, but retain softer edges on the lettering.
        void DrawGameLine(Graphics g,Row row,int top,float inset){
            int w=Math.Min(Width,row.X[row.X.Length-1]+4);
            using(var mask=new Bitmap(w,lineHeight))
            using(var style=new ImageAttributes()){
                using(var layer=Graphics.FromImage(mask)){
                    layer.Clear(Color.Black);
                    layer.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                    for(int k=0;k<row.Glyphs.Length;k++)
                        layer.DrawString(row.Glyphs[k],Font,Brushes.White,1+row.X[k],inset,format);
                }
                var tint=new ColorMatrix();
                tint.Matrix00=tint.Matrix11=tint.Matrix22=0;
                style.SetColorMatrix(tint);
                style.SetColorKey(Color.Black,Color.FromArgb(138,138,138));
                g.DrawImage(mask,new Rectangle(1,top+1,w,lineHeight),0,0,w,lineHeight,GraphicsUnit.Pixel,style);
                tint.Matrix00=Tone(row.Ink.R);tint.Matrix11=Tone(row.Ink.G);tint.Matrix22=Tone(row.Ink.B);
                style.SetColorMatrix(tint);
                style.SetColorKey(Color.Black,Color.FromArgb(35,35,35));
                style.SetGamma(InkGamma);
                g.DrawImage(mask,new Rectangle(0,top,w,lineHeight),0,0,w,lineHeight,GraphicsUnit.Pixel,style);
            }
        }
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            float inset=(lineHeight-Font.GetHeight(g))/2f;
            int top=TopLine;
            for(int i=First;i<rows.Count-offset;i++,top+=lineHeight){
                float y=top+inset;
                var row=rows[i];
                int left=Math.Max(0,Math.Min(anchor,caret)-row.Start);
                int right=Math.Min(row.Value.Length,Math.Max(anchor,caret)-row.Start);
                if(right>left){
                    float x=At(g,row,left);
                    g.FillRectangle(SystemBrushes.Highlight,1+x,y,At(g,row,right)-x,lineHeight);
                }
                if(row.X!=null)DrawGameLine(g,row,top,inset);
                else{
                    g.DrawString(row.Value,Font,Brushes.Black,2,y+1,format);
                    using(var brush=new SolidBrush(row.Ink))g.DrawString(row.Value,Font,brush,1,y,format);
                }
            }
        }
        int Hit(Point p){
            if(rows.Count==0)return 0;
            int i=Math.Min(rows.Count-1,Math.Max(0,First+(p.Y-TopLine)/lineHeight));
            Row r=rows[i];
            if(r.X!=null){
                for(int k=0;k<r.Glyphs.Length;k++)
                    if(p.X-1<(r.X[k]+r.X[k+1])/2f)return r.Start+r.Starts[k];
                return r.Start+r.Value.Length;
            }
            using(var g=CreateGraphics()){
                g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                foreach(int n in StringInfo.ParseCombiningCharacters(r.Value))
                    if(Measure(g,r.Value.Substring(0,n))>=p.X-2)return r.Start+n;
            }
            return r.Start+r.Value.Length;
        }
        protected override void OnMouseDown(MouseEventArgs e){
            base.OnMouseDown(e);
            if(e.Button!=MouseButtons.Left)return;
            Focus();Capture=true;anchor=caret=Hit(e.Location);Invalidate();
        }
        protected override void OnMouseMove(MouseEventArgs e){
            base.OnMouseMove(e);
            if(!Capture||e.Button!=MouseButtons.Left)return;
            if(e.Y<0||e.Y>=Height)ScrollBy(e.Y<0?-1:1);
            caret=Hit(e.Location);Invalidate();
        }
        protected override void OnMouseUp(MouseEventArgs e){Capture=false;base.OnMouseUp(e);}
        protected override void OnKeyDown(KeyEventArgs e){
            if(e.Control&&e.KeyCode==Keys.A){anchor=0;caret=Text.Length;Invalidate();e.SuppressKeyPress=true;}
            if(e.Control&&e.KeyCode==Keys.C&&anchor!=caret){
                try{Clipboard.SetText(Text.Substring(Math.Min(anchor,caret),Math.Abs(anchor-caret)));}
                catch(ExternalException){}
                e.SuppressKeyPress=true;
            }
            if(e.KeyCode==Keys.PageUp)ScrollBy(-Capacity);
            if(e.KeyCode==Keys.PageDown)ScrollBy(Capacity);
            if(e.KeyCode==Keys.End)Latest();
            base.OnKeyDown(e);
        }
        protected override void Dispose(bool disposing){if(disposing)format.Dispose();base.Dispose(disposing);}
    }
}
