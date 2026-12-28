using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Sight {
    internal sealed partial class Studio {
        readonly Timer identifyDelay=new Timer {Interval=2300};
        readonly List<DisplayBadge> badges=new List<DisplayBadge>();
        void Identify() {
            DismissIdentification();
            ReloadScreens();
            foreach(var screen in displays.Screens) {
                var badge=new DisplayBadge(screen,displays.Active==screen);
                badges.Add(badge);
                badge.Show();
            }
            identifyDelay.Start();
        }
        void DismissIdentification() {
            identifyDelay.Stop();
            foreach(var badge in badges) badge.Dispose();
            badges.Clear();
        }
        sealed class IdentifyRow:ToolStripMenuItem {
            readonly Studio studio;
            internal IdentifyRow(Studio owner) {
                studio=owner;
                AutoSize=false; Margin=Padding.Empty;
                Text=AccessibleName="Identify screens";
                Size=new Size((int)Math.Round(313*studio.scale),(int)Math.Round(46*studio.scale));
            }
            protected override void OnClick(EventArgs e) {base.OnClick(e);studio.Identify();}
            protected override void OnPaint(PaintEventArgs e) {
                var a=studio.a;
                var previous=a.G;
                var state=e.Graphics.Save();
                try {
                    a.Begin(e.Graphics,studio.scale);
                    a.Line(12,2,301,2,Art.Track,1);
                    if(Selected) a.Box(0,6,313,40,8,Art.Hover);
                    a.Frame(15,17,22,15,3,Art.Accent,1.5f);
                    a.Label("1",26,24,11,Art.Accent,true,1);
                    a.Line(23,35,29,35,Art.Accent);
                    a.Label("Identify screens",52,25,14,Art.Accent,true);
                } finally {e.Graphics.Restore(state);a.G=previous;}
            }
        }
    }

    // The short-lived labels are separate from the overlay. They also work
    // when the user has deliberately turned their crosshair off.
    internal sealed class DisplayBadge:Form {
        readonly DisplayTarget screen;
        readonly bool active;
        internal DisplayBadge(DisplayTarget display,bool selected) {
            screen=display;active=selected;
            FormBorderStyle=FormBorderStyle.None;
            StartPosition=FormStartPosition.Manual;
            ShowInTaskbar=false;TopMost=true;
            AutoScaleMode=AutoScaleMode.None;
            BackColor=Art.Background;
            Opacity=.985;
            DoubleBuffered=true;
            var r=screen.Bounds;
            int unit=Settings.Clamp(Math.Min(r.Width,r.Height)/9,94,220);
            Size=new Size(unit*2,unit);
            Location=new Point(r.Left+(r.Width-Width)/2,r.Top+Math.Max(0,(r.Height-Height)/4));
            Text=screen.Name;
        }
        protected override bool ShowWithoutActivation {get{return true;}}
        protected override CreateParams CreateParams {
            get {var p=base.CreateParams;p.ExStyle|=0x080800A0;return p;}
        }
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.ScaleTransform(Height/120f,Height/120f);
            string face=Native.Windows?"Segoe UI":"Open Sans";
            using(var pen=new Pen(active?Art.Accent:Art.Track,4))
            using(var font=new Font(face,54,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var caption=new Font(face,15,FontStyle.Regular,GraphicsUnit.Pixel))
            using(var brush=new SolidBrush(active?Art.Accent:Art.White))
            using(var format=new StringFormat {Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}){
                g.DrawRectangle(pen,2,2,236,116);
                g.DrawString(screen.Number.ToString(),font,brush,120,45,format);
                g.DrawString(screen.Resolution+(screen.Primary?"  ·  Primary":""),caption,Brushes.White,120,92,format);
            }
        }
    }
}
