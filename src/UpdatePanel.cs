using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Sight {
    internal sealed partial class Studio {
        readonly Rectangle updateBounds=new Rectangle(285,75,385,163);
        readonly Tween updateReveal=new Tween(1);
        Func<CancellationToken,Task<UpdateResult>> checkForUpdates=Updates.CheckAsync;
        CancellationTokenSource updateRequest;
        UpdateResult update;
        string updateTitle, updateDetail, updateHint;
        bool Spinner {get{return updateRequest!=null && Motion && WindowState!=FormWindowState.Minimized;}}
        bool userCancelled, launchHandled, checkingOnLaunch;
        UpdateResult updateAvailable;
        Action<string> launchPage=url=>{using(Process.Start(new ProcessStartInfo(url){UseShellExecute=true})) {}};

        // Start once after the editor is shown. Restoring from the tray and
        // completing or rolling back an install must not start a second check.
        internal void OnLaunch(string[] args) {
            if(launchHandled || closing || IsDisposed) return;
            launchHandled=true;
            if(args.Length>0 && (args[0]=="--sight-updated" || args[0]=="--sight-restored" ||
                args[0]=="--sight-apply")) {
                LegacyUpdate.Acknowledge(args,this);
                return;
            }
            BeginUpdateCheck(true);
        }
        string AvailableVersion {
            get {return updateAvailable==null?null:Updates.Display(updateAvailable.Remote);}
        }
        string UpdateTip {
            get {
                if(updateRequest!=null) return "Checking GitHub for a new release…";
                if(updateAvailable!=null) return "Sight "+AvailableVersion+" is available. Click to check again.";
                return "Check GitHub for a newer version of Sight.";
            }
        }
        bool keyVisible=GitHubAccess.Saved;
        internal void AfterUpdate(bool restored) {
            ShowUpdate(new UpdateResult(restored?UpdateState.Restored:UpdateState.Installed));
        }
        void ManageAccess() {
            if(updateRequest!=null) return;
            CloseUpdatePanel();
            pickerOpen=true;
            RefreshDesktop();
            try {
                using(var dialog=new AccessDialog(scale)) {
                    DialogResult choice=dialog.ShowDialog(this);
                    keyVisible=GitHubAccess.Saved;
                    names[AccessId]=keyVisible?"GitHub access":"Release history";
                    if(choice==DialogResult.OK) BeginUpdateCheck();
                }
            } finally {pickerOpen=false;RefreshDesktop();}
        }
        void CancelCheck() {
            if(updateRequest==null) return;
            userCancelled=true;
            updateRequest.Cancel();
        }

        async void BeginUpdateCheck(bool onLaunch=false) {
            if(closing || IsDisposed) return;
            if(updateRequest!=null) {
                // A manual click joins the startup check and asks to see its result.
                if(!onLaunch && checkingOnLaunch) {
                    checkingOnLaunch=false;
                    Invalidate();
                }
                return;
            }
            checkingOnLaunch=onLaunch;
            if(!onLaunch) CloseUpdatePanel();
            userCancelled=false;
            var request=updateRequest=new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var token=request.Token;
            UpdateResult response;
            Animate();
            try {
                response=await Task.Run(()=>checkForUpdates(token),token);
                token.ThrowIfCancellationRequested();
            } catch(OperationCanceledException) {
                response=new UpdateResult(UpdateState.Timeout);
            } catch(Exception) {
                // Network errors can contain private URLs. Never put them in the UI.
                response=new UpdateResult(token.IsCancellationRequested?UpdateState.Timeout:UpdateState.Offline);
            } finally {
                request.Dispose();
                updateRequest=null;
            }
            bool startup=checkingOnLaunch;
            checkingOnLaunch=false;
            if(closing || IsDisposed) return;
            Animate();
            if(userCancelled) {
                if(hovered==CheckId) hint.SetToolTip(this,UpdateTip);
                return;
            }
            if(response.State==UpdateState.Newer) updateAvailable=response;
            else if(response.State==UpdateState.Current || response.State==UpdateState.NoRelease)
                updateAvailable=null;
            if(hovered==CheckId) hint.SetToolTip(this,UpdateTip);
            UpdateTrayText();
            AccessibilityNotifyClients(AccessibleEvents.NameChange,ChildIndex(CheckId));
            if(startup && response.State!=UpdateState.Newer) return;
            if(inTray) {
                if(response.State==UpdateState.Newer) NotifyTray();
                return;
            }
            // Keep an orange version badge if a startup response arrives mid-edit.
            // Never dismiss a prompt, take focus from a picker or interrupt a drag.
            if(pickerOpen || PromptOpen || editingId>=0 || pressed>=0 || recording>=0 ||
               ScreenMenuOpen || (startup && (panel!=PanelKind.Closed || keyFocus || !Visible))) {
                if(response.State==UpdateState.Newer)
                    AccessibilityNotifyClients(AccessibleEvents.SystemAlert,ChildIndex(CheckId));
                return;
            }
            ShowUpdate(response);
        }
        void CloseUpdatePanel() {
            if(update==null) return;
            update=null;
            if(focused>=DismissUpdate) focused=CheckId;
            if(hovered>=DismissUpdate) HoverItem(-1);
            AccessibilityNotifyClients(AccessibleEvents.Reorder,-1);
            Invalidate();
        }
        void ShowUpdate(UpdateResult response) {
            update=response;
            string installed=Updates.Display(Updates.Installed);
            names[ViewUpdate]=response.Tag==null?"Releases":"View release";
            names[UpdateAction]="Try again";
            switch(response.State) {
                case UpdateState.Installed:
                case UpdateState.Current:
                    updateTitle=response.State==UpdateState.Current?"Sight is up to date":"Update installed";
                    updateDetail="You’re running Sight "+installed+".";
                    updateHint=response.State==UpdateState.Current?"No newer stable release on JalterPlays/Sight.":
                        "Future checks will only notify you about releases.";
                    names[UpdateAction]="Done";
                    break;
                case UpdateState.Newer:
                    updateTitle="Update available";
                    updateDetail="Installed  "+installed+"     /     Latest release  "+Updates.Display(response.Remote);
                    updateHint="View the release on GitHub to download it.";
                    names[UpdateAction]="Dismiss";
                    break;
                case UpdateState.Access:
                    updateTitle="Private GitHub access";
                    updateDetail="Connect with a read-only token for this repo.";
                    updateHint="You can forget the token later via the key icon.";
                    names[UpdateAction]="Connect";
                    break;
                case UpdateState.NoRelease:
                    updateTitle="No stable release yet";
                    updateDetail="There’s no published release to show.";
                    updateHint="Your current version is unchanged.";
                    names[UpdateAction]="Done";
                    break;
                case UpdateState.Restored:
                    updateTitle="Previous version restored";
                    updateDetail="The new version didn’t start correctly.";
                    updateHint="You’re still running Sight "+installed+".";
                    break;
                case UpdateState.RateLimit:
                    updateTitle="GitHub rate limit reached";
                    updateDetail="GitHub paused requests for this account or IP.";
                    updateHint="Wait a few minutes before checking again.";
                    break;
                case UpdateState.Invalid:
                    updateTitle="Version unavailable";
                    updateDetail="Sight couldn't read a stable version number.";
                    updateHint="Check the version on GitHub.";
                    break;
                case UpdateState.Timeout:
                    updateTitle="Update check timed out";
                    updateDetail="The update check took too long.";
                    updateHint="Check your connection and try again.";
                    break;
                default:
                    updateTitle="Couldn’t reach GitHub";
                    updateDetail="Sight couldn't check for updates.";
                    updateHint="Check your connection and try again.";
                    break;
            }
            if(keyFocus && focused==CheckId) focused=DismissUpdate;
            Pulse(updateReveal,190);
            AccessibilityNotifyClients(AccessibleEvents.Reorder,-1);
            AccessibilityNotifyClients(AccessibleEvents.SystemAlert,ChildIndex(ViewUpdate));
            Animate();
        }
        void HandleUpdate(int id) {
            if(id==CheckId) {BeginUpdateCheck();return;}
            if(id==AccessId) {
                if(keyVisible) ManageAccess();
                else OpenPage(Updates.Project+"/releases");
                return;
            }
            if(update==null) return;
            if(id==DismissUpdate) {CloseUpdatePanel();return;}
            if(id==ViewUpdate) {OpenPage(update.Page);return;}
            switch(update.State) {
                case UpdateState.Access: ManageAccess();break;
                case UpdateState.Newer:
                case UpdateState.Installed:
                case UpdateState.Current:
                case UpdateState.NoRelease: CloseUpdatePanel();break;
                default: BeginUpdateCheck();break;
            }
        }
        void OpenPage(string url) {
            try {
                launchPage(url);
                CloseUpdatePanel();
            } catch(System.ComponentModel.Win32Exception) {
                MessageBox.Show(this,"Open this address in your browser.\n\n"+url,"Sight");
            }
        }
        void DrawBell(float x,float y,Color ink) {
            using(var pen=new Pen(ink,1.5f)) {
                pen.StartCap=pen.EndCap=System.Drawing.Drawing2D.LineCap.Round;
                a.G.DrawArc(pen,x-4.5f,y-6,9,9,180,180);
                a.G.DrawArc(pen,x-1.6f,y+4,3.2f,3,20,140);
            }
            a.Line(x,y-7,x,y-6,ink,1.5f);
            foreach(int side in new[]{-1,1}) {
                a.Line(x+side*4.5f,y-1.5f,x+side*4.5f,y+1,ink,1.5f);
                a.Line(x+side*4.5f,y+1,x+side*6,y+3.5f,ink,1.5f);
            }
            a.Line(x-6,y+3.5f,x+6,y+3.5f,ink,1.5f);
        }
        void DrawUpdateButton() {
            var b=regions[CheckId];
            float h=Highlight(CheckId);
            bool busy=updateRequest!=null;
            bool ready=!busy && updateAvailable!=null;
            Color icon=ready?Art.Background:busy?Art.Accent:Art.Mix(Art.Text,Art.Accent,h);
            a.Box(b.X,b.Y,b.Width,b.Height,9,ready?Art.Mix(Art.Accent,Art.White,.17f*h):Art.Mix(Art.Panel,Art.Hover,h));
            a.Frame(b.X,b.Y,b.Width,b.Height,9,ready?Art.Accent:Art.Mix(Art.Border,Art.Dim,.7f*h));
            var state=a.G.Save();
            a.G.TranslateTransform(b.X+18,34);
            if(ready) {
                DrawBell(0,0,icon);
            } else {
                if(Spinner) a.G.RotateTransform((float)(time*.42%360));
                using(var pen=new Pen(icon,1.7f)) {
                    pen.StartCap=pen.EndCap=System.Drawing.Drawing2D.LineCap.Round;
                    a.G.DrawArc(pen,-6,-6,12,12,-37,294);
                }
                if(!busy) {
                    a.Line(5,-8,5,-3,icon,1.6f);
                    a.Line(5,-3,0,-3,icon,1.6f);
                }
            }
            a.G.Restore(state);
            string caption=busy?"Checking…":"Check for updates";
            if(ready) caption=AvailableVersion.Length<=7?"v"+AvailableVersion+" available":"Update available";
            a.Fit(caption,b.X+32,33,b.Width-38,12,ready?Art.Background:busy?Art.Accent:Art.White,ready);
            float access=Highlight(AccessId);
            Color key=busy && !checkingOnLaunch?Art.Dim:Art.Mix(Art.Text,Art.Accent,access);
            a.Box(634,16,36,36,9,Art.Mix(Art.Panel,Art.Hover,access));
            a.Frame(634,16,36,36,9,Art.Mix(Art.Border,Art.Dim,access*.7f));
            if(!keyVisible) {
                a.Line(650,36,659,27,key,1.6f);
                a.Line(652,27,659,27,key,1.6f);
                a.Line(659,27,659,34,key,1.6f);
                a.Line(648,29,645,29,key);
                a.Line(645,29,645,41,key);
                a.Line(645,41,657,41,key);
                a.Line(657,41,657,38,key);
                return;
            }
            a.Circle(656,30,4.5f,key,1.65f);
            a.Line(653,33,645,41,key,1.8f);
            a.Line(645,41,648,41,key,1.8f);
            a.Line(649,37,651,39,key,1.8f);
        }
        void DrawUpdatePanel() {
            if(update==null) return;
            var graphics=a.G.Save();
            var b=updateBounds;
            a.G.TranslateTransform(0,-6*(1-updateReveal.Get(time)));
            for(int i=1;i<=9;i++) a.Box(b.X-i,b.Y+4-i,b.Width+2*i,b.Height+2*i,13+i,Art.Alpha(Color.Black,.045f));
            a.Box(b.X,b.Y,b.Width,b.Height,13,Art.Rgb(0x22242d));
            a.Frame(b.X,b.Y,b.Width,b.Height,13,Art.Rgb(0x444856));
            bool current=update.State==UpdateState.Current || update.State==UpdateState.Installed;
            Color accent=current?Art.Green:Art.Accent;
            a.Disc(318,105,14,Art.Alpha(accent,.13f));
            if(current) {
                a.Line(312,105,316,109,accent,2);
                a.Line(316,109,324,101,accent,2);
            } else if(update.State==UpdateState.Newer) {
                DrawBell(318,105,accent);
            } else {
                a.Line(318,99,318,106,accent,2);a.Disc(318,110,1.3f,accent);
            }
            a.Label(updateTitle,342,104,16,Art.White,true);
            a.Box(625,87,32,32,8,Art.Alpha(Art.White,.09f*Highlight(DismissUpdate)));
            a.Line(637,99,645,107,Art.Text);a.Line(645,99,637,107,Art.Text);
            a.Fit(updateDetail,305,139,345,13,Art.Text);
            a.Fit(updateHint,305,160,345,13,Art.Secondary);
            foreach(int id in new[]{ViewUpdate,UpdateAction}){
                var rect=regions[id];
                bool primary=update.State==UpdateState.Newer?id==ViewUpdate:id==UpdateAction;
                var color=primary?Art.Mix(Art.Accent,Art.White,.25f*Highlight(id)):
                    Art.Mix(Art.Track,Art.Dim,.4f*Highlight(id));
                a.Box(rect.X,rect.Y,rect.Width,rect.Height,8,color);
                a.Label(names[id],rect.X+rect.Width/2,rect.Y+rect.Height/2-1,13,primary?Art.Background:Art.White,true,1);
            }
            a.G.Restore(graphics);
        }
    }
}
