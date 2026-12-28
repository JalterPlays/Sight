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
        int VisibleItems {get{return update==null?CheckId+1:Count;}}

        async void BeginUpdateCheck() {
            if(updateRequest!=null || closing) return;
            CloseUpdatePanel();
            var request=updateRequest=new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var token=request.Token;
            Animate();
            UpdateResult response;
            try {
                response=await Task.Run(()=>checkForUpdates(token),token);
            } catch(OperationCanceledException) {
                response=new UpdateResult(UpdateState.Timeout);
            } catch(Exception) {
                // A failed helper or API call must not close the editor or leak
                // credential details through exception text.
                response=new UpdateResult(UpdateState.Offline);
            } finally {
                request.Dispose();
                updateRequest=null;
            }
            if(!closing && !IsDisposed) ShowUpdate(response);
        }
        void CloseUpdatePanel() {
            if(update==null) return;
            update=null;
            if(focused>CheckId) focused=CheckId;
            if(hovered>CheckId) HoverItem(-1);
            AccessibilityNotifyClients(AccessibleEvents.Reorder,-1);
            Invalidate();
        }
        void ShowUpdate(UpdateResult response) {
            update=response;
            string installed=Updates.Display(Updates.Installed);
            names[ViewUpdate]=response.Tag==null?"Open repository":"View release";
            names[UpdateAction]="Try again";
            switch(response.State) {
                case UpdateState.Current:
                case UpdateState.Newer:
                    string remote=Updates.Display(response.Remote);
                    bool newer=response.State==UpdateState.Newer;
                    updateTitle=newer?"Update available":"Sight is up to date";
                    updateDetail="Installed  "+installed+"     /     "+(response.Tag==null?"Main branch  ":"Latest release  ")+remote;
                    updateHint=newer?(response.Tag==null?"Open GitHub to build the new version.":"Review the new version on GitHub."):
                        "Checked JalterPlays/Sight on GitHub.";
                    names[UpdateAction]="Done";
                    break;
                case UpdateState.Access:
                    updateTitle="GitHub access needed";
                    updateDetail="Run gh auth login in a terminal with an account";
                    updateHint="that can read JalterPlays/Sight, then check again.";
                    names[UpdateAction]="GitHub CLI";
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
                    updateDetail="GitHub didn't respond within 15 seconds.";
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
            AccessibilityNotifyClients(AccessibleEvents.SystemAlert,ViewUpdate);
            Animate();
        }
        void HandleUpdate(int id) {
            if(id==CheckId) {BeginUpdateCheck();return;}
            if(update==null) return;
            if(id==DismissUpdate) {CloseUpdatePanel();return;}
            if(id==ViewUpdate) {OpenPage(update.Page);return;}
            if(update.State==UpdateState.Access) OpenPage(Updates.CliPage);
            else if(update.Remote!=null) CloseUpdatePanel();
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
            a.Box(313,22,64,24,7,Art.Panel);
            a.Label("v"+Updates.Display(Updates.Installed),345,33,12,Art.Secondary,true,1);
            float h=Highlight(CheckId);
            bool busy=updateRequest!=null;
            Color icon=busy?Art.Accent:Art.Mix(Art.Text,Art.Accent,h);
            a.Box(496,16,174,36,9,Art.Mix(Art.Panel,Art.Hover,h));
            a.Frame(496,16,174,36,9,Art.Mix(Art.Border,Art.Dim,.7f*h));
            var state=a.G.Save();
            a.G.TranslateTransform(517,34);
            if(Spinner) a.G.RotateTransform((float)(time*.42%360));
            using(var pen=new Pen(icon,1.7f)) {
                pen.StartCap=pen.EndCap=System.Drawing.Drawing2D.LineCap.Round;
                a.G.DrawArc(pen,-6,-6,12,12,-37,294);
            }
            if(!busy) {
                a.Line(5,-8,5,-3,icon,1.6f);
                a.Line(5,-3,0,-3,icon,1.6f);
            }
            a.G.Restore(state);
            a.Label(busy?"Checking…":"Check for updates",535,33,13,busy?Art.Accent:Art.White);
        }
        void DrawUpdatePanel() {
            if(update==null) return;
            var graphics=a.G.Save();
            var b=updateBounds;
            a.G.TranslateTransform(0,-6*(1-updateReveal.Get(time)));
            for(int i=1;i<=9;i++) a.Box(b.X-i,b.Y+4-i,b.Width+2*i,b.Height+2*i,13+i,Art.Alpha(Color.Black,.045f));
            a.Box(b.X,b.Y,b.Width,b.Height,13,Art.Rgb(0x22242d));
            a.Frame(b.X,b.Y,b.Width,b.Height,13,Art.Rgb(0x444856));
            bool current=update.State==UpdateState.Current;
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
                bool primary=id==ViewUpdate?update.State==UpdateState.Newer:update.State!=UpdateState.Newer;
                var color=primary?Art.Mix(Art.Accent,Art.White,.25f*Highlight(id)):
                    Art.Mix(Art.Track,Art.Dim,.4f*Highlight(id));
                a.Box(rect.X,rect.Y,rect.Width,rect.Height,8,color);
                a.Label(names[id],rect.X+rect.Width/2,rect.Y+rect.Height/2-1,13,primary?Art.Background:Art.White,true,1);
            }
            a.G.Restore(graphics);
        }
    }
}
