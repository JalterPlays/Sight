using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Sight {
    internal sealed partial class Studio : Form {
        const int W=944, H=640;
        const int ScreenId=0, OverlayBtn=1, MinBtn=2, CloseBtn=3, Minus=4, Plus=5, SceneId=6, ResetId=9,
            ShapeId=10, ShadeId=15, MoreColor=22, Hex=23, Slider=24, OutlineId=29, AnimateId=30, CheckId=31,
            AccessId=32, ProfilesBtn=33, PositionBtn=34, ShortcutsBtn=35, TrayBtn=36, DrawerX=37,
            MineTab=38, GalleryTab=39, CreateBtn=40, Card=41, PrevPage=47, NextPage=48, RenameBtn=49,
            DuplicateBtn=50, RemoveBtn=51, CopyBtn=52, ImportBtn=53, PromptCancel=54, PromptAccept=55,
            XMinus=56, XValue=57, XPlus=58, YMinus=59, YValue=60, YPlus=61, Bind=62, TrayOption=65,
            DefaultBtn=66, DoneBtn=67, DragHudBtn=68, DismissUpdate=69, ViewUpdate=70, UpdateAction=71, Count=72;
        static readonly string[] sceneNames={"Sunset","Night","Grid"};
        static readonly string[] styleNames={"Cross","Dot","Ring","T shape","Diagonal"};
        static readonly string[] colors={"Spring green","Sky blue","Violet","Pink","Coral","Gold","White"};
        readonly Rectangle[] regions=new Rectangle[Count];
        readonly string[] names=new string[Count];
        void Add(int id, int x,int y,int w,int h,string name) {
            regions[id]=new Rectangle(x,y,w,h); names[id]=name;
        }
        void LayoutItems() {
            Add(ScreenId,252,16,214,36,"Crosshair screen");
            Add(OverlayBtn,684,12,124,44,"Desktop overlay");
            Add(MinBtn,839,12,40,44,"Minimize");
            Add(CloseBtn,888,12,40,44,"Close");
            Add(Minus,332,104,36,36,"Zoom out");
            Add(Plus,412,104,36,36,"Zoom in");
            for(int i=0;i<3;i++) Add(SceneId+i,71+117*i,494,116,40,sceneNames[i]+" preview");
            Add(ResetId,841,79,79,37,"Reset crosshair");
            for(int i=0;i<5;i++) Add(ShapeId+i,496+86*i,122,76,54,styleNames[i]);
            for(int i=0;i<7;i++) Add(ShadeId+i,494+40*i,194,40,42,colors[i]);
            Add(MoreColor,793,196,36,38,"Choose a custom color");
            Add(Hex,829,196,87,38,"Edit hex color");
            for(int i=0;i<5;i++) Add(Slider+i,492,258+i*44,428,42,Settings.Names[i]);
            Add(OutlineId,493,510,180,44,"Black outline");
            Add(AnimateId,724,510,196,44,"Animations");
            Add(CheckId,496,16,128,36,"Update Sight");
            Add(AccessId,634,16,36,36,keyVisible?"GitHub access":"Release history");
            DrawerLayout();
            Add(DismissUpdate,625,87,32,32,"Dismiss update information");
            Add(ViewUpdate,305,184,170,36,"Open repository");
            Add(UpdateAction,485,184,165,36,"Done");
        }
        bool Present(int id) {
            if(id<0 || id>=Count) return false;
            if(id>=DismissUpdate) return update!=null;
            if(id>=DrawerX) return DrawerVisible(id);
            if(id>=ResetId && id<=AnimateId) return panel==PanelKind.Closed;
            return true;
        }
        bool Available(int id) {
            if(!Present(id)) return false;
            if(id>=DrawerX && id<DismissUpdate) return DrawerAvailable(id);
            if(id==CheckId && CanCancelInHeader) return true;
            if(id==ScreenId || id==CheckId || id==AccessId)
                return updateRequest==null || (checkingOnLaunch && (id!=AccessId || !keyVisible));
            if(id==TrayBtn) return Native.Windows;
            if(id==OverlayBtn) return Native.Windows;
            if(id==AnimateId) return allowMotion;
            if(id==Minus) return settings.Zoom>0;
            if(id==Plus) return settings.Zoom<2;
            if(id>=Slider && id<Slider+5) return settings.Enabled(id-Slider);
            return true;
        }
        string ItemLabel(int id) {
            if(id>=Slider && id<Slider+5) return settings.Label(id-Slider);
            if(id==CheckId && CanCancelInHeader) return "Cancel update "+downloadPercent+"%";
            if(id==CheckId && updateRequest==null && updateAvailable!=null) return "Install Sight "+AvailableVersion;
            if(id==CheckId && updateRequest!=null) return downloadPercent<0?"Checking for updates":"Downloading update "+downloadPercent+"%";
            return names[id];
        }
        bool Selected(int id) {
            if(id==OverlayBtn) return enabled && secure;
            if(id==TrayOption) return settings.MinimizeToTray;
            if(id==MineTab) return panel==PanelKind.Profiles;
            if(id==GalleryTab) return Gallery;
            if(id>=Card && id<Card+6) return !Gallery && CardIndex(id-Card)==settings.Profiles.Selected;
            if(id==OutlineId) return settings.Outline;
            if(id==AnimateId) return Motion;
            if(id>=SceneId && id<SceneId+3) return settings.Scene==id-SceneId;
            if(id>=ShapeId && id<ShapeId+5) return (int)settings.Style==id-ShapeId;
            if(id>=ShadeId && id<ShadeId+7) return settings.Ink.ToArgb()==Settings.Palette[id-ShadeId].ToArgb();
            return false;
        }
        float Highlight(int id) { return hovers[id].Get(time); }
        void Switch(int x,int y,Tween pos,int id) {
            float f=pos.Get(time), hover=Highlight(id);
            var tint=Art.Mix(Art.Mix(Art.Track,Art.Accent,f),Art.White,.14f*hover);
            a.Box(x,y-11,40,22,11,tint);
            a.Disc(x+11+18*f,y+1,8,Art.Alpha(Color.Black,.16f));
            a.Disc(x+11+18*f,y,pressed==id?7:8,Available(id)?Art.White:Art.Dim);
        }
        void Header() {
            a.Logo(44,34);
            a.Label("Sight",72,32,25,Art.White,true);
            a.Box(150,22,64,24,7,Art.Panel);
            a.Label("v"+Updates.Display(Updates.Installed),182,33,12,Art.Secondary,true,1);
            for(int y=28;y<=40;y+=6) {
                a.Disc(230,y,1.4f,Art.Dim);a.Disc(236,y,1.4f,Art.Dim);
            }
            DrawScreenButton();
            DrawUpdateButton();
            string state=enabled && !secure && Native.Windows?"Retry":"Overlay";
            a.Label(state,746,34,14,Available(OverlayBtn)?Art.Text:Art.Secondary,false,2);
            Switch(762,34,enabledAnim,OverlayBtn);
            a.Line(824,23,824,45,Art.Border,1);
            a.Box(839,16,40,36,8,Art.Alpha(Art.White,.09f*Highlight(MinBtn)));
            a.Box(888,16,40,36,8,Art.Alpha(Art.Rgb(0xea5263),.87f*Highlight(CloseBtn)));
            a.Line(853,34,865,34,Art.Text,1.6f);
            a.Line(903,29,913,39,Art.White); a.Line(913,29,903,39,Art.White);
            a.Box(0,67,W,1,0,Art.Border);
        }
        float SceneWeight(int index,double now) {
            float t=sceneFade.Get(now);
            return previousMix[index]*(1-t)+(index==settings.Scene?t:0);
        }
        void Preview() {
            Graphics g=a.G;
            var save=g.Save();
            using(var shape=Art.Round(26,88,440,470,16)) g.SetClip(shape);
            // Normalized source-over weights keep rapid scene changes continuous.
            float total=0;
            for(int i=0;i<3;i++) {
                float weight=SceneWeight(i,time);
                if(weight<=0) continue;
                total+=weight;
                a.ImageAt(a.Scenes[i],26,88,440,470,weight/total,false);
            }
            float zoom=zoomAnim.Get(time), pop=1-pulse.Get(time);
            float side=Crosshair.Size*zoom*(1-.105f*pop);
            var device=g.Save();
            g.ResetTransform();
            a.ImageAt(previewMark,(float)Math.Round(246*scale-side/2),(float)Math.Round(323*scale-side/2),side,side,1,true);
            g.Restore(device);
            float radius=58+pop*11;
            if((settings.Style==Shape.Dot?settings.Values[3]/2:settings.Values[0]+settings.Values[2])*zoom<51*scale) {
                foreach(int i in new[]{-1,1}) foreach(int j in new[]{-1,1}){
                    float x=246+i*radius, y=323+j*radius;
                    var c=Art.Alpha(Art.White,.42f+.39f*pop);
                    a.Line(x,y,x-i*11,y,c,1.1f); a.Line(x,y,x,y-j*11,c,1.1f);
                }
            }
            g.Restore(save);
            a.Frame(26,88,440,470,16,Art.Alpha(Art.White,.11f));
            // Always paint the preview controls above the reticle at maximum zoom.
            ProfilePill();
            a.Box(332,104,116,36,11,Color.FromArgb(158,14,15,25));
            a.Frame(332,104,116,36,11,Art.Alpha(Art.White,.11f));
            foreach(int id in new[]{Minus,Plus}){
                float x=id==Minus?350:430;
                a.Box(x-15,107,30,30,8,Art.Alpha(Art.White,.16f*Highlight(id)));
                Color c=Available(id)?Art.White:Art.Dim;
                a.Line(x-5,122,x+5,122,c,1.6f);
                if(id==Plus) a.Line(x,117,x,127,c,1.6f);
            }
            a.Label((1<<settings.Zoom)+"×",390,121,14,Art.White,true,1);
            a.Box(67,490,358,48,13,Color.FromArgb(213,25,26,36));
            a.Frame(67,490,358,48,13,Art.Alpha(Art.White,.14f));
            a.Box(71+117*sceneAnim.Get(time),494,116,40,10,Art.Alpha(Art.White,.14f));
            for(int i=0;i<3;i++){
                int id=SceneId+i,x=71+117*i;
                a.Box(x,494,116,40,10,Art.Alpha(Art.White,.07f*Highlight(id)));
                Color c=Selected(id)?Art.White:Art.Mix(Art.Secondary,Art.White,Highlight(id));
                int offset=i==0?20:i==1?24:29;
                a.SceneIcon(i,x+offset+8,514,c);
                a.Label(sceneNames[i],x+offset+26,513,14,c,Selected(id));
            }
        }
        void Editor() {
            a.Label("Shape",496,97,17,Art.White,true);
            float hover=Highlight(ResetId);
            var resetColor=Art.Mix(Art.Secondary,Art.White,hover);
            a.Box(841,80,79,35,9,Art.Alpha(Art.White,.07f*hover));
            var state=a.G.Save();
            a.G.TranslateTransform(859,98);
            a.G.RotateTransform(270*(1-resetAnim.Get(time)));
            using(var p=new Pen(resetColor,1.6f)) a.G.DrawArc(p,-6,-6,12,12,-156,292);
            a.Line(-6,-7,-6,-2,resetColor);a.Line(-6,-2,-1,-2,resetColor);
            a.G.Restore(state);
            a.Label("Reset",873,97,13,resetColor);
            float pos=shapeAnim.Get(time);
            for(int i=0;i<5;i++){
                float x=496+i*86;
                int id=ShapeId+i;
                float h=Highlight(id);
                a.Box(x,122,76,54,11,Art.Mix(Art.Panel,Art.Hover,h));
                a.Frame(x,122,76,54,11,Art.Mix(Art.Border,Art.Dim,h*.45f));
            }
            a.Box(496+86*pos,122,76,54,11,Art.Alpha(Art.Accent,.125f));
            a.Frame(496+86*pos,122,76,54,11,Art.Accent,1.55f);
            for(int i=0;i<5;i++) {
                float distance=Math.Min(1,Math.Abs(i-pos));
                a.Glyph(i,534+86*i,149+(pressed==ShapeId+i?1:0),Art.Mix(Art.Accent,Art.Mix(Art.Text,Art.White,Highlight(ShapeId+i)),distance));
            }
            for(int i=0;i<7;i++){
                int id=ShadeId+i, x=514+40*i;
                bool chosen=Selected(id);
                var c=Settings.Palette[i];
                float size=12.7f+Highlight(id)*1.55f-(pressed==id?1:0);
                a.Disc(x,215,size,c);
                if(chosen) {
                    a.Circle(x,215,16.75f,c,1.7f);
                    a.Line(x-5,215,x-1,219,Art.Background,2);a.Line(x-1,219,x+5,211,Art.Background,2);
                }
            }
            float custom=Math.Max(Highlight(MoreColor),Highlight(Hex));
            Color editColor=validInput?Art.Accent:Art.Rgb(0xff5566);
            a.Box(793,196,123,38,9,editingId==Hex?Art.Panel:Art.Mix(Art.Panel,Art.Hover,custom));
            a.Frame(793,196,123,38,9,editingId==Hex?editColor:Art.Mix(Art.Border,Art.Dim,custom));
            a.Line(828,205,828,225,Art.Border,1);
            a.Box(806,207,16,16,4,settings.Ink);
            a.Frame(806,207,16,16,4,Art.Alpha(Art.White,.15f));
            if(editingId!=Hex) a.Label("#"+(settings.Ink.ToArgb()&0xffffff).ToString("X6"),833,214,14,Art.Text);
            a.Box(496,248,420,1,0,Art.Border);
            for(int i=0;i<5;i++) {
                int id=Slider+i,y=279+i*44;
                bool active=Available(id);
                float val=sliders[i].Get(time);
                float x=615+214*val;
                float h=Highlight(id);
                a.Label(settings.Label(i),496,y-1,14,active?Art.Text:Art.Dim);
                a.Box(615,y-2,214,4,2,active?Art.Track:Art.Panel);
                if(active){
                    a.Box(615,y-2,x-615,4,2,Art.Accent);
                    a.Disc(x,y,14,Art.Alpha(Art.Accent,.16f*h));
                    a.Disc(x,y+1,8,Art.Alpha(Color.Black,.3f));
                    a.Disc(x,y,7+h*1.15f,pressed==id?Art.Accent:Art.White);
                }
                a.Box(850,y-15,66,30,7,editingId==id?Art.Panel:Art.Mix(Art.Panel,Art.Hover,h));
                if(editingId==id) a.Frame(850,y-15,66,30,7,editColor);
                string value=active?settings.Values[i]+(i==4?"%":" px"):"—";
                if(editingId!=id) a.Label(value,883,y-1,13,active?Art.Text:Art.Dim,false,1);
            }
            a.Box(496,488,420,1,0,Art.Border);
            a.Label("Outline",496,531,14,Art.Text);
            Switch(625,532,outlineAnim,OutlineId);
            a.Line(706,521,706,543,Art.Border,1);
            a.Label("Animations",744,531,14,allowMotion?Art.Text:Art.Dim);
            Switch(876,532,motionAnim,AnimateId);
        }
        void Footer() {
            a.Box(0,579,W,1,0,Art.Border);
            string status;
            Color c=Art.Secondary;
            if(displays.Active==null) status="No screen connected";
            else if(!Native.Windows) status="Preview only  ·  Windows required for overlay";
            else if(!enabled) status="Overlay off";
            else if(!secure) {status="Capture exclusion unavailable. Overlay blocked.";c=Art.Rgb(0xffba77);}
            else {
                status=covered?"Capture exclusion on  ·  Minimize to see overlay":"Capture exclusion on";
                c=Art.Green;
            }
            a.Shield(36,610,c,secure);
            a.Fit(saveFailed?"Unable to save preferences.":status,55,609,366,13,
                saveFailed?Art.Accent:enabled && !secure && Native.Windows?c:Art.Secondary);
            FooterTools();
        }
        internal void DrawFrame(Graphics graphics) {
            var state=graphics.Save();
            time=clock();
            a.Begin(graphics,scale);
            graphics.Clear(Art.Background);
            Header(); Preview(); DrawDrawer(); Footer(); DrawUpdatePanel();
            if(keyFocus && Present(focused) && !(prompt.Visible && prompt.Focused) && editingId<0 && !reveal.Running(time)) {
                var b=regions[focused];
                a.Frame(b.X-2,b.Y-2,b.Width+4,b.Height+4,8,Art.White,1.4f);
            }
            a.Frame(.5f,.5f,W-1,H-1,1,Art.Border);
            graphics.Restore(state);
        }
        protected override void OnPaint(PaintEventArgs e) {
            if(a==null) return;
            if(Spinner && e.ClipRectangle.Bottom<57*scale && e.ClipRectangle.Top>10*scale &&
                e.ClipRectangle.Left>497*scale && e.ClipRectangle.Right<669*scale) {
                // Avoid repainting the scene at every frame of a network wait.
                var state=e.Graphics.Save();
                time=clock();
                a.Begin(e.Graphics,scale);
                DrawUpdateButton();
                e.Graphics.Restore(state);
            } else DrawFrame(e.Graphics);
        }
    }
}
