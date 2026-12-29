using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Sight {
    internal sealed partial class Studio {
        // Launch tests never contact GitHub, save real preferences or install a package.
        static void WithWindow(Action<Studio> exercise) {
            string key=TemporarySettings();
            try {
                var options=new Settings(key){OverlayOn=false,Bindings=new Keys[3],Animate=false};
                using(var w=new Studio(options)) {
                    w.Show();Application.DoEvents();
                    exercise(w);
                    if(!w.IsDisposed) w.Close();
                    Application.DoEvents();
                }
            } finally {Registry.CurrentUser.DeleteSubKey(key,false);}
        }

        void LaunchInteraction(bool clickWhileChecking,string snapshots) {
            int checks=0,downloads=0;
            var result=new TaskCompletionSource<UpdateResult>();
            var transfer=new TaskCompletionSource<Installer>();
            checkForUpdates=token=>{Interlocked.Increment(ref checks);return result.Task;};
            prepareUpdate=(plan,progress,token)=>{
                Interlocked.Increment(ref downloads);
                token.Register(()=>transfer.TrySetCanceled());
                return transfer.Task;
            };
            OnLaunch(new string[0]);
            OnLaunch(new string[0]);
            PumpUntil(()=>checks>0);
            Check(checks==1 && checkingOnLaunch && Available(ScreenId) && Available(CheckId) && update==null,
                "Startup checks only once and leaves the editor interactive");
            Press(PositionBtn);
            Check(Available(DragHudBtn),"A background check does not lock HUD placement");
            Key(Keys.Escape);
            Check(panel==PanelKind.Closed && checkingOnLaunch && !updateRequest.IsCancellationRequested,
                "Escape belongs to the editor during the silent check");
            if(clickWhileChecking) {
                Press(CheckId);
                Check(!checkingOnLaunch && !Available(CheckId),"An explicit update click joins the pending request");
                result.SetResult(Release("v2.5.0"));
            } else {
                Press(ProfilesBtn);Press(CreateBtn);
                prompt.Text="Unfinished profile";
                result.SetResult(Release("v2.5.0"));
                PumpUntil(()=>updateRequest==null);
                Check(update==null && downloads==0 && AvailableVersion=="2.5.0" && PromptOpen &&
                    prompt.Text=="Unfinished profile","A newer release never interrupts typing or downloads by itself");
                Check(ItemLabel(CheckId)=="Install Sight 2.5.0" && UpdateTip.Contains("2.5.0"),
                    "Version is exposed to assistive technology and mouse users");
                SetPanel(PanelKind.Closed);
                if(snapshots!=null) Snap(System.IO.Path.Combine(snapshots,"new-release.png"));
                if(!Native.Windows) SetUpTray();
                HideToTray();Application.DoEvents();
                BuildTrayMenu();
                Check(trayMenu.Items[5].Text=="Install Sight 2.5.0","The tray exposes the available release");
                RestoreEditor();
                OnLaunch(new string[0]);
                Check(checks==1 && updateRequest==null && downloads==0,"Restoring the editor does not repeat a check");
                Press(CheckId);
            }
            PumpUntil(()=>downloads==1 && update!=null);
            Check(checks==(clickWhileChecking?1:2) && update.State==UpdateState.Newer && downloadPercent==0,
                "Only a user action starts a single verified transfer");
            Key(Keys.Escape);
            PumpUntil(()=>updateRequest==null);
            Check(transfer.Task.IsCanceled && update==null && updateAvailable!=null,
                "Cancellation keeps the update available for a later retry");
        }

        static void LaunchChecks(string snapshots) {
            WithWindow(w=>w.LaunchInteraction(false,snapshots));
            WithWindow(w=>w.LaunchInteraction(true,null));
            foreach(var state in new[]{UpdateState.Current,UpdateState.NoRelease,UpdateState.Offline,
                UpdateState.Timeout,UpdateState.RateLimit,UpdateState.Access,UpdateState.Signature}) {
                WithWindow(w=>{
                    int calls=0;
                    w.checkForUpdates=token=>{
                        Interlocked.Increment(ref calls);
                        if(state==UpdateState.Offline) throw new System.Net.Http.HttpRequestException();
                        return Task.FromResult(new UpdateResult(state));
                    };
                    w.OnLaunch(new string[0]);
                    PumpUntil(()=>w.updateRequest==null);
                    Check(calls==1 && !w.checkingOnLaunch && w.update==null && w.AvailableVersion==null &&
                        w.Available(CheckId),"Background check stays quiet for "+state);
                });
            }
            foreach(string arg in new[]{"--sight-updated","--sight-restored","--sight-apply"}) {
                WithWindow(w=>{
                    w.checkForUpdates=token=>Task.FromResult(new UpdateResult(UpdateState.Current));
                    w.OnLaunch(new[]{arg});
                    Check(w.launchHandled && w.updateRequest==null && w.update==null,"No startup check on "+arg);
                });
            }
            WithWindow(w=>{
                var pending=new TaskCompletionSource<UpdateResult>();
                w.checkForUpdates=t=>pending.Task;
                w.OnLaunch(new string[0]);
                var token=w.updateRequest.Token;
                w.Close();
                Check(token.IsCancellationRequested,"Closing cancels the startup request");
                pending.TrySetCanceled();
            });
            Console.WriteLine("Launch checks passed, including offline and in-flight update clicks");
        }

        static void PlacementGeometry() {
            var library=new Library();
            var p=library.Active;
            p.X=-1300;p.Y=710;
            var restored=Library.Unpack(library.Pack()).Active;
            Check(restored.X==p.X && restored.Y==p.Y,"Save offsets beyond 500 pixels");
            var screen=new DisplayTarget("4K",2,new Rectangle(-3840,-960,3840,2160),false);
            var placement=new HudPlacement(screen,p);
            Check(placement.Center==new Point(-3220,830),"Correct origin on a high-resolution left-hand monitor");
            placement.Start(new Point(-3205,841));
            placement.MoveTo(new Point(-1165,-609));
            Check(placement.Offset==new Point(740,-740) && placement.Center==new Point(-1180,-620),
                "Keep the initial grab point and independent signed axes");
            placement.MoveTo(new Point(8000,-8000));
            Check(placement.Center==new Point(-64,-896),"Constrain the entire overlay to the chosen display");
            placement.MoveTo(new Point(-8000,8000));
            Check(placement.Center==new Point(-3776,1136),"Constrain the opposite edge");
            placement.MoveTo(new Point(-3205,841));
            Check(placement.Offset==new Point(-1300,710),"No accumulated drift after crossing a display edge");
            var small=new DisplayTarget("temporary",1,new Rectangle(0,0,1280,720),true);
            var temporary=new HudPlacement(small,p);
            Check(temporary.Center==new Point(64,656) && p.X==-1300 && p.Y==710,
                "Opening placement on a smaller screen keeps the saved profile intact");
        }

        // Drive the actual modal form on the UI thread. No global mouse or
        // keyboard events are sent to other applications on the desktop.
        void ExerciseGrip(Action<HudGrip> action) {
            bool entered=false;
            Exception failure=null;
            using(var timer=new System.Windows.Forms.Timer{Interval=40}) {
                var elapsed=System.Diagnostics.Stopwatch.StartNew();
                timer.Tick+=(s,e)=>{
                    var grip=movingHud;
                    if(grip==null) return;
                    if(!grip.Visible || !grip.IsActiveForTest) {
                        if(elapsed.ElapsedMilliseconds>5000) grip.Cancel();
                        return;
                    }
                    timer.Stop();
                    entered=true;
                    try {
                        Check(!Visible && pickerOpen && !CanPlaceHud && (layer==null || !layer.Visible),
                            "The placement window replaces both desktop overlay and editor");
                        Check(!Native.Windows || grip.Excluded && grip.Ready(),"Windows protects the placement window");
                        action(grip);
                        Check(grip.DialogResult!=DialogResult.None,"The action finished placement");
                    } catch(Exception ex) {
                        failure=ex;
                        grip.Cancel();
                    }
                };
                timer.Start();
                if(inTray) {
                    BuildTrayMenu();
                    Check(trayMenu.Items[4].Text=="Drag HUD" && trayMenu.Items[4].Enabled,"Tray placement command");
                    trayMenu.Items[4].PerformClick();
                    Application.DoEvents();
                } else Press(DragHudBtn);
            }
            if(failure!=null) throw failure;
            Check(entered && movingHud==null && !pickerOpen && Visible!=inTray,"Placement returns to the existing editor or tray state");
        }

        void HudInteraction() {
            Func<int,int,Point> pt=(x,y)=>new Point((int)(x*scale),(int)(y*scale));
            Check(EditorDragArea(pt(233,33)) && EditorDragArea(pt(110,280)),"Move the editor by its handle or preview");
            Check(!EditorDragArea(pt(300,35)) && !EditorDragArea(pt(515,30)) && !EditorDragArea(pt(123,510)) &&
                !EditorDragArea(pt(660,274)) && !EditorDragArea(pt(140,120)),"Controls never initiate a window drag");
            ShowUpdate(new UpdateResult(UpdateState.Current));
            Check(!EditorDragArea(pt(310,155)),"A popup blocks dragging through to the preview");
            CloseUpdatePanel();
            if(Native.Windows) {
                Point desktop=PointToScreen(pt(120,240));
                var msg=Message.Create(Handle,0x84,IntPtr.Zero,new IntPtr((desktop.Y<<16)|(desktop.X&0xffff)));
                WndProc(ref msg);
                Check(msg.Result==new IntPtr(2),"Windows treats the editor preview as a draggable caption");
            }
            Check(!Present(DragHudBtn),"Placement is opt-in");
            Press(PositionBtn);
            Check(Available(DragHudBtn) && AccessibilityObject.GetChild(ChildIndex(DragHudBtn)).Description.Contains("Escape"),
                "Placement is discoverable and explains cancellation");
            if(Native.Windows) {
                using(var probe=new HudGrip(displays.Active,settings.Active,scale)) {
                    if(!probe.Ready()) {
                        Press(DragHudBtn);
                        Check(Visible && !pickerOpen && movingHud==null && problem && settings.Active.X==0,
                            "If protection fails, refuse placement and keep manual offsets");
                        Console.WriteLine("Windows declined capture exclusion, exercised HUD fallback");
                        return;
                    }
                }
            }
            var active=settings.Active;
            ExerciseGrip(g=>{
                g.BeginDragForTest(73,-34);
                Check(active.X==0 && active.Y==0 && g.Placement.Offset==new Point(73,-34),
                    "Mouse movement previews without changing saved offsets");
                g.DropForTest();
            });
            Check(active.X==73 && active.Y==-34 && !enabled && panel==PanelKind.Position,
                "Commit the drop without enabling a disabled overlay");
            Check(settings.Profiles.Items[1].X==0 && settings.Profiles.Items[1].Y==0,"Drag only the active profile");
            ExerciseGrip(g=>{g.BeginDragForTest(-90,40);g.KeyForTest(Keys.Escape);});
            Check(active.X==73 && active.Y==-34,"Escape restores the exact original position");
            ExerciseGrip(g=>{g.BeginDragForTest(30,15);ReloadScreens();});
            Check(active.X==73 && active.Y==-34,"Changing screens cancels a drag");
            ExerciseGrip(g=>{
                g.KeyForTest(Keys.Home);g.KeyForTest(Keys.Left|Keys.Shift);g.KeyForTest(Keys.Down);g.KeyForTest(Keys.Enter);
            });
            Check(active.X==-10 && active.Y==1,"Home, a ten-pixel nudge, a one-pixel nudge and Enter");
            if(!Native.Windows) SetUpTray();
            HideToTray();Application.DoEvents();
            ToggleOverlay();
            ExerciseGrip(g=>{g.BeginDragForTest(12,16);g.DropForTest();});
            Check(active.X==2 && active.Y==17 && inTray && enabled && tray.Visible,"A tray drag preserves the tray and overlay");
            if(Native.Windows) Check(layer.Visible && layer.Protected && layer.Bounds==displays.Active.AtOffset(2,17),
                "Protected click-through overlay returns to the new desktop coordinates");
            RestoreEditor();
            Press(DefaultBtn);
            Check(active.X==0 && active.Y==0,"Reset to center still works after a drag");
            Console.WriteLine("HUD drag, cancel, keyboard, display change and tray passed. Windows capture exclusion={0}",Native.Windows);
        }
    }

    internal sealed partial class HudGrip {
        internal bool IsActiveForTest {get{return active;}}
        internal void BeginDragForTest(int dx,int dy) {
            OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,half+5,half-4,0));
            OnMouseMove(new MouseEventArgs(MouseButtons.Left,0,half+5+dx,half-4+dy,0));
        }
        internal void DropForTest() {
            OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,half+5,half-4,0));
        }
        internal void KeyForTest(Keys keys) {
            var msg=new Message();
            ProcessCmdKey(ref msg,keys);
        }
    }
}
