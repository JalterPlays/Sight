using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Sight {
    // Placement is a transaction: only a completed drop or Enter changes a
    // profile. All pointer deltas are physical desktop pixels, not editor units.
    internal sealed class HudPlacement {
        internal readonly DisplayTarget Display;
        internal Point Offset {get;private set;}
        internal Point Center {
            get {return new Point(Display.Bounds.Left+Display.Bounds.Width/2+Offset.X,
                                  Display.Bounds.Top+Display.Bounds.Height/2+Offset.Y);}
        }
        Point initialPointer,initialOffset;
        internal HudPlacement(DisplayTarget display,Profile profile) {
            Display=display;
            Set(profile.X,profile.Y);
        }
        internal void Set(int x,int y) {
            var r=Display.AtOffset(x,y);
            Offset=new Point(r.X-Display.OverlayBounds.X,r.Y-Display.OverlayBounds.Y);
        }
        internal void Start(Point pointer) {
            initialPointer=pointer;initialOffset=Offset;
        }
        internal void MoveTo(Point pointer) {
            Set(initialOffset.X+pointer.X-initialPointer.X,initialOffset.Y+pointer.Y-initialPointer.Y);
        }
    }

    // The ordinary overlay always stays click-through. Only this temporary
    // positioning window receives mouse input, and only on its visible grip.
    internal sealed partial class HudGrip:Form {
        internal readonly HudPlacement Placement;
        readonly Bitmap mark;
        readonly Font title,caption;
        readonly int half,tagWidth,tagHeight;
        readonly float density;
        readonly Color accent=Art.Accent;
        bool dragging,active;
        internal bool Excluded {get;private set;}

        internal HudGrip(DisplayTarget screen,Profile profile,float scale) {
            Placement=new HudPlacement(screen,profile);
            density=Math.Max(1,Math.Min(scale,2));
            tagWidth=(int)Math.Round(226*density);
            tagHeight=(int)Math.Round(56*density);
            half=Math.Max(144,tagWidth+8);
            Text="Sight — Drag HUD";
            AccessibleDescription="Drag and release to place the crosshair. Arrow keys move one pixel. Enter saves. Escape cancels.";
            ShowInTaskbar=false;TopMost=true;
            FormBorderStyle=FormBorderStyle.None;
            AutoScaleMode=AutoScaleMode.None;
            StartPosition=FormStartPosition.Manual;
            ClientSize=new Size(2*half,2*half);
            DoubleBuffered=true;
            Cursor=Cursors.SizeAll;
            mark=Crosshair.Render(profile.Current);
            var key=Color.FromArgb(1,2,3);
            if(profile.Current.Ink.ToArgb()==key.ToArgb()) key=Color.FromArgb(2,3,4);
            BackColor=TransparencyKey=key;
            string face=Native.Windows?"Segoe UI":"Open Sans";
            title=new Font(face,14*density,FontStyle.Bold,GraphicsUnit.Pixel);
            caption=new Font(face,12*density,FontStyle.Regular,GraphicsUnit.Pixel);
            Follow();
        }
        protected override void OnHandleCreated(EventArgs e) {
            base.OnHandleCreated(e);
            Excluded=Native.Windows && Native.Supported() && Native.Exclude(Handle);
        }
        internal bool Ready() {
            if(!Native.Windows) return true; // Isolated desktop preview for UI tests.
            return Handle!=IntPtr.Zero && Excluded && Native.ExclusionConfirmed(Handle);
        }
        protected override void OnShown(EventArgs e) {
            base.OnShown(e);
            if(!Ready()) {Cancel();return;}
            Follow();
            active=true;
            Activate();
        }
        void Follow() {
            var center=Placement.Center;
            Location=new Point(center.X-half,center.Y-half);
            Invalidate();
        }
        internal void Cancel() {
            active=dragging=false;
            Capture=false;
            DialogResult=DialogResult.Cancel;
        }
        void Accept() {
            active=dragging=false;
            Capture=false;
            DialogResult=Ready()?DialogResult.OK:DialogResult.Cancel;
        }
        protected override void OnDeactivate(EventArgs e) {
            base.OnDeactivate(e);
            if(active) Cancel();
        }
        protected override void OnMouseDown(MouseEventArgs e) {
            base.OnMouseDown(e);
            if(!active || e.Button!=MouseButtons.Left) return;
            Placement.Start(PointToScreen(e.Location));
            dragging=true;
            Capture=true;
            Invalidate();
        }
        protected override void OnMouseMove(MouseEventArgs e) {
            base.OnMouseMove(e);
            if(!dragging) return;
            Placement.MoveTo(PointToScreen(e.Location));
            Follow();
        }
        protected override void OnMouseUp(MouseEventArgs e) {
            base.OnMouseUp(e);
            if(e.Button==MouseButtons.Right) {Cancel();return;}
            if(!dragging || e.Button!=MouseButtons.Left) return;
            Placement.MoveTo(PointToScreen(e.Location));
            Accept();
        }
        protected override void OnMouseCaptureChanged(EventArgs e) {
            base.OnMouseCaptureChanged(e);
            if(dragging && !Capture && Control.MouseButtons!=MouseButtons.None) Cancel();
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys keyData) {
            Keys k=keyData&Keys.KeyCode;
            if(k==Keys.Escape) {Cancel();return true;}
            if(k==Keys.Enter) {Accept();return true;}
            if(!dragging && (k==Keys.Home || k==Keys.Up || k==Keys.Down || k==Keys.Left || k==Keys.Right)) {
                int step=(keyData&Keys.Shift)==0?1:10;
                var p=Placement.Offset;
                if(k==Keys.Home) Placement.Set(0,0);
                else Placement.Set(p.X+(k==Keys.Left?-step:k==Keys.Right?step:0),
                                   p.Y+(k==Keys.Up?-step:k==Keys.Down?step:0));
                Follow();return true;
            }
            return base.ProcessCmdKey(ref msg,keyData);
        }
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;
            g.Clear(BackColor);
            if(!Ready()) {if(active) Cancel();return;}
            g.SmoothingMode=SmoothingMode.AntiAlias;
            var center=Placement.Center;
            var bounds=Placement.Display.Bounds;
            var offset=Placement.Offset;
            int radius=Math.Min(Crosshair.Center-3,(int)(38*density));
            int distance=Math.Max(Crosshair.Center+2,radius+8);
            int tx=half+Settings.Clamp(center.X-tagWidth/2,bounds.Left+4,
                Math.Max(bounds.Left+4,bounds.Right-tagWidth-4))-center.X;
            int ty=center.Y+distance+tagHeight+4<=bounds.Bottom?half+distance:half-distance-tagHeight;
            using(var dark=new SolidBrush(Art.Background))
            using(var highlight=new SolidBrush(accent))
            using(var light=new SolidBrush(Art.Text))
            using(var pen=new Pen(accent,2*density))
            using(var outline=new Pen(Art.Track,1.5f*density))
            using(var path=Art.Round(tx,ty,tagWidth,tagHeight,13*density))
            using(var fmt=new StringFormat {Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}) {
                // Remove the dark backing during a drag so the aiming point is visible.
                if(!dragging) g.FillEllipse(dark,half-radius,half-radius,2*radius,2*radius);
                for(int j=0;j<4;j++) g.DrawArc(pen,half-radius,half-radius,2*radius,2*radius,17+j*90,56);
                g.DrawImageUnscaled(mark,half-Crosshair.Center,half-Crosshair.Center);
                g.FillPath(dark,path);g.DrawPath(outline,path);
                float middle=tx+tagWidth/2f;
                string heading=dragging?"X "+offset.X+"     Y "+offset.Y:"Drag HUD";
                g.DrawString(heading,title,highlight,middle,ty+17*density,fmt);
                g.DrawString(dragging?"Release to save  ·  Esc cancels":"Drag to place  ·  Esc cancels",
                    caption,light,middle,ty+38*density,fmt);
            }
        }
        protected override void Dispose(bool disposing) {
            if(disposing) {mark.Dispose();title.Dispose();caption.Dispose();}
            base.Dispose(disposing);
        }
    }

    internal sealed partial class Studio {
        HudGrip movingHud;
        bool CanPlaceHud {
            get {return movingHud==null && !pickerOpen && !closing && !installCommitted &&
                (updateRequest==null || checkingOnLaunch) && displays.Active!=null;}
        }
        void MoveHud() {
            if(!CanPlaceHud) return;
            EndInput(true);
            CloseUpdatePanel();
            DismissIdentification();
            var display=displays.Active;
            var profile=settings.Active;
            using(var grip=new HudGrip(display,profile,scale)) {
                if(!grip.Ready()) {
                    if(inTray) RestoreEditor();
                    SetPanel(PanelKind.Position);
                    Note("Windows could not protect the HUD. Use the X and Y fields.",true);
                    return;
                }
                bool restore=Visible;
                movingHud=grip;
                pickerOpen=true;
                try {
                    RefreshDesktop();
                    if(restore) Hide();
                    if(grip.ShowDialog(this)!=DialogResult.OK || closing || display!=displays.Active ||
                       profile!=settings.Active) return;
                    Point offset=grip.Placement.Offset;
                    profile.X=offset.X;profile.Y=offset.Y;
                    ScheduleSave();
                    if(panel==PanelKind.Position) {
                        Note("");
                        AccessibilityNotifyClients(AccessibleEvents.ValueChange,ChildIndex(XValue));
                        AccessibilityNotifyClients(AccessibleEvents.ValueChange,ChildIndex(YValue));
                    }
                } finally {
                    movingHud=null;
                    pickerOpen=false;
                    if(!closing && !IsDisposed) {
                        if(restore) {Show();KeepEditorVisible();Activate();}
                        RefreshDesktop();Invalidate();
                    }
                }
            }
        }
    }
}
