using System;
using System.Drawing;
using System.Windows.Forms;

namespace Sight {
    internal sealed partial class Studio {
        readonly Func<DisplayTarget[]> connectedScreens;
        readonly Timer displayChange=new Timer{Interval=250};
        readonly Tween screenArrow=new Tween();
        DisplaySelection displays;
        ContextMenuStrip screenMenu;
        bool ScreenMenuOpen {get{return screenMenu!=null && screenMenu.Visible;}}

        string ScreenDescription {
            get {
                var screen=displays.Active;
                if(screen==null) return "No screen connected";
                string name=screen.Name+" ("+screen.Resolution+")";
                if(displays.Fallback) return "Saved screen disconnected. Using "+name+" until it reconnects.";
                return "Choose where the crosshair appears. "+name+(displays.Automatic?" is the primary screen.":".");
            }
        }
        void ReloadScreens() {
            if(movingHud!=null) movingHud.Cancel();
            DismissIdentification();
            if(ScreenMenuOpen) screenMenu.Close();
            displays=new DisplaySelection(connectedScreens(),settings.ScreenKey);
            RefreshDesktop();
            Invalidate();
            AccessibilityNotifyClients(AccessibleEvents.ValueChange,ScreenId);
        }
        void KeepEditorVisible() {
            var title=new Rectangle(Left,Top,Width,30);
            if(WindowState!=FormWindowState.Normal || Screen.AllScreens.Length==0 ||
                Array.Exists(Screen.AllScreens,s=>s.WorkingArea.IntersectsWith(title))) return;
            var r=Screen.PrimaryScreen.WorkingArea;
            Location=new Point(r.Left+Math.Max(0,(r.Width-Width)/2),r.Top+Math.Max(0,(r.Height-Height)/2));
        }
        void ChooseScreen(DisplayTarget screen) {
            settings.ScreenKey=screen==null?"":screen.Key;
            ScheduleSave();
            ReloadScreens();
        }
        void MenuChanged(bool open) {
            if(closing) return;
            screenArrow.To(open?1:0,clock(),150);
            RefreshDesktop();
            Animate();
            AccessibilityNotifyClients(AccessibleEvents.StateChange,ScreenId);
        }
        void OpenScreenMenu() {
            if(ScreenMenuOpen) {screenMenu.Close();return;}
            ReloadScreens();
            if(displays.Active==null) return;
            if(screenMenu!=null) screenMenu.Dispose();
            screenMenu=new ContextMenuStrip {
                ShowImageMargin=false, ShowCheckMargin=false, ShowItemToolTips=false,
                AccessibleName="Crosshair screen", Padding=new Padding((int)Math.Round(6*scale)),
                Renderer=new ScreenMenuRenderer()
            };
            var automatic=new ScreenRow(this,null,displays.Automatic);
            screenMenu.Items.Add(automatic);
            ToolStripItem current=automatic;
            foreach(var screen in displays.Screens) {
                bool selected=!displays.Automatic && !displays.Fallback && screen==displays.Active;
                var row=new ScreenRow(this,screen,selected);
                screenMenu.Items.Add(row);
                if(selected) current=row;
            }
            screenMenu.Items.Add(new IdentifyRow(this));
            var work=Screen.FromControl(this).WorkingArea;
            screenMenu.MaximumSize=new Size(automatic.Width+screenMenu.Padding.Horizontal,work.Height);
            screenMenu.Opened+=(s,e)=>MenuChanged(true);
            screenMenu.Closed+=(s,e)=>MenuChanged(false);
            var r=regions[ScreenId];
            screenMenu.Show(this,new Point((int)Math.Round(r.X*scale),(int)Math.Round((r.Bottom+7)*scale)));
            if(keyFocus) current.Select();
        }

