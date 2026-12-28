using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace Sight {
    internal sealed partial class Studio {
        static int passed;
        static void Check(bool ok,string label) {
            if(!ok) throw new InvalidOperationException(label);
            passed++;
        }
        static void CheckBitmap(Settings s) {
            int visible=0;
            bool match=true;
            using(var mark=Crosshair.Render(s))
            using(var preview=Crosshair.Render(s,true)) {
                for(int x=0;x<Crosshair.Size;x++) for(int y=0;y<Crosshair.Size;y++) {
                    Color pixel=mark.GetPixel(x,y);
                    if(pixel.A==0) continue;
                    visible++;
                    if(x==0 || y==0 || x==Crosshair.Size-1 || y==Crosshair.Size-1)
                        throw new Exception("Clipped reticle");
                    var sample=preview.GetPixel(x,y);
                    if(Math.Abs(sample.A-s.Values[4]*2.55)>.51 || sample.R!=pixel.R || sample.B!=pixel.B || sample.G!=pixel.G)
                        match=false;
                }
            }
            Check(visible>0,"Empty "+s.Style+" at gap "+s.Values[2]);
            Check(match,"Transparency changed geometry or color");
        }
        static void Geometry() {
            var s=new Settings();
            using(var b=Crosshair.Render(s)) {
                Check(b.GetPixel(64,64).ToArgb()==s.Ink.ToArgb(),"Dot center");
                Check(b.GetPixel(64,61).A==0,"Center gap");
                Check(b.GetPixel(64,59).ToArgb()==s.Ink.ToArgb(),"Arm location");
                Check(b.GetPixel(65,59).ToArgb()==Color.Black.ToArgb(),"Outline");
            }
            for(int i=0;i<5;i++) {
                s.Reset();
                s.Choose((Shape)i);
                s.Set(4,42);
                CheckBitmap(s);
                for(int j=0;j<5;j++) s.Set(j,int.MaxValue);
                CheckBitmap(s);
                s.Set(0,1);s.Set(1,1);s.Set(3,0);s.Outline=false;
                for(int g=0;g<=18;g++) {
                    s.Set(2,g);
                    CheckBitmap(s);
                }
                for(int j=0;j<5;j++) s.Set(j,int.MinValue);
                CheckBitmap(s);
            }
            s.Reset();s.Choose(Shape.Dot);s.Set(3,0);
            Check(s.Values[3]>0 && !s.Enabled(0) && !s.Enabled(2),"Dot mode constraints");
            s.Choose(Shape.Ring);
            Check(!s.Enabled(2) && s.Label(0)=="Radius","Ring mode");
            s.Zoom=2;s.Scene=2;s.Animate=false;s.Reset();
            Check(s.Style==Shape.Cross && s.Zoom==2 && s.Scene==2 && !s.Animate,"Reset scope");
        }
        void Snap(string name) {
            using(var image=new Bitmap(ClientSize.Width,ClientSize.Height)){
                using(var graphics=Graphics.FromImage(image)) DrawFrame(graphics);
                image.Save(name,ImageFormat.Png);
            }
        }
        void ClickAt(int x,int y){
            var point=new MouseEventArgs(MouseButtons.Left,1,(int)(x*scale),(int)(y*scale),0);
            OnMouseDown(point);OnMouseUp(point);
        }
        void Key(Keys keys){
            Message m=new Message();
            ProcessCmdKey(ref m,keys);
        }
        void Interaction(ref double now){
            Show(); Application.DoEvents();
            Check(AccessibilityObject.GetChildCount()==Count,"Accessible child count");
            for(int i=0;i<Count;i++) {
                var child=AccessibilityObject.GetChild(i);
                Check(child.Name.Length>0 && child.Bounds.Width>0 && child.Bounds.Height>0,"Accessible child "+i);
            }
            ClickAt(705,150);Check(settings.Style==Shape.Ring,"Select ring");
            now+=75;
            Check(shapeAnim.Get(now)>0 && shapeAnim.Get(now)<2 && frames.Enabled,"Shape in motion");
            ClickAt(878,150);Check(settings.Style==Shape.Diagonal,"Select diagonal");
            ClickAt(246,517);now+=90;
            float night=SceneWeight(1,now);
            Check(night>0 && night<1,"Scene crossfade");
            ClickAt(355,517);
            Check(Math.Abs(night-SceneWeight(1,now))<.0001f,"Interrupted transition");
            now+=500;
            Check(SceneWeight(2,now)==1,"Final scene");
            ClickAt(431,124);Check(settings.Zoom==2 && !Available(Plus),"Zoom limit");
            ClickAt(674,214);
            Check(settings.Ink.ToArgb()==Settings.Palette[4].ToArgb(),"Palette");
            ClickAt(867,214);field.Text="12ZZ00";Key(Keys.Enter);
            Check(editingId==Hex && !validInput,"Invalid hex stays open");
            field.Text="#0F2233";Key(Keys.Enter);
            Check(settings.Ink.ToArgb()==Art.Rgb(0x0f2233).ToArgb(),"Hex input");
            ClickAt(884,278);field.Text="999";Key(Keys.Enter);
            Check(settings.Values[0]==36,"Clamp numeric input");
            ClickAt(884,278);field.Text="22";Key(Keys.Escape);
            Check(settings.Values[0]==36,"Cancel edit");
            ClickAt(722,278);
            Check(settings.Values[0]==18,"Track midpoint");
            Key(Keys.Left);Check(settings.Values[0]==17,"Arrow key");
            Key(Keys.Shift|Keys.Right);Check(settings.Values[0]==22,"Large step");
            Key(Keys.Home);Check(settings.Values[0]==0,"Home");
            Key(Keys.End);Check(settings.Values[0]==36,"End");
            ClickAt(645,533);Check(!settings.Outline,"Toggle outline");
            ClickAt(895,533);
            Check(!Motion && !frames.Enabled && !animations.Exists(t=>t.Running(clock())),"Reduced motion");
            ClickAt(620,147);
            Check(settings.Style==Shape.Dot && shapeAnim.Get(now)==1 && !frames.Enabled,"No motion when disabled");
            ClickAt(881,97);
            Check(settings.Outline && settings.Style==Shape.Cross && settings.Values[0]==10 && settings.Scene==2,"Reset");
            ClickAt(896,534);Check(Motion,"Re-enable motion");
            now+=1000;
            for(int i=0;i<5;i++){Application.DoEvents();System.Threading.Thread.Sleep(20);}
            Check(!frames.Enabled,"Animation timer stops at rest");
            Close();
        }
        [STAThread] internal static void Main(string[] args) {
            Geometry();
            var t=new Tween(0);
            t.To(1,0,200);
            float mid=t.Get(80);t.To(0,80,100);
            Check(mid==t.Get(80) && mid>0 && mid<1 && t.Get(180)==0,"Tween reversal");
            Application.EnableVisualStyles();
            foreach(float zoom in new[]{.8f,1f,1.25f,1.5f,2f}) {
                double now=0;
                var s=new Settings();
                using(var window=new Studio(s,()=>now,zoom)){
                    Check(window.Width==Math.Round(944*zoom) && window.Height==Math.Round(640*zoom),"DPI fit");
                    if(args.Length==1) window.Snap(System.IO.Path.Combine(args[0],"ui"+(int)(100*zoom)+".png"));
                    if(!Native.Windows && zoom>=1 && zoom<=1.5f) window.Interaction(ref now);
                }
            }
            Console.WriteLine("Passed {0} checks.",passed);
        }
    }
}
