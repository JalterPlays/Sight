using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Reflection;
using System.Collections.Generic;

namespace Sight {
    // Time is supplied by the UI clock. A new target starts from the current
    // position, so reversing a switch mid-animation never jumps.
    internal class Tween {
        double at, duration;
        float start, end;
        internal Tween(float value=0) { start=end=value; }
        internal float Get(double now) {
            if(now>=at+duration || duration<=0) return end;
            float t=(float)Math.Max(0,(now-at)/duration);
            return start+(end-start)*(1-(1-t)*(1-t)*(1-t));
        }
        internal void To(float value,double now,int ms) {
            if(ms>0 && end==value) return;
            start=Get(now); end=value; at=now; duration=start==end?0:ms;
        }
        internal void Snap(float value) { start=end=value; duration=0; }
        internal void Finish() { Snap(end); }
        internal bool Running(double now) { return now<at+duration && duration>0; }
    }

    internal sealed class Art : IDisposable {
        internal static readonly Color Background=Rgb(0x14151a), White=Rgb(0xf5f5f8),
            Text=Rgb(0xd4d5df), Secondary=Rgb(0xa5a8b6), Dim=Rgb(0x747986),
            Border=Rgb(0x30323b), Panel=Rgb(0x21232b), Hover=Rgb(0x30323e),
            Accent=Rgb(0xff8359), Track=Rgb(0x393c47), Green=Rgb(0x63dfab);
        internal static Color Rgb(int hex) {return Color.FromArgb(255,Color.FromArgb(hex));}
        internal static Color Alpha(Color c,float amount) {
            return Color.FromArgb(Settings.Clamp((int)Math.Round(amount*255),0,255),c);
        }
        internal static Color Mix(Color a, Color b, float t) {
            t=Math.Min(1,Math.Max(0,t));
            return Color.FromArgb((int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));
        }
        internal static GraphicsPath Round(float x,float y,float w,float h,float r) {
            float d=Math.Min(2*r,Math.Min(w,h));
            var p=new GraphicsPath();
            p.AddArc(x,y,d,d,180,90); p.AddArc(x+w-d,y,d,d,270,90);
            p.AddArc(x+w-d,y+h-d,d,d,0,90); p.AddArc(x,y+h-d,d,d,90,90); p.CloseFigure();
            return p;
        }
        internal readonly Bitmap[] Scenes=new Bitmap[3];
        readonly Dictionary<int,Font> fonts=new Dictionary<int,Font>();
        readonly StringFormat format=(StringFormat)StringFormat.GenericTypographic.Clone();
        internal Graphics G;
        internal Art(float scale) {
            format.LineAlignment=StringAlignment.Center;
            format.FormatFlags|=StringFormatFlags.NoWrap;
            for(int i=0;i<3;i++) {
                int w=(int)Math.Round(440*scale),h=(int)Math.Round(470*scale);
                var bg=Scenes[i]=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
                using(var g=Graphics.FromImage(bg)){
                    if(i<2) {
                        string name=i==0?"sun.png":"night.png";
                        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
                        using(var src=new Bitmap(stream)) {
                            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                            g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                            g.DrawImage(src,0,0,w,h);
                        }
                    } else {
                        g.ScaleTransform(scale,scale);
                        using(var br=new LinearGradientBrush(new Rectangle(0,0,440,470),Rgb(0x343849),Rgb(0x191d29),90f))
                            g.FillRectangle(br,0,0,440,470);
                        using(var p=new Pen(Alpha(White,.065f),1)) {
                            for(int j=-12;j<=12;j++){
                                g.DrawLine(p,220+j*20,0,220+j*20,470);
                                g.DrawLine(p,0,235+j*20,440,235+j*20);
                            }
                        }
                        using(var b=new SolidBrush(Alpha(White,.24f)))
                            for(int x=-3;x<=3;x++) for(int y=-3;y<=3;y++)
                                g.FillEllipse(b,219+x*80,234+y*80,2,2);
                    }
                    g.ResetTransform();
                    using(var shade=new LinearGradientBrush(new Rectangle(0,-1,w,h+2),Color.Black,Color.Transparent,90f)) {
                        shade.InterpolationColors=new ColorBlend {
                            Positions=new float[]{0,.26f,.65f,1},
                            Colors=new Color[]{Color.FromArgb(104,6,9,17),Color.FromArgb(0,6,9,17),
                                Color.FromArgb(0,6,9,17),Color.FromArgb(173,6,9,17)}
                        };
                        g.FillRectangle(shade,0,0,w,h);
                    }
                }
            }
        }
        internal void Begin(Graphics g,float scale) {
            G=g;
            G.SmoothingMode=SmoothingMode.AntiAlias;
            G.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            G.ScaleTransform(scale,scale);
        }
        internal void Box(float x,float y,float w,float h,float r,Color color) {
            if(w<=0 || h<=0 || color.A==0) return;
            using(var br=new SolidBrush(color)) {
                if(r==0) G.FillRectangle(br,x,y,w,h);
                else using(var p=Round(x,y,w,h,r)) G.FillPath(br,p);
            }
        }
        internal void Frame(float x,float y,float w,float h,float r,Color c,float thickness=1) {
            using(var pen=new Pen(c,thickness))
            using(var path=Round(x,y,w,h,r)) G.DrawPath(pen,path);
        }
        internal void Disc(float x,float y,float r,Color c) {
            using(var b=new SolidBrush(c)) G.FillEllipse(b,x-r,y-r,2*r,2*r);
        }
        internal void Circle(float x,float y,float r,Color c,float thickness=1.5f) {
            using(var p=new Pen(c,thickness)) G.DrawEllipse(p,x-r,y-r,2*r,2*r);
        }
        internal void Line(float x,float y,float x2,float y2,Color c,float w=1.5f) {
            using(var p=new Pen(c,w)) {
                p.StartCap=p.EndCap=LineCap.Round;
                G.DrawLine(p,x,y,x2,y2);
            }
        }
        internal void Label(string text,float x,float y,int size,Color c,bool bold=false,int align=0) {
            int key=bold?-size:size;
            if(!fonts.ContainsKey(key)) fonts[key]=new Font(Native.Windows?"Segoe UI":"Open Sans",
                size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
            format.Alignment=align==0?StringAlignment.Near:align==1?StringAlignment.Center:StringAlignment.Far;
            using(var br=new SolidBrush(c)) G.DrawString(text,fonts[key],br,new PointF(x,y),format);
        }
        internal void Fit(string text,float x,float y,float width,int size,Color c,bool bold=false) {
            int key=bold?-size:size;
            if(!fonts.ContainsKey(key)) fonts[key]=new Font(Native.Windows?"Segoe UI":"Open Sans",
                size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
            using(var clipped=(StringFormat)format.Clone())
            using(var brush=new SolidBrush(c)) {
                clipped.Alignment=StringAlignment.Near;
                clipped.Trimming=StringTrimming.EllipsisCharacter;
                clipped.FormatFlags=StringFormatFlags.NoWrap;
                G.DrawString(text,fonts[key],brush,new RectangleF(x,y-size,width,2*size),clipped);
            }
        }
        internal void ImageAt(Bitmap img,float x,float y,float w,float h,float opacity,bool pixels) {
            if(opacity<=0) return;
            var state=G.Save();
            G.InterpolationMode=pixels?InterpolationMode.NearestNeighbor:InterpolationMode.Bilinear;
            G.PixelOffsetMode=PixelOffsetMode.Half;
            if(opacity>=1) G.DrawImage(img,x,y,w,h);
            else using(var attr=new ImageAttributes()) {
                var matrix=new ColorMatrix(); matrix.Matrix33=opacity;
                attr.SetColorMatrix(matrix);
                G.DrawImage(img,Rectangle.Round(new RectangleF(x,y,w,h)),0,0,img.Width,img.Height,GraphicsUnit.Pixel,attr);
            }
            G.Restore(state);
        }
        internal void Logo(float x,float y) {
            using(var pen=new Pen(Accent,3.3f)){
                pen.StartCap=pen.EndCap=LineCap.Round;
                for(int i=0;i<4;i++) G.DrawArc(pen,x-12.5f,y-12.5f,25,25,i*90+21,48);
            }
            foreach(int k in new[]{-1,1}) {
                Line(x+k*15,y,x+k*9,y,Accent,3.3f);
                Line(x,y+k*15,x,y+k*9,Accent,3.3f);
            }
            Disc(x,y,2.8f,White);
        }
        internal void Glyph(int i,float x,float y,Color c) {
            if(i==1) {Disc(x,y,4.6f,c);return;}
            if(i==2) {Circle(x,y,9.1f,c,2.1f);Disc(x,y,1.75f,c);return;}
            var state=G.Save();
            G.TranslateTransform(x,y);
            if(i==4) G.RotateTransform(45);
            Line(-11,0,-4,0,c,2.4f); Line(4,0,11,0,c,2.4f);
            Line(0,4,0,11,c,2.4f);
            if(i!=3) Line(0,-4,0,-11,c,2.4f);
            if(i==0) Disc(0,0,1.35f,c);
            G.Restore(state);
        }
        internal void SceneIcon(int i,float x,float y,Color c) {
            if(i==0) {
                Circle(x,y,3.7f,c,1.6f);
                for(int j=0;j<8;j++){
                    float u=(float)Math.Cos(j*Math.PI/4),v=(float)Math.Sin(j*Math.PI/4);
                    Line(x+6.3f*u,y+6.3f*v,x+8*u,y+8*v,c,1.45f);
                }
            } else if(i==1) {
                using(var p=new GraphicsPath())
                using(var pen=new Pen(c,1.6f)){
                    p.AddBezier(x-1,y-7,x-11,y-5,x-8,y+8,x+1,y+7);
                    p.AddBezier(x+1,y+7,x+4,y+7,x+6,y+5,x+7,y+2);
                    p.AddBezier(x+7,y+2,x+1,y+4,x-4,y-2,x-1,y-7);
                    pen.LineJoin=LineJoin.Round; G.DrawPath(pen,p);
                }
            } else {
                for(int j=0;j<4;j++) Frame(x-7+(j%2)*8.5f,y-7+(j/2)*8.5f,5.5f,5.5f,1,c,1.45f);
            }
        }
        internal void Shield(float x,float y,Color c,bool check) {
            using(var pen=new Pen(c,1.6f))
            using(var path=new GraphicsPath()){
                path.AddLine(x,y-8,x+7,y-5);path.AddLine(x+7,y-5,x+7,y);
                path.AddBezier(x+7,y,x+6,y+5,x+3,y+7,x,y+9);
                path.AddBezier(x,y+9,x-3,y+7,x-6,y+5,x-7,y);path.AddLine(x-7,y,x-7,y-5);
                path.CloseFigure();pen.LineJoin=LineJoin.Round; G.DrawPath(pen,path);
            }
            if(check) {Line(x-3,y,x-1,y+2,c);Line(x-1,y+2,x+3,y-2,c);}
            else {Line(x,y-3,x,y+.5f,c);Disc(x,y+3,1,c);}
        }
        public void Dispose() {
            foreach(var b in Scenes) b.Dispose();
            foreach(var font in fonts.Values) font.Dispose();
            format.Dispose();
        }
    }
}