        // Keep native menu navigation, scrolling, dismissal and screen reader support.
        sealed class ScreenMenuRenderer : ToolStripRenderer {
            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) {
                e.Graphics.Clear(Art.Rgb(0x22242d));
            }
            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) {
                using(var pen=new Pen(Art.Rgb(0x444856)))
                    e.Graphics.DrawRectangle(pen,0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1);
            }
        }
        sealed class ScreenRow : ToolStripMenuItem {
            readonly Studio studio;
            readonly DisplayTarget screen;
            readonly string title,detail;
            internal ScreenRow(Studio studio,DisplayTarget screen,bool chosen) {
                this.studio=studio; this.screen=screen;
                var selection=studio.displays;
                title=screen==null?"Follow primary":screen.Name;
                detail=screen==null?(selection.Fallback?"Saved screen offline. Using ":"Currently ")+
                    selection.Primary.Name:screen.Resolution+"  ·  "+screen.Position(selection.Primary);
                Text=AccessibleName=title+", "+detail;
                Checked=chosen;
                AutoSize=false;
                Size=new Size((int)Math.Round(313*studio.scale),(int)Math.Round(56*studio.scale));
                Margin=Padding.Empty;
            }
            protected override void OnClick(EventArgs e) {
                base.OnClick(e);
                studio.ChooseScreen(screen);
            }
            protected override void OnPaint(PaintEventArgs e) {
                var a=studio.a;
                var previous=a.G;
                var state=e.Graphics.Save();
                try {
                    a.Begin(e.Graphics,studio.scale);
                    float w=Width/studio.scale,h=Height/studio.scale,mid=h/2;
                    Color ink=Checked?Art.Accent:Art.Text;
                    if(Checked || Selected) a.Box(0,1,w,h-2,8,Checked?
                        Art.Alpha(Art.Accent,Selected ? .22f : .12f):Art.Hover);
                    if(screen==null) {
                        using(var pen=new Pen(ink,1.65f)) a.G.DrawArc(pen,17,mid-9,18,18,-37,294);
                        a.Line(33,mid-11,33,mid-5,ink,1.6f);
                        a.Line(33,mid-5,27,mid-5,ink,1.6f);
                    } else {
                        bool tall=screen.Bounds.Height>screen.Bounds.Width;
                        float half=tall?9:13;
                        a.Frame(26-half,mid-11,2*half,19,3,ink,1.5f);
                        a.Line(26,mid+8,26,mid+11,ink,1.5f);
                        a.Line(20,mid+11,32,mid+11,ink,1.5f);
                        a.Label(screen.Number.ToString(),26,mid-2,11,ink,true,1);
                    }
                    a.Label(title,52,mid-10,14,Checked?Art.Accent:Art.White,true);
                    a.Label(detail,52,mid+10,12,Art.Secondary);
                    if(Checked) {
                        a.Line(w-30,mid,w-26,mid+4,ink,2);
                        a.Line(w-26,mid+4,w-18,mid-5,ink,2);
                    }
                } finally {e.Graphics.Restore(state);a.G=previous;}
            }
        }

        void DrawScreenButton() {
            var b=regions[ScreenId];
            var screen=displays.Active;
            float hover=ScreenMenuOpen?1:Highlight(ScreenId);
            var ink=displays.Fallback || ScreenMenuOpen?Art.Accent:Art.Text;
            a.Box(b.X,b.Y,b.Width,b.Height,9,Art.Mix(Art.Panel,Art.Hover,hover));
            a.Frame(b.X,b.Y,b.Width,b.Height,9,ScreenMenuOpen?Art.Accent:Art.Mix(Art.Border,Art.Dim,.7f*hover));
            a.Frame(266,26,17,12,2,ink,1.5f);
            a.Line(274.5f,38,274.5f,41,ink,1.5f);a.Line(270,41,279,41,ink,1.5f);
            a.Label(screen==null?"No screen":screen.Name,294,33,13,Art.White,true);
            if(screen!=null) {
                string info=displays.Fallback?"Temporary":displays.Automatic?"Auto":
                    (screen.Number>=10?screen.Resolution.Replace(" ",""):screen.Resolution);
                a.Label(info,428,33,12,displays.Fallback?Art.Accent:Art.Secondary,false,2);
            }
            float tilt=2.25f*(1-2*screenArrow.Get(time));
            a.Line(441,34-tilt,446,34+tilt,ink,1.6f);
            a.Line(446,34+tilt,451,34-tilt,ink,1.6f);
        }
    }
}
