using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace Sight {
    internal sealed partial class Studio : Form {
        readonly Settings settings;
        readonly Func<double> clock;
        readonly Timer frames=new Timer{Interval=15};
        readonly ToolTip hint=new ToolTip{InitialDelay=550,ReshowDelay=120,AutoPopDelay=4500};
        readonly Overlay layer;
        readonly float scale;
        Art a;
        Bitmap mark, previewMark;
        double time;
        bool allowMotion, enabled, hot, secure, covered, shown, closing, editing, pickerOpen;
        int focused=-1,hovered=-1,pressed=-1;
        bool keyFocus, sliding, repaintAfterTransition;
        readonly float[] previousMix=new float[3];
        readonly Tween sceneAnim=new Tween(), sceneFade=new Tween(1), zoomAnim=new Tween(),
            shapeAnim=new Tween(), pulse=new Tween(1), resetAnim=new Tween(1),
            enabledAnim=new Tween(), outlineAnim=new Tween(), motionAnim=new Tween();
        readonly Tween[] hovers=new Tween[Count], sliders=new Tween[5];
        readonly List<Tween> animations=new List<Tween>();
        bool Motion {get{return allowMotion && settings.Animate;}}

        internal Studio(Settings s,Func<double> readClock=null,float forcedScale=0,
                        Func<DisplayTarget[]> readScreens=null) {
            settings=s;
            connectedScreens=readScreens??DisplayTarget.Connected;
            displays=new DisplaySelection(connectedScreens(),s.ScreenKey);
            var stopwatch=Stopwatch.StartNew();
            clock=readClock??(()=>stopwatch.Elapsed.TotalMilliseconds);
            Text="Sight — Crosshair editor";
            BackColor=Art.Background;
            AutoScaleMode=AutoScaleMode.None;
            FormBorderStyle=FormBorderStyle.None;
            MaximizeBox=false;
            MinimizeBox=true;
            StartPosition=FormStartPosition.Manual;
            DoubleBuffered=true;
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint,true);
            using(var stream=typeof(Studio).Assembly.GetManifestResourceStream("Sight.ico"))
            using(var icon=new Icon(stream,32,32)) Icon=(Icon)icon.Clone();
            var area=Screen.PrimaryScreen.WorkingArea;
            float dpi;
            using(var g=Graphics.FromHwnd(IntPtr.Zero)) dpi=g.DpiX/96f;
            scale=forcedScale>0?forcedScale:Math.Min(dpi,Math.Min((area.Width-12f)/W,(area.Height-12f)/H));
            ClientSize=new Size((int)Math.Round(W*scale),(int)Math.Round(H*scale));
            Location=new Point(area.Left+(area.Width-Width)/2,area.Top+(area.Height-Height)/2);
            enabled=Native.Windows;
            allowMotion=Native.MotionAllowed();
            if(Native.Windows) layer=new Overlay();
            LayoutItems();
            SetUpField();
            a=new Art(scale);
            animations.AddRange(new[]{sceneAnim,sceneFade,zoomAnim,shapeAnim,pulse,resetAnim,enabledAnim,outlineAnim,motionAnim,updateReveal,screenArrow});
            displayChange.Tick+=(sender,e)=>{
                displayChange.Stop();
                if(closing) return;
                ReloadScreens();
                KeepEditorVisible();
            };
            for(int i=0;i<Count;i++) animations.Add(hovers[i]=new Tween());
            for(int i=0;i<5;i++) animations.Add(sliders[i]=new Tween());
            frames.Tick+=(sender,e)=>{
                double now=clock();
                bool transitioning=animations.Exists(t=>t.Running(now));
                if(!Spinner && !transitioning) frames.Stop();
                if(Spinner && !transitioning && !repaintAfterTransition) {
                    Invalidate(new Rectangle((int)(505*scale),(int)(22*scale),(int)(25*scale),(int)(25*scale)));
                } else Invalidate();
                repaintAfterTransition=transitioning;
            };
            mark=Crosshair.Render(settings);
            previewMark=Crosshair.Render(settings,true);
            Sync(false);
        }
        protected override CreateParams CreateParams {
            get {
                var p=base.CreateParams;
                if(Native.Windows) p.Style|=0x20000; // Allow taskbar minimize on a borderless window.
                return p;
            }
        }
        protected override void OnShown(EventArgs e) {
            base.OnShown(e);
            shown=true;
            if(Native.Windows) {
                hot=Native.RegisterHotKey(Handle,1,0x4003,0x58);
                int round=2;
                Native.DwmSetWindowAttribute(Handle,33,ref round,4);
            }
            RefreshDesktop();
            Pulse(pulse,300);
            Animate();
        }
        protected override void OnActivated(EventArgs e) {
            base.OnActivated(e); editing=true; RefreshDesktop();
        }
        protected override void OnDeactivate(EventArgs e) {
            base.OnDeactivate(e); editing=false; RefreshDesktop();
        }
        protected override void OnLocationChanged(EventArgs e) { base.OnLocationChanged(e); RefreshDesktop(); }
        protected override void OnResize(EventArgs e) {
            base.OnResize(e);
            if(!shown || closing) return;
            if(WindowState==FormWindowState.Minimized) Finish();
            RefreshDesktop();
        }
        void RefreshDesktop() {
            if(!shown || closing) return;
            var target=displays.Active==null?Rectangle.Empty:displays.Active.OverlayBounds;
            covered=pickerOpen || (ScreenMenuOpen && screenMenu.Bounds.IntersectsWith(target)) ||
                (editing && WindowState!=FormWindowState.Minimized && Bounds.IntersectsWith(target));
            if(layer==null) return;
            layer.RefreshMark(mark,settings,target,enabled,covered);
            secure=layer.Protected;
            float targetState=secure?1:0;
            enabledAnim.To(targetState,clock(),165);
            Animate();
        }
        void Finish() {
            frames.Stop();
            foreach(var t in animations) t.Finish();
        }
        void Animate() {
            if(closing || !shown) return;
            if(!Motion || WindowState==FormWindowState.Minimized) Finish();
            else if(Spinner || animations.Exists(t=>t.Running(clock()))) frames.Start();
            Invalidate();
        }
        void Pulse(Tween t,int ms) {
            t.Snap(0); t.To(1,clock(),ms);
        }
        void Sync(bool smooth) {
            double now=clock();
            int duration=smooth && Motion?210:0;
            shapeAnim.To((int)settings.Style,now,duration);
            sceneAnim.To(settings.Scene,now,duration);
            zoomAnim.To(1<<settings.Zoom,now,duration);
            outlineAnim.To(settings.Outline?1:0,now,duration);
            motionAnim.To(Motion?1:0,now,duration);
            for(int i=0;i<5;i++){
                int min=settings.Minimum(i);
                sliders[i].To((settings.Values[i]-min)/(float)(Settings.Max[i]-min),now,duration);
            }
        }
        void UpdateMark(bool smooth,bool flash) {
            var last=mark;
            previewMark.Dispose();
            mark=Crosshair.Render(settings);
            previewMark=Crosshair.Render(settings,true);
            Sync(smooth);
            if(flash) Pulse(pulse,280);
            RefreshDesktop();
            last.Dispose();
            Animate();
        }
        void Slide(int index,int value,bool smooth) {
            if(!settings.Enabled(index)) return;
            int before=settings.Values[index];
            settings.Set(index,value);
            if(before!=settings.Values[index]) UpdateMark(smooth,false);
        }
        void Drag(int index,float x) {
            int min=settings.Minimum(index);
            int target=(int)Math.Round(min+(x-615)/214*(Settings.Max[index]-min));
            Slide(index,target,false);
        }
        void ActivateItem(int id) {
            if(!Available(id)) return;
            if(id>=CheckId) {HandleUpdate(id);return;}
            CloseUpdatePanel();
            if(id==ScreenId) {OpenScreenMenu();return;}
            if(id==CloseBtn) {Close();return;}
            if(id==MinBtn) {WindowState=FormWindowState.Minimized;return;}
            if(id==OverlayBtn) {
                if(!enabled || secure) enabled=!enabled;
                RefreshDesktop();return;
            }
            if(id==AnimateId) {
                settings.Animate=!settings.Animate;
                Sync(true); Animate();return;
            }
            if(id==Minus || id==Plus) {
                settings.Zoom+=id==Plus?1:-1;
                Sync(true); Animate();return;
            }
            if(id>=SceneId && id<SceneId+3) {
                if(settings.Scene!=id-SceneId) {
                    for(int i=0;i<3;i++) previousMix[i]=SceneWeight(i,clock());
                    settings.Scene=id-SceneId;
                    Pulse(sceneFade,310);
                    Sync(true);Animate();
                }
                return;
            }
            if(id==ResetId){settings.Reset();Pulse(resetAnim,380);}
            else if(id==OutlineId) settings.Outline=!settings.Outline;
            else if(id>=ShapeId && id<ShapeId+5) settings.Choose((Shape)(id-ShapeId));
            else if(id>=ShadeId && id<ShadeId+7) settings.Ink=Settings.Palette[id-ShadeId];
            else if(id==Hex || id>=Slider && id<Slider+5) {StartInput(id);return;}
            else if(id==MoreColor) {
                pickerOpen=true;
                RefreshDesktop();
                try {
                    using(var d=new ColorDialog{Color=settings.Ink,FullOpen=true,AnyColor=true}){
                        if(d.ShowDialog(this)!=DialogResult.OK) return;
                        settings.Ink=d.Color;
                    }
                } finally { pickerOpen=false;RefreshDesktop(); }
            } else return;
            UpdateMark(true,true);
        }
        int Hit(Point p) {
            int x=(int)Math.Floor(p.X/scale),y=(int)Math.Floor(p.Y/scale);
            if(update!=null && updateBounds.Contains(x,y)){
                for(int i=DismissUpdate;i<Count;i++) if(regions[i].Contains(x,y)) return i;
                return -1;
            }
            for(int i=0;i<=AccessId;i++) if(regions[i].Contains(x,y)) return i;
            return -1;
        }
        void HoverItem(int item) {
            if(hovered==item) return;
            double now=clock();
            if(hovered>=0) hovers[hovered].To(0,now,150);
            hovered=item;
            string note="";
            bool slider=item>=Slider && item<Slider+5;
            if(item>=0){
                if(Available(item)) hovers[item].To(1,now,125);
                if(item==AnimateId && !allowMotion) note="Animations are disabled in Windows settings.";
                else if(item==OverlayBtn && enabled && !secure) note="Retry Windows capture exclusion";
                else if(item==ScreenId) note=ScreenDescription;
                else if(slider) note=Available(item)?"Drag the track, click the value to type, or use the arrow keys.":"This shape does not use "+ItemLabel(item).ToLowerInvariant()+".";
                else if(item==CheckId) note="Install the latest release and restart Sight if an update is available.";
                else if(item==AccessId) note=keyVisible?"Manage private GitHub access":"View releases on GitHub";
                else if(item==Hex) note="Type a six-digit hex color";
                else if(item==MoreColor) note="Choose a custom color";
                else if(item==ResetId) note="Restore the default crosshair. Keep the preview settings.";
                else if(item==Minus || item==Plus) note="Change preview magnification only";
                else note=ItemLabel(item);
            }
            hint.SetToolTip(this,note);
            Cursor=Available(item)?(slider?Cursors.SizeWE:Cursors.Hand):Cursors.Default;
            Animate();
        }
        protected override void OnMouseMove(MouseEventArgs e) {
            base.OnMouseMove(e);
            if(sliding) Drag(pressed-Slider,e.X/scale);
            else {
                int id=Hit(e.Location);
                HoverItem(id);
                if(id==Hex || (id>=Slider && id<Slider+5 && Available(id)))
                    Cursor=id==Hex || e.X/scale>=848?Cursors.IBeam:e.X/scale<598?Cursors.Default:Cursors.SizeWE;
            }
        }
        protected override void OnMouseLeave(EventArgs e) {
            base.OnMouseLeave(e); if(!sliding) HoverItem(-1);
        }
        protected override void OnMouseDown(MouseEventArgs e) {
            base.OnMouseDown(e);
            if(e.Button!=MouseButtons.Left) return;
            EndInput(true);
            int id=Hit(e.Location);
            if(update!=null && !updateBounds.Contains((int)(e.X/scale),(int)(e.Y/scale))) CloseUpdatePanel();
            if(!Available(id)) return;
            hint.Hide(this);
            keyFocus=false;
            pressed=focused=id; Capture=true;
            if(id>=Slider && id<Slider+5) {
                float x=e.X/scale;
                sliding=x>=598 && x<=842;
                if(sliding) Drag(id-Slider,x);
                else keyFocus=true;
            }
            Invalidate();
        }
        protected override void OnMouseCaptureChanged(EventArgs e) {
            base.OnMouseCaptureChanged(e);
            if(!Capture && pressed>=0 && Control.MouseButtons!=MouseButtons.None) {
                pressed=-1;sliding=false;Invalidate();
            }
        }
        protected override void OnMouseUp(MouseEventArgs e) {
            base.OnMouseUp(e);
            if(e.Button!=MouseButtons.Left) return;
            int id=pressed;
            bool handleClick=id<Slider || id>=Slider+5 || (!sliding && e.X/scale>=848);
            pressed=-1; sliding=false; Capture=false;
            if(handleClick && id>=0 && id==Hit(e.Location)) ActivateItem(id);
            if(!closing && !IsDisposed) {HoverItem(Hit(e.Location));Invalidate();}
        }
        protected override void OnMouseWheel(MouseEventArgs e) {
            base.OnMouseWheel(e);
            int i=Hit(e.Location)-Slider;
            if(i>=0 && i<5) Slide(i,settings.Values[i]+Math.Sign(e.Delta),true);
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys keyData) {
            Keys k=keyData&Keys.KeyCode;
            if(editingId>=0) {
                if(InputKey(k)) return true;
                if(k!=Keys.Tab) return base.ProcessCmdKey(ref msg,keyData);
            }
            if(k==Keys.Escape && updateRequest!=null) {CancelUpdate();return true;}
            if(k==Keys.Escape && update!=null) {CloseUpdatePanel();return true;}
            if(k==Keys.Tab) {
                int dir=(keyData&Keys.Shift)!=0?-1:1;
                if(update!=null) {
                    if(focused<DismissUpdate) focused=dir>0?DismissUpdate:UpdateAction;
                    else focused=DismissUpdate+(focused-DismissUpdate+3+dir)%3;
                    keyFocus=true; Invalidate();
                    AccessibilityNotifyClients(AccessibleEvents.Focus,focused);
                    return true;
                }
                if(focused<0 && dir<0) focused=0;
                do focused=(focused+Count+dir)%Count; while(!Available(focused));
                keyFocus=true; Invalidate();
                AccessibilityNotifyClients(AccessibleEvents.Focus,focused);
                return true;
            }
            if(k==Keys.Escape) {keyFocus=false;Invalidate();return true;}
            if(focused>=0 && Available(focused)) {
                if(focused==ScreenId && (k==Keys.Down || k==Keys.Up || keyData==Keys.F4)) {
                    keyFocus=true;
                    ActivateItem(ScreenId);return true;
                }
                if(k==Keys.Enter || k==Keys.Space) {ActivateItem(focused);return true;}
                int d=k==Keys.Left||k==Keys.Down?-1:k==Keys.Right||k==Keys.Up?1:0;
                int i=focused-Slider;
                if(i>=0 && i<5 && (d!=0 || k==Keys.Home || k==Keys.End)){
                    keyFocus=true;
                    int n=k==Keys.Home?settings.Minimum(i):k==Keys.End?Settings.Max[i]:
                        settings.Values[i]+d*((keyData&Keys.Shift)==0?1:5);
                    Slide(i,n,true);Invalidate();return true;
                }
            }
            return base.ProcessCmdKey(ref msg,keyData);
        }
        protected override void WndProc(ref Message m) {
            if(m.Msg==0x312 && m.WParam.ToInt32()==1 && hot){ActivateItem(OverlayBtn);return;}
            base.WndProc(ref m);
            if(!shown || closing) return;
            if(m.Msg==0x84 && Native.Windows && m.Result==(IntPtr)1) {
                long packed=m.LParam.ToInt64();
                Point pt=PointToClient(new Point((short)packed,(short)(packed>>16)));
                if(pt.Y>=0 && pt.Y<67*scale && Hit(pt)<0) m.Result=(IntPtr)2;
            }
            const int DisplayChange=0x7e,DeviceChange=0x219,DeviceNodesChanged=7;
            if(m.Msg==DisplayChange || (m.Msg==DeviceChange && m.WParam.ToInt64()==DeviceNodesChanged)) {
                // Let Windows finish its display changes and WinForms invalidate its screen cache.
                displayChange.Stop();
                displayChange.Start();
            }
            if(m.Msg==0x31e) RefreshDesktop();
            if(m.Msg==0x1a) {allowMotion=Native.MotionAllowed();Sync(false);Animate();}
        }
        protected override void OnFormClosing(FormClosingEventArgs e) {
            EndInput(true);
            base.OnFormClosing(e);
        }
        protected override void OnFormClosed(FormClosedEventArgs e) {
            closing=true;
            if(updateRequest!=null) updateRequest.Cancel();
            frames.Stop();
            if(hot) Native.UnregisterHotKey(Handle,1);
            if(layer!=null) layer.Hide();
            if(Native.Windows && !installCommitted && !settings.Save() && e.CloseReason==CloseReason.UserClosing)
                MessageBox.Show("Windows could not save these preferences.","Sight");
            base.OnFormClosed(e);
        }
        protected override void Dispose(bool disposing) {
            if(disposing && !closing) closing=true;
            if(disposing && a!=null) {
                if(updateRequest!=null) updateRequest.Cancel();
                frames.Dispose();hint.Dispose();displayChange.Dispose();
                if(screenMenu!=null) screenMenu.Dispose();
                if(layer!=null) layer.Dispose();
                mark.Dispose();previewMark.Dispose();field.Font.Dispose();a.Dispose();a=null;
            }
            base.Dispose(disposing);
        }
    }
}
