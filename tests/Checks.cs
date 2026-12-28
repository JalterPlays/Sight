using System.Threading;
using System.Threading.Tasks;
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace Sight {
    internal sealed partial class Studio {
        static int passed;
        static void Check(bool ok,string label) {
            if(!ok) throw new InvalidOperationException(label);
            passed++;
        }
        static void CheckBitmap(Settings s) {
            int visible=0;
            bool match=true;
            using(var mark=Crosshair.Render(s))
            using(var preview=Crosshair.Render(s,true)) {
                for(int x=0;x<Crosshair.Size;x++) for(int y=0;y<Crosshair.Size;y++) {
                    Color pixel=mark.GetPixel(x,y);
                    if(pixel.A==0) continue;
                    visible++;
                    if(x==0 || y==0 || x==Crosshair.Size-1 || y==Crosshair.Size-1)
                        throw new Exception("Clipped reticle");
                    var sample=preview.GetPixel(x,y);
                    if(Math.Abs(sample.A-s.Values[4]*2.55)>.51 || sample.R!=pixel.R || sample.B!=pixel.B || sample.G!=pixel.G)
                        match=false;
                }
            }
            Check(visible>0,"Empty "+s.Style+" at gap "+s.Values[2]);
            Check(match,"Transparency changed geometry or color");
        }
        static void Geometry() {
            var s=new Settings();
            using(var b=Crosshair.Render(s)) {
                Check(b.GetPixel(64,64).ToArgb()==s.Ink.ToArgb(),"Dot center");
                Check(b.GetPixel(64,61).A==0,"Center gap");
                Check(b.GetPixel(64,59).ToArgb()==s.Ink.ToArgb(),"Arm location");
                Check(b.GetPixel(65,59).ToArgb()==Color.Black.ToArgb(),"Outline");
            }
            for(int i=0;i<5;i++) {
                s.Reset();
                s.Choose((Shape)i);
                s.Set(4,42);
                CheckBitmap(s);
                for(int j=0;j<5;j++) s.Set(j,int.MaxValue);
                CheckBitmap(s);
                s.Set(0,1);s.Set(1,1);s.Set(3,0);s.Outline=false;
                for(int g=0;g<=18;g++) {
                    s.Set(2,g);
                    CheckBitmap(s);
                }
                for(int j=0;j<5;j++) s.Set(j,int.MinValue);
                CheckBitmap(s);
            }
            s.Reset();s.Choose(Shape.Dot);s.Set(3,0);
            Check(s.Values[3]>0 && !s.Enabled(0) && !s.Enabled(2),"Dot mode constraints");
            s.Choose(Shape.Ring);
            Check(!s.Enabled(2) && s.Label(0)=="Radius","Ring mode");
            s.Zoom=2;s.Scene=2;s.Animate=false;s.Reset();
            Check(s.Style==Shape.Cross && s.Zoom==2 && s.Scene==2 && !s.Animate,"Reset scope");
        }
        static UpdateResult Compare(Updates.Reply release,Updates.Reply source=new Updates.Reply()) {
            int calls=0;
            var outcome=Updates.CompareAsync(path=>{
                calls++;
                Check(path==(calls==1?"repos/JalterPlays/Sight/releases/latest":
                    "repos/JalterPlays/Sight/contents/src/Assembly.cs?ref=main"),"GitHub request path");
                return Task.FromResult(calls==1?release:source);
            },new Version(2,1,0,0)).GetAwaiter().GetResult();
            Check(calls==(release.Status==404?2:1),"Only fall back to main for a missing release");
            return outcome;
        }
        static Updates.Reply Release(string version) {
            return new Updates.Reply(200,"{\"tag_name\":\""+version+"\",\"draft\":false,\"prerelease\":false,\"html_url\":\"https://example.org/\"}");
        }
        static void UpdateChecks() {
            using(var cancelled=new CancellationTokenSource()){
                cancelled.Cancel();
                Check(Updates.CheckAsync(cancelled.Token).GetAwaiter().GetResult().State==UpdateState.Timeout,"Pre-cancelled request");
            }
            Check(Updates.ParseVersion("v2.1")==new Version(2,1,0,0),"Zero-fill version fields");
            Check(Updates.Display(Updates.ParseVersion("2.1.3.4"))=="2.1.3.4","Display revision");
            foreach(string tag in new[]{null,"","v","v2","1.2-beta.1","//example.org","1.2.3x","1.2\n","1.2/../latest","65535.1","1.2.3.4.5"})
                Check(Updates.ParseVersion(tag)==null,"Reject an invalid version");
            var next=Compare(Release("v2.10.1"));
            Check(next.State==UpdateState.Newer && next.Page=="https://github.com/JalterPlays/Sight/releases/tag/v2.10.1",
                "Compare versions numerically and ignore server-supplied links");
            Check(Compare(Release("v2.1.0")).State==UpdateState.Current,"Equal release");
            Check(Compare(Release("v1.9.0")).State==UpdateState.Current,"Never suggest downgrades");
            Check(Compare(Release("2.1.0.1")).State==UpdateState.Newer,"Revision update");
            Check(Compare(Release("2.2-rc")).State==UpdateState.Invalid,"Reject prerelease suffix");
            Check(Compare(Release("2.2/not-a-tag")).State==UpdateState.Invalid,"Invalid link");
            foreach(string text in new[]{"", "bad data", "{}", "null", "{\"tag_name\":\"v3\"}",
                "{\"tag_name\":\"v3.0\",\"draft\":true,\"prerelease\":false}",
                "{\"tag_name\":\"v3.0\",\"draft\":false,\"prerelease\":true}"})
                Check(Compare(new Updates.Reply(200,text)).State==UpdateState.Invalid,"Handle malformed, draft and prerelease metadata");
            var missing=new Updates.Reply(404);
            var raw=new Updates.Reply(200,"using System;\r\n[assembly: AssemblyVersion(\"2.3.0.0\")]\r\n");
            var fromMain=Compare(missing,raw);
            Check(fromMain.State==UpdateState.Newer && fromMain.Page=="https://github.com/JalterPlays/Sight/tree/main","Check main without a release");
            Check(Compare(missing,new Updates.Reply(200,"// "+raw.Body.Replace("\r\n",""))).State==UpdateState.Invalid,
                "Ignore a comment containing a version");
            Check(Compare(missing,new Updates.Reply(200,raw.Body+raw.Body)).State==UpdateState.Invalid,"Ambiguous assembly versions");
            Check(Compare(missing,new Updates.Reply(200,"[assembly:AssemblyVersion(\"2.1.0.0\")]")).State==UpdateState.Current,"Main at installed version");
            foreach(int status in new[]{401,403,404})
                Check(Compare(missing,new Updates.Reply(status)).State==UpdateState.Access,"Do not report a private repo as up to date");
            Check(Compare(new Updates.Reply(401)).State==UpdateState.Access,"Authentication failure");
            Check(Compare(new Updates.Reply(429)).State==UpdateState.RateLimit,"Rate limiting");
            Check(Compare(new Updates.Reply(500)).State==UpdateState.Offline,"Server failure");
            Check(Compare(new Updates.Reply(302)).State==UpdateState.Offline,"Reject redirects");
            Check(Updates.ReadCliResponse("HTTP/2.0 403 Forbidden\r\nX-RateLimit-Remaining: 0\r\n\r\n{}",1).Status==429,
                  "Rate limit reported through CLI");
            Check(Updates.ReadCliResponse("",4).Status==401,"CLI login required");
            Check(Updates.ReadCliResponse("HTTP/2.0 404 Not Found\n\n{}",1).Status==404,"CLI missing release");
            Check(Updates.ReadCliResponse("HTTP/1.1 200 OK\r\nx: y\r\n\r\nhello",0).Body=="hello","Parse CLI body");
            Check(Updates.ReadCliResponse("HTTP/2.0 200 OK\n\n{}",1).Status!=200,"Failed CLI must not claim success");
        }
        static void PumpUntil(Func<bool> condition) {
            var limit=System.Diagnostics.Stopwatch.StartNew();
            while(!condition() && limit.ElapsedMilliseconds<3000) {
                Application.DoEvents();System.Threading.Thread.Sleep(5);
            }
            Check(condition(),"Timed out waiting for update UI");
        }
        void UpdateInteraction(ref double now) {
            var pending=new TaskCompletionSource<UpdateResult>();
            int calls=0;
            checkForUpdates=token=>{Interlocked.Increment(ref calls);return pending.Task;};
            ClickAt(575,34);ClickAt(575,34);
            PumpUntil(()=>calls>0);
            Check(calls==1 && updateRequest!=null && !Available(CheckId) && Spinner,"Prevent duplicate requests");
            ClickAt(620,150);
            Check(settings.Style==Shape.Dot,"Editing stays responsive");
            pending.SetResult(Compare(Release("v2.10.0")));
            PumpUntil(()=>update!=null);
            Check(update.State==UpdateState.Newer && names[ViewUpdate]=="View release" && !Spinner,"New release state");
            Check(AccessibilityObject.GetChildCount()==Count && AccessibilityObject.GetChild(ViewUpdate).Description.Contains("2.10.0"),
                "Expose update details to accessibility clients");
            now+=300;
            ClickAt(534,149);
            Check(settings.Style==Shape.Dot,"Block clicks through the results panel");
            Key(Keys.Tab);Check(focused==DismissUpdate,"Tab into popup");
            Key(Keys.Shift|Keys.Tab);Check(focused==UpdateAction,"Wrap popup focus");
            Key(Keys.Escape);Check(update==null && !Available(ViewUpdate),"Escape closes popup");
            checkForUpdates=token=>Task.FromResult(new UpdateResult(UpdateState.Access));
            ClickAt(575,34);
            PumpUntil(()=>update!=null);
            Check(names[UpdateAction]=="GitHub CLI" && updateTitle.Contains("access"),"Private repo instructions");
            ClickAt(642,102);Check(update==null,"Dismiss result");
            checkForUpdates=token=>Task.FromResult(new UpdateResult(UpdateState.Timeout));
            ClickAt(575,34);PumpUntil(()=>update!=null);
            Check(names[UpdateAction]=="Try again","Timeout can be retried");
            checkForUpdates=token=>Task.FromResult(new UpdateResult(UpdateState.Current,Updates.Installed));
            ClickAt(561,201);PumpUntil(()=>update!=null && update.State==UpdateState.Current);
            Check(updateTitle=="Sight is up to date","Successful retry");
            ClickAt(561,201);Check(update==null,"Done closes update results");
            ClickAt(535,149);
            now+=500;
        }
        void Snap(string name) {
            using(var image=new Bitmap(ClientSize.Width,ClientSize.Height)){
                using(var graphics=Graphics.FromImage(image)) DrawFrame(graphics);
                image.Save(name,ImageFormat.Png);
            }
        }
        void ClickAt(int x,int y){
            var point=new MouseEventArgs(MouseButtons.Left,1,(int)(x*scale),(int)(y*scale),0);
            OnMouseDown(point);OnMouseUp(point);
        }
        void Key(Keys keys){
            Message m=new Message();
            ProcessCmdKey(ref m,keys);
        }
        void Interaction(ref double now){
            Show(); Application.DoEvents();
            Check(AccessibilityObject.GetChildCount()==CheckId+1,"Accessible child count");
            for(int i=0;i<VisibleItems;i++) {
                var child=AccessibilityObject.GetChild(i);
                Check(child.Name.Length>0 && child.Bounds.Width>0 && child.Bounds.Height>0,"Accessible child "+i);
            }
            UpdateInteraction(ref now);
            ClickAt(705,150);Check(settings.Style==Shape.Ring,"Select ring");
            now+=75;
            Check(shapeAnim.Get(now)>0 && shapeAnim.Get(now)<2 && frames.Enabled,"Shape in motion");
            ClickAt(878,150);Check(settings.Style==Shape.Diagonal,"Select diagonal");
            ClickAt(246,517);now+=90;
            float night=SceneWeight(1,now);
            Check(night>0 && night<1,"Scene crossfade");
            ClickAt(355,517);
            Check(Math.Abs(night-SceneWeight(1,now))<.0001f,"Interrupted transition");
            now+=500;
            Check(SceneWeight(2,now)==1,"Final scene");
            ClickAt(431,124);Check(settings.Zoom==2 && !Available(Plus),"Zoom limit");
            ClickAt(674,214);
            Check(settings.Ink.ToArgb()==Settings.Palette[4].ToArgb(),"Palette");
            ClickAt(867,214);field.Text="12ZZ00";Key(Keys.Enter);
            Check(editingId==Hex && !validInput,"Invalid hex stays open");
            field.Text="#0F2233";Key(Keys.Enter);
            Check(settings.Ink.ToArgb()==Art.Rgb(0x0f2233).ToArgb(),"Hex input");
            ClickAt(884,278);field.Text="999";Key(Keys.Enter);
            Check(settings.Values[0]==36,"Clamp numeric input");
            ClickAt(884,278);field.Text="22";Key(Keys.Escape);
            Check(settings.Values[0]==36,"Cancel edit");
            ClickAt(722,278);
            Check(settings.Values[0]==18,"Track midpoint");
            Key(Keys.Left);Check(settings.Values[0]==17,"Arrow key");
            Key(Keys.Shift|Keys.Right);Check(settings.Values[0]==22,"Large step");
            Key(Keys.Home);Check(settings.Values[0]==0,"Home");
            Key(Keys.End);Check(settings.Values[0]==36,"End");
            ClickAt(645,533);Check(!settings.Outline,"Toggle outline");
            ClickAt(895,533);
            Check(!Motion && !frames.Enabled && !animations.Exists(t=>t.Running(clock())),"Reduced motion");
            ClickAt(620,147);
            Check(settings.Style==Shape.Dot && shapeAnim.Get(now)==1 && !frames.Enabled,"No motion when disabled");
            ClickAt(881,97);
            Check(settings.Outline && settings.Style==Shape.Cross && settings.Values[0]==10 && settings.Scene==2,"Reset");
            ClickAt(896,534);Check(Motion,"Re-enable motion");
            now+=1000;
            for(int i=0;i<5;i++){Application.DoEvents();System.Threading.Thread.Sleep(20);}
            Check(!frames.Enabled,"Animation timer stops at rest");
            ClickAt(895,533);
            var completion=new TaskCompletionSource<UpdateResult>();
            checkForUpdates=token=>{
                token.Register(()=>completion.TrySetCanceled());
                return completion.Task;
            };
            Key(Keys.Tab);
            Check(focused==CheckId,"Reach the update button from the keyboard");
            Key(Keys.Enter);
            var cancellation=updateRequest.Token;
            Check(!Motion && !Spinner && !frames.Enabled,"Reduced motion also disables the update spinner");
            Close();
            Check(cancellation.IsCancellationRequested,"Closing cancels a pending check");
            Application.DoEvents();
        }
        [STAThread] internal static void Main(string[] args) {
            Geometry();
            UpdateChecks();
            var t=new Tween(0);
            t.To(1,0,200);
            float mid=t.Get(80);t.To(0,80,100);
            Check(mid==t.Get(80) && mid>0 && mid<1 && t.Get(180)==0,"Tween reversal");
            Application.EnableVisualStyles();
            foreach(float zoom in new[]{.8f,1f,1.25f,1.5f,2f}) {
                double now=0;
                var s=new Settings();
                using(var window=new Studio(s,()=>now,zoom)){
                    Check(window.Width==Math.Round(944*zoom) && window.Height==Math.Round(640*zoom),"DPI fit");
                    if(args.Length==1) window.Snap(System.IO.Path.Combine(args[0],"ui"+(int)(100*zoom)+".png"));
                    if(!Native.Windows && zoom>=1 && zoom<=1.5f) window.Interaction(ref now);
                }
            }
            Console.WriteLine("Passed {0} checks.",passed);
        }
    }
}
