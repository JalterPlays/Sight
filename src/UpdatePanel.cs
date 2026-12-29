using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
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
        bool CanCancelInHeader {get{return updateRequest!=null && !installCommitted && downloadPercent>=0 && update==null;}}
        int downloadPercent=-1;
        bool installCommitted, userCancelled, launchHandled, checkingOnLaunch;
        Version updateAvailable;
        // Start once after the editor is shown. Restoring from the tray and
        // completing or rolling back an install must not start a second check.
        internal void OnLaunch(string[] args) {
            if(launchHandled || closing || IsDisposed) return;
            launchHandled=true;
            if(args.Length>0 && (args[0]=="--sight-updated" || args[0]=="--sight-restored" ||
                args[0]=="--sight-apply")) {
                Installer.Acknowledge(args,this);
                return;
            }
            BeginUpdateCheck(true);
        }
        string AvailableVersion {
            get {return updateAvailable==null?null:Updates.Display(updateAvailable);}
        }
        string UpdateTip {
            get {
                if(CanCancelInHeader) return "Cancel this update";
                if(updateAvailable!=null) return "Install Sight "+AvailableVersion+" and restart";
                return "Install the latest release and restart Sight if an update is available.";
            }
        }
        bool keyVisible=GitHubAccess.Saved;
        Func<UpdateResult,IProgress<int>,CancellationToken,Task<Installer>> prepareUpdate=DownloadAndStage;

        static async Task<Installer> DownloadAndStage(UpdateResult plan,IProgress<int> progress,CancellationToken cancel) {
            using(var client=Updates.Client()){
                byte[] bytes=await Updates.Download(client,plan.RequiresToken?GitHubAccess.Token:null,plan,progress,cancel).ConfigureAwait(false);
                cancel.ThrowIfCancellationRequested();
                return Installer.Prepare(bytes,plan.Remote,plan.Signature,cancel);
            }
        }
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
        void CancelUpdate() {
            if(updateRequest==null || installCommitted) return;
            userCancelled=true;
            updateRequest.Cancel();
            CloseUpdatePanel();
        }

        async void BeginUpdateCheck(bool onLaunch=false) {
            if(closing || IsDisposed || installCommitted) return;
            if(updateRequest!=null) {
                // An explicit click can use the already-running metadata request.
                if(!onLaunch && checkingOnLaunch) {
                    checkingOnLaunch=false;
                    Animate();
                }
                return;
            }
            checkingOnLaunch=onLaunch;
            if(!onLaunch) CloseUpdatePanel();
            userCancelled=false;
            var request=updateRequest=new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var token=request.Token;
            Installer pending=null;
            UpdateResult response;
            Animate();
            try {
                response=await Task.Run(()=>checkForUpdates(token),token);
                token.ThrowIfCancellationRequested();
                if(closing || IsDisposed) return;
                updateAvailable=response.State==UpdateState.Newer?response.Remote:null;
                if(response.State==UpdateState.Newer && !checkingOnLaunch) {
                    request.CancelAfter(TimeSpan.FromMinutes(2));
                    downloadPercent=0;
                    ShowUpdate(response);
                    var progress=new Progress<int>(value=>{
                        if(updateRequest!=request || closing) return;
                        downloadPercent=value;
                        Invalidate();
                    });
                    pending=await Task.Run(()=>prepareUpdate(response,progress,token),token);
                    token.ThrowIfCancellationRequested();
                    if(closing || IsDisposed) return;
                    EndInput(true);
                    if(Native.Windows && !settings.Save()) throw new IOException();
                    pending.Commit();
                    installCommitted=true;
                    return;
                }
            } catch(OperationCanceledException) {
                response=new UpdateResult(UpdateState.Timeout);
            } catch(UpdateError e) {
                response=new UpdateResult(e.Kind);
            } catch(HttpRequestException) {
                response=new UpdateResult(UpdateState.Offline);
            } catch(Exception) {
                // Errors can include private URLs. Keep them out of the UI.
                response=new UpdateResult(token.IsCancellationRequested?UpdateState.Timeout:
                    downloadPercent>=0?UpdateState.InstallFailed:UpdateState.Offline);
            } finally {
                if(!installCommitted && pending!=null) pending.Cancel();
                request.Dispose();
                updateRequest=null;
                downloadPercent=-1;
                if(installCommitted) Close();
                else if(!closing && !IsDisposed) Animate();
            }
            bool silent=checkingOnLaunch;
            checkingOnLaunch=false;
            if(closing || IsDisposed || userCancelled) return;
            if(hovered==CheckId) hint.SetToolTip(this,UpdateTip);
            UpdateTrayText();
            AccessibilityNotifyClients(AccessibleEvents.NameChange,ChildIndex(CheckId));
            // Never open a dialog over someone's work during a launch check.
            if(!silent) ShowUpdate(response);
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
            if(prompt.Visible) SetPanel(PanelKind.Closed);
            update=response;
            string installed=Updates.Display(Updates.Installed);
            names[ViewUpdate]=response.Tag==null?"Releases":"View release";
            names[UpdateAction]="Try again";
            switch(response.State) {
                case UpdateState.Installed:
                case UpdateState.Current:
                    updateTitle=response.State==UpdateState.Current?"Sight is up to date":"Update installed";
                    updateDetail="You’re running Sight "+installed+".";
                    updateHint="No newer stable release on JalterPlays/Sight.";
                    names[UpdateAction]="Done";
                    break;
                case UpdateState.Newer:
                    updateTitle="Updating to "+Updates.Display(response.Remote);
                    updateDetail="Sight will restart after verification.";
                    updateHint="Your preferences will be saved.";
                    names[UpdateAction]="Cancel";
                    break;
                case UpdateState.Access:
                    updateTitle="Private GitHub access";
                    updateDetail="Connect with a read-only token for this repo.";
                    updateHint="You can forget the token later via the key icon.";
                    names[UpdateAction]="Connect";
                    break;
                case UpdateState.NoRelease:
                    updateTitle="No stable release yet";
                    updateDetail="There’s no published update to install.";
                    updateHint="Your current version is unchanged.";
                    names[UpdateAction]="Done";
                    break;
                case UpdateState.MissingPackage:
                    updateTitle="Release incomplete";
                    updateDetail="No verifiable Sight.exe is available for this release.";
                    updateHint="Your installed copy is unchanged.";
                    break;
                case UpdateState.Signature:
                    updateTitle="Update signature rejected";
                    updateDetail="The Sight signature is missing or invalid.";
                    updateHint="Your installed copy is unchanged.";
                    break;
                case UpdateState.Integrity:
                    updateTitle="Verification failed";
                    updateDetail="Sight rejected the downloaded file.";
                    updateHint="Your installed copy is unchanged.";
                    break;
                case UpdateState.InstallFailed:
                    updateTitle="Couldn’t install update";
                    updateDetail="Use a writable folder and close other copies.";
                    updateHint="Check your permissions and try again.";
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
                    updateDetail="The check or download took too long.";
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
            if(id==CheckId) {
                if(CanCancelInHeader) CancelUpdate();
                else {SetPanel(PanelKind.Closed);BeginUpdateCheck();}
                return;
            }
            if(id==AccessId) {
                if(keyVisible) ManageAccess();
                else OpenPage(Updates.Project+"/releases");
                return;
            }
            if(update==null) return;
            if(id==DismissUpdate) {CloseUpdatePanel();return;}
            if(id==ViewUpdate) {OpenPage(update.Page);return;}
            if(update.State==UpdateState.Newer) CancelUpdate();
            else if(update.State==UpdateState.Access) ManageAccess();
            else if(update.State==UpdateState.Installed || update.State==UpdateState.Current ||
                    update.State==UpdateState.NoRelease) CloseUpdatePanel();
            else BeginUpdateCheck();
        }
        void OpenPage(string url) {
            try {
                using(Process.Start(new ProcessStartInfo(url){UseShellExecute=true})) {}
                CloseUpdatePanel();
            } catch(System.ComponentModel.Win32Exception) {
                MessageBox.Show(this,"Open this address in your browser.\n\n"+url,"Sight");
            }
        }
        void DrawUpdateButton() {
            float h=Highlight(CheckId);
            bool busy=updateRequest!=null;
            bool ready=!busy && updateAvailable!=null;
            Color icon=ready?Art.Background:busy?Art.Accent:Art.Mix(Art.Text,Art.Accent,h);
            a.Box(496,16,128,36,9,ready?Art.Mix(Art.Accent,Art.White,.17f*h):Art.Mix(Art.Panel,Art.Hover,h));
            a.Frame(496,16,128,36,9,ready?Art.Accent:Art.Mix(Art.Border,Art.Dim,.7f*h));
            var state=a.G.Save();
            a.G.TranslateTransform(517,34);
            if(Spinner && !CanCancelInHeader) a.G.RotateTransform((float)(time*.42%360));
            if(ready) {
                a.Line(0,-8,0,3,icon,1.8f);
                a.Line(-4,-1,0,3,icon,1.8f);a.Line(4,-1,0,3,icon,1.8f);
                a.Line(-6,7,6,7,icon,1.8f);
            } else if(CanCancelInHeader) {
                a.Line(-4,-4,4,4,icon,1.8f);a.Line(-4,4,4,-4,icon,1.8f);
            } else using(var pen=new Pen(icon,1.7f)) {
                pen.StartCap=pen.EndCap=System.Drawing.Drawing2D.LineCap.Round;
                a.G.DrawArc(pen,-6,-6,12,12,-37,294);
            }
            if(!busy && !ready) {
                a.Line(5,-8,5,-3,icon,1.6f);
                a.Line(5,-3,0,-3,icon,1.6f);
            }
            a.G.Restore(state);
            string caption=CanCancelInHeader?"Cancel "+downloadPercent+"%":!busy?"Update Sight":downloadPercent<0?"Checking…":downloadPercent==100?"Verifying…":downloadPercent+"%";
            if(ready) {
                string version=AvailableVersion;
                string label=version.Length<=6?"Update "+version:version.Length<=9?"Get "+version:"Update Sight";
                a.Fit(label,530,33,89,13,Art.Background,true);
            } else a.Label(checkingOnLaunch?"Update Sight":caption,531,33,13,busy && !checkingOnLaunch?Art.Accent:Art.White);
            if(downloadPercent>=0) a.Box(505,49,110*downloadPercent/100f,2,1,Art.Accent);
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
                a.Line(318,99,318,110,accent,2);
                a.Line(313,105,318,110,accent,2);a.Line(323,105,318,110,accent,2);
            } else {
                a.Line(318,99,318,106,accent,2);a.Disc(318,110,1.3f,accent);
            }
            a.Label(updateTitle,342,104,16,Art.White,true);
            a.Box(625,87,32,32,8,Art.Alpha(Art.White,.09f*Highlight(DismissUpdate)));
            a.Line(637,99,645,107,Art.Text);a.Line(645,99,637,107,Art.Text);
            a.Label(updateDetail,305,139,13,Art.Text);
            a.Label(updateHint,305,160,13,Art.Secondary);
            foreach(int id in new[]{ViewUpdate,UpdateAction}){
                var rect=regions[id];
                bool primary=id==UpdateAction;
                var color=primary?Art.Mix(Art.Accent,Art.White,.25f*Highlight(id)):
                    Art.Mix(Art.Track,Art.Dim,.4f*Highlight(id));
                a.Box(rect.X,rect.Y,rect.Width,rect.Height,8,color);
                a.Label(names[id],rect.X+rect.Width/2,rect.Y+rect.Height/2-1,13,primary?Art.Background:Art.White,true,1);
            }
            a.G.Restore(graphics);
        }
    }
}
