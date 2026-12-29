using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Sight {
    internal sealed partial class Studio {
        void ProfilePill() {
            var r=regions[ProfilesBtn];
            Color ink=ShowingLibrary || PromptOpen?Art.Accent:Art.White;
            a.Box(r.X,r.Y,r.Width,r.Height,11,Art.Mix(Art.Rgb(0x201f2b),Art.Hover,Highlight(ProfilesBtn)));
            a.Frame(r.X,r.Y,r.Width,r.Height,11,ShowingLibrary || PromptOpen?Art.Accent:Art.Alpha(Art.White,.17f));
            for(int i=0;i<3;i++){
                int y=117+4*i;
                a.Line(58,y,66,y+4,ink);
                a.Line(66,y+4,74,y,ink);
                if(i==0) {a.Line(58,y,66,y-4,ink);a.Line(66,y-4,74,y,ink);}
            }
            a.Label("Profiles",83,121,13,ink,true);
            a.Line(144,114,144,130,Art.Track,1);
            a.Fit(settings.Active.Name,156,121,122,13,Art.Text);
            int d=ShowingLibrary || PromptOpen?-2:2;
            a.Line(287,122-d,292,122+d,ink);a.Line(292,122+d,297,122-d,ink);
        }
        void FooterButton(int id,string label,Color ink,bool active) {
            var r=regions[id];
            float x=r.X+(id==ShortcutsBtn?21:30),y=r.Y+18;
            if(!Available(id)) ink=Art.Dim;
            a.Box(r.X,r.Y,r.Width,r.Height,9,active?Art.Alpha(Art.Accent,.1f):Art.Mix(Art.Panel,Art.Hover,Highlight(id)));
            a.Frame(r.X,r.Y,r.Width,r.Height,9,active?Art.Accent:Art.Border);
            if(active) ink=Art.Accent;
            if(id==PositionBtn) {
                a.Circle(x,y,6.5f,ink);
                foreach(int side in new[]{-1,1}) {
                    a.Line(x+side*4,y,x+side*9,y,ink);a.Line(x,y+side*4,x,y+side*9,ink);
                }
            } else if(id==ShortcutsBtn) {
                a.Frame(x-9,y-6,19,12,2,ink,1.4f);
                for(int k=0;k<4;k++) a.Disc(x-5.5f+4*k,y-2,.9f,ink);
                a.Line(x-4,y+2,x+4,y+2,ink);
            } else {
                a.Line(x,y-9,x,y+2,ink);a.Line(x,y+2,x-4,y-2,ink);a.Line(x,y+2,x+4,y-2,ink);
                a.Line(x-8,y+3,x-8,y+7,ink);a.Line(x-8,y+7,x+8,y+7,ink);a.Line(x+8,y+7,x+8,y+3,ink);
            }
            if(id==ShortcutsBtn && label!="Hotkeys" && label!="Hotkey in use" && label.Length<=15) {
                a.Label("Hotkeys",r.X+38,y-1,12,ink,true);
                a.Fit(label,r.X+99,y-1,r.Width-103,11,active?Art.Accent:Art.Secondary);
            } else {
                float left=id==ShortcutsBtn?42:49;
                a.Fit(label,r.X+left,y-1,r.Width-left-6,13,ink);
            }
        }
        void FooterTools() {
            bool conflict=shortcuts!=null && (shortcuts.Conflict(0) || shortcuts.Conflict(1) || shortcuts.Conflict(2));
            var p=settings.Active;
            bool moved=p.X!=0 || p.Y!=0;
            FooterButton(PositionBtn,"Position",moved?Art.Accent:Art.Text,panel==PanelKind.Position);
            FooterButton(ShortcutsBtn,conflict?"Hotkey in use":settings.Bindings[0]==System.Windows.Forms.Keys.None?
                "Hotkeys":Shortcuts.Describe(settings.Bindings[0]),conflict?Art.Accent:Art.Text,panel==PanelKind.Shortcuts);
            FooterButton(TrayBtn,"To tray",Art.Text,inTray);
        }
        void PanelButton(int id,string label,bool accent=false,bool danger=false,int textOffset=0) {
            var r=regions[id];
            float h=Highlight(id);
            bool on=Available(id);
            var bg=accent && on?Art.Mix(danger?Art.Rgb(0xff7e86):Art.Accent,Art.White,.18f*h):Art.Mix(Art.Panel,Art.Hover,h);
            var ink=!on?Art.Dim:accent?Art.Background:danger?Art.Rgb(0xff969b):Art.White;
            a.Box(r.X,r.Y,r.Width,r.Height,10,bg);
            if(!accent || !on) a.Frame(r.X,r.Y,r.Width,r.Height,10,Art.Border);
            a.Label(label,r.X+r.Width/2+textOffset,r.Y+r.Height/2-1+(pressed==id?1:0),14,ink,true,1);
        }
        void DrawDrawer() {
            float progress=reveal.Get(time);
            if(progress<=0) {Editor();return;}
            var state=a.G.Save();
            a.G.SetClip(new Rectangle(484,74,447,495),CombineMode.Intersect);
            if(progress<1) {
                Editor();
                a.Box(484,74,447,495,0,Art.Alpha(Art.Background,progress*.8f));
                a.G.TranslateTransform((1-progress)*447,0);
            }
            a.Box(484,74,447,495,0,Art.Background);
            a.Box(486,82,441,480,16,Art.Rgb(0x191b22));
            a.Frame(486,82,441,480,16,Art.Border);
            a.Box(875,94,39,36,9,Art.Alpha(Art.White,.08f*Highlight(DrawerX)));
            a.Line(889,106,900,117,Art.Text);a.Line(900,106,889,117,Art.Text);
            switch(paintPanel) {
                case PanelKind.Profiles:case PanelKind.Presets:DrawLibrary(paintPanel==PanelKind.Presets);break;
                case PanelKind.Position:DrawPosition();break;
                case PanelKind.Shortcuts:DrawHotkeys();break;
                default:DrawPrompt();break;
            }
            a.G.Restore(state);
        }
        void Thumbnail(Bitmap bitmap,Look look,float cx,float cy,float width,float height) {
            if(bitmap==null) return;
            int reach=look.Style==Shape.Dot?(look.Values[3]+1)/2:
                Math.Max((look.Values[3]+1)/2,look.Values[0]+(look.Style==Shape.Ring?0:look.Values[2]));
            reach=Math.Max(look.Style==Shape.Dot?0:look.Values[1]/2,reach)+2;
            float factor=Math.Min(Math.Min(width,height)/(2*reach),look.Style==Shape.Dot?3.5f:2.2f);
            float size=Crosshair.Size*factor;
            a.ImageAt(bitmap,cx-size/2,cy-size/2,size,size,1,true);
        }
        void DrawTile(int i,bool gallery) {
            int id=Card+i;
            var r=regions[id];
            int x=r.X,y=r.Y,cx=x+101;
            var p=cards[i];
            float h=Highlight(id);
            if(p==null) {
                if(gallery || page*4+i!=settings.Profiles.Items.Count || Full) return;
                a.Box(x,y,202,104,12,Art.Mix(Art.Rgb(0x1e2028),Art.Hover,h));
                using(var pen=new Pen(Art.Mix(Art.Track,Art.Accent,h),1.25f){DashStyle=DashStyle.Dash})
                using(var path=Art.Round(x,y,202,104,12)) a.G.DrawPath(pen,path);
                a.Line(cx-7,y+38,cx+7,y+38,Art.Accent,2);
                a.Line(cx,y+31,cx,y+45,Art.Accent,2);
                a.Label("New profile",cx,y+68,14,Art.Text,true,1);
                return;
            }
            bool active=!gallery && settings.Active==p;
            var ink=p.Current.Ink;
            a.Box(x,y,202,104,12,Art.Mix(Art.Panel,Art.Hover,h));
            var state=a.G.Save();
            using(var clip=Art.Round(x,y,202,104,12)) a.G.SetClip(clip,CombineMode.Intersect);
            var start=Art.Mix(Art.Rgb(0x303644),ink,.09f+h*.055f);
            var end=Art.Mix(Art.Rgb(0x20222e),ink,.055f);
            using(var brush=new LinearGradientBrush(new Rectangle(x,y,202,68),start,end,25f))
                a.G.FillRectangle(brush,x,y,202,68);
            for(int row=-2;row<=2;row++)
                for(int col=-8;col<=8;col++)
                    a.Disc(cx+col*12,y+34+row*12,.85f,Art.Alpha(Art.White,.145f));
            Thumbnail(thumbs[i],p.Current,cx,y+34,140,55);
            if(active) {
                a.Disc(x+184,y+17,9,Art.Accent);
                a.Line(x+180,y+17,x+183,y+20,Art.Background,1.8f);
                a.Line(x+183,y+20,x+188,y+14,Art.Background,1.8f);
            }
            a.G.Restore(state);
            a.Frame(x,y,202,104,12,active?Art.Accent:Art.Mix(Art.Border,Art.Dim,h),active?1.6f:1f);
            a.Fit(p.Name,x+13,y+85,166,13,active?Art.Accent:Art.White,true);
            if(gallery) {a.Line(x+180,y+86,x+190,y+86,Art.Accent);a.Line(x+185,y+81,x+185,y+91,Art.Accent);}
        }
        void DrawLibrary(bool gallery) {
            a.Box(497,94,300,36,10,Art.Background);
            foreach(int id in new[]{MineTab,GalleryTab}) {
                var r=regions[id];
                bool on=gallery==(id==GalleryTab);
                a.Box(r.X,r.Y,r.Width,r.Height,9,on?Art.Track:Art.Alpha(Art.Hover,Highlight(id)*.6f));
                a.Label(id==MineTab?"My profiles":"Preset gallery",r.X+r.Width/2,111,13,on?Art.White:Art.Secondary,true,1);
            }
            PanelButton(CreateBtn,"",true);
            Color plus=Available(CreateBtn)?Art.Background:Art.Dim;
            a.Line(837,112,849,112,plus,1.8f);a.Line(843,106,843,118,plus,1.8f);
            for(int i=0;i<(gallery?6:4);i++) DrawTile(i,gallery);
            int cy=gallery?513:393;
            string msg=note!=""?note:gallery?"Select a preset to add it.":"Edits save automatically.";
            int count=gallery?(Presets.Count+5)/6:(settings.Profiles.Items.Count+3)/4;
            a.Fit(msg,501,cy-1,count>1?298:410,13,problem?Art.Accent:note!=""?Art.Green:Art.Secondary);
            if(count>1) {
                a.Label((page+1)+" / "+count,860,cy-1,12,Art.Text,true,1);
                foreach(int id in new[]{PrevPage,NextPage}) {
                    int dir=id==NextPage?1:-1,x=id==NextPage?898:821;
                    Color c=Available(id)?Art.White:Art.Dim;
                    a.Box(x-15,cy-15,31,31,8,Art.Mix(Art.Panel,Art.Hover,Highlight(id)));
                    a.Line(x-2*dir,cy-5,x+3*dir,cy,c);a.Line(x+3*dir,cy,x-2*dir,cy+5,c);
                }
            }
            if(gallery) return;
            PanelButton(RenameBtn,"Rename");PanelButton(DuplicateBtn,"Duplicate");PanelButton(RemoveBtn,"Delete",false,true);
            PanelButton(CopyBtn,"Copy code",true);PanelButton(ImportBtn,"Import code");
        }
        void DrawPrompt() {
            string title=paintPanel==PanelKind.Remove?"Delete profile?":paintPanel==PanelKind.Import?"Import code":
                paintPanel==PanelKind.Copy?"Share crosshair":paintPanel==PanelKind.Duplicate?"Duplicate profile":
                paintPanel==PanelKind.Create?"New profile":"Rename profile";
            a.Label(title,505,111,18,Art.White,true);
            a.Box(502,150,408,110,12,Art.Rgb(0x282d39));
            for(int i=-15;i<=15;i++) for(int j=-3;j<=3;j++)
                a.Disc(706+i*13,205+j*13,.9f,Art.Alpha(Art.White,.12f));
            if(sample!=null) Thumbnail(sample,imported??(paintPanel==PanelKind.Create?new Look():settings.Design),706,205,240,90);
            else a.Label("Preview",706,205,14,Art.Secondary,false,1);
            bool share=paintPanel==PanelKind.Copy || paintPanel==PanelKind.Import;
            if(paintPanel==PanelKind.Remove) {
                a.Fit(settings.Active.Name,505,306,399,16,Art.White,true);
                a.Label("This deletes the profile and its saved shapes.",505,346,14,Art.Text);
                a.Label("You can’t undo this action.",505,375,14,Art.Secondary);
            } else {
                a.Label(share?"Share code":"Profile name",503,284,13,Art.Text,true);
                a.Box(502,303,408,49,10,Art.Panel);
                a.Frame(502,303,408,49,10,problem && prompt.Text.Length>0?Art.Rgb(0xff787d):prompt.Focused?Art.Accent:Art.Track);
                a.Fit(note,504,377,400,13,problem && prompt.Text.Length>0?Art.Accent:Art.Secondary);
                if(share) a.Label("Only the design is shared. Position stays local.",504,415,13,Art.Text);
                else if(paintPanel==PanelKind.Duplicate) a.Label("Includes all saved shapes and this profile’s position.",504,415,13,Art.Text);
            }
            if(paintPanel!=PanelKind.Copy) PanelButton(PromptCancel,"Cancel");
            PanelButton(PromptAccept,names[PromptAccept],true,paintPanel==PanelKind.Remove);
        }
        void DrawPosition() {
            a.Label("Position",505,111,18,Art.White,true);
            PanelButton(DragHudBtn,"Drag HUD",textOffset:11);
            var moveInk=Available(DragHudBtn)?Art.Accent:Art.Dim;
            foreach(int d in new[]{-1,1}) {
                a.Line(738,112,738+8*d,112,moveInk);
                a.Line(738+8*d,112,738+5*d,109,moveInk);
                a.Line(738+8*d,112,738+5*d,115,moveInk);
                a.Line(738,112,738,112+8*d,moveInk);
                a.Line(738,112+8*d,735,112+5*d,moveInk);
                a.Line(738,112+8*d,741,112+5*d,moveInk);
            }
            var display=displays.Active;
            var p=settings.Active;
            a.Box(502,148,408,140,12,Art.Panel);
            int w=display==null?1920:display.Bounds.Width,h=display==null?1080:display.Bounds.Height;
            float zoom=Math.Min(178f/w,107f/h);
            float x=w*zoom,y=h*zoom;
            float mx=608+Settings.Clamp(p.X,-OffsetLimit(false),OffsetLimit(false))*zoom;
            float my=218+Settings.Clamp(p.Y,-OffsetLimit(true),OffsetLimit(true))*zoom;
            a.Box(608-x/2,218-y/2,x,y,5,Art.Background);
            a.Frame(608-x/2,218-y/2,x,y,5,Art.Dim,1.2f);
            a.Line(608,218-y/2,608,218+y/2,Art.Track,1);
            a.Line(608-x/2,218,608+x/2,218,Art.Track,1);
            a.Circle(mx,my,6,Art.Accent);a.Line(mx-10,my,mx+10,my,Art.Accent);a.Line(mx,my-10,mx,my+10,Art.Accent);
            a.Label(display==null?"No display":display.Name,720,185,15,Art.White,true);
            a.Label(display==null?"":display.Resolution,720,213,13,Art.Text);
            a.Fit(p.Name,720,248,175,13,Art.Accent,true);
            for(int i=0;i<2;i++){
                int cy=329+59*i;
                a.Label(i==0?"Horizontal  (X)":"Vertical  (Y)",504,cy-1,14,Art.Text);
                PanelButton(XMinus+i*3,"−");PanelButton(XPlus+i*3,"+");
                int id=XValue+3*i;
                a.Box(735,cy-20,126,40,9,Art.Mix(Art.Panel,Art.Hover,Highlight(id)));
                a.Frame(735,cy-20,126,40,9,editingId==id?validInput?Art.Accent:Art.Rgb(0xff787d):Art.Border);
                if(editingId!=id) a.Label(Offset(i==1)+" px",798,cy-1,14,Art.White,true,1);
            }
            bool clipped=Math.Abs(p.X)>OffsetLimit(false) || Math.Abs(p.Y)>OffsetLimit(true);
            a.Fit(problem?note:clipped?"Limited to fit this screen. Saved offsets are unchanged.":"Drag the HUD on your screen or nudge it with the arrows.",
                503,438,403,13,clipped || problem?Art.Accent:Art.Secondary);
            a.Label("Saved per profile. Hold Shift to move 10 px.",503,459,13,Art.Secondary);
            PanelButton(DefaultBtn,"Reset to center");PanelButton(DoneBtn,"Done",true);
        }
        void DrawHotkeys() {
            a.Label("Hotkeys & tray",505,111,18,Art.White,true);
            bool any=false;
            for(int i=0;i<3;i++) {
                int id=Bind+i,cy=180+65*i;
                bool listening=recording==i;
                bool conflict=shortcuts!=null && shortcuts.Conflict(i);
                any|=conflict;
                a.Label(Shortcuts.Labels[i],504,cy-1,14,Art.Text);
                a.Box(685,cy-22,225,44,10,Art.Mix(Art.Panel,Art.Hover,Highlight(id)));
                a.Frame(685,cy-22,225,44,10,listening || conflict?Art.Accent:Art.Track);
                a.Label(listening?"Press a shortcut…":Shortcuts.Describe(settings.Bindings[i]),797,cy-1,14,
                    listening || conflict?Art.Accent:Art.White,true,1);
            }
            a.Line(503,347,910,347,Art.Border,1);
            a.Label("Minimize to system tray",504,378,14,Available(TrayOption)?Art.Text:Art.Dim);
            Switch(868,379,trayAnim,TrayOption);
            string message=note!=""?note:recording>=0?"Use Ctrl or Alt with a key. Esc cancels.":any?
                "Orange shortcuts are in use. Choose a replacement.":"Click a shortcut and press a new combination.";
            a.Fit(message,503,431,401,13,problem || (any && note=="")?Art.Accent:Art.Secondary);
            a.Label("Press Backspace while recording to turn it off.",503,455,13,Art.Secondary);
            PanelButton(DefaultBtn,"Reset hotkeys");PanelButton(DoneBtn,"Done",true);
        }
    }
}
