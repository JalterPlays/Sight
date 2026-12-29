using System.Net;
using System.Net.Http;
using System.Text;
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
        static void DisplayGeometry() {
            var main=new DisplayTarget("main",3,new Rectangle(0,0,2560,1440),true);
            var left=new DisplayTarget("left",2,new Rectangle(-1080,-240,1080,1920),false);
            var above=new DisplayTarget("above",4,new Rectangle(313,-1079,1919,1079),false);
            var right=new DisplayTarget("right",5,new Rectangle(2560,150,3840,2160),false);
            var below=new DisplayTarget("below",6,new Rectangle(120,1440,1920,1080),false);
            var screens=new[]{left,main,above,right,below};
            Check(DisplayTarget.ScreenNumber(@"\\.\DISPLAY10",1)==10 &&
                  DisplayTarget.ScreenNumber(@"\\.\display2",3)==2 &&
                  DisplayTarget.ScreenNumber("Remote desktop",4)==4,"Display numbers use the device name");
            Check(new DisplaySelection(screens,"").Active==main,"Default to the actual primary, not index zero");
            Check(new DisplaySelection(screens,null).Automatic,"Old settings follow primary");
            Check(new DisplaySelection(screens,"LEFT").Active==left,"Display identity ignores case");
            Check(new DisplaySelection(new DisplayTarget[0],"left").Active==null,"No displays during reconfiguration");
            Check(new DisplaySelection(new[]{left,right},"").Active==left,"Usable screen when no primary is reported");
            Check(main.OverlayBounds==new Rectangle(1216,656,128,128),"Primary full-screen center");
            Check(left.OverlayBounds==new Rectangle(-604,656,128,128),"Negative portrait coordinates");
            Check(above.OverlayBounds==new Rectangle(1208,-604,128,128),"Odd dimensions above primary");
            Check(right.OverlayBounds==new Rectangle(4416,1166,128,128),"4K screen right of primary");
            Check(below.OverlayBounds==new Rectangle(1016,1916,128,128),"Offset screen below primary");
            Check(left.Position(main)=="Left of primary" && above.Position(main)=="Above primary" &&
                  right.Position(main)=="Right of primary" && below.Position(main)=="Below primary" &&
                  main.Position(main)=="Primary","Spatial descriptions");
            var reconnected=new DisplayTarget("left",7,new Rectangle(0,0,1920,1080),true);
            var previous=new DisplayTarget("main",2,new Rectangle(-2560,0,2560,1440),false);
            var rearranged=new[]{previous,reconnected};
            Check(new DisplaySelection(rearranged,"").Active==reconnected,"Automatic follows primary change");
            Check(new DisplaySelection(rearranged,"main").Active==previous,"Fixed screen stays pinned after primary change");
            Check(new DisplaySelection(rearranged,"left").Active==reconnected,"Use identity after renumbering");
            var fallback=new DisplaySelection(rearranged,"above");
            Check(fallback.Fallback && !fallback.Automatic && fallback.Active==reconnected,"Disconnected screen fallback");
            var s=new Settings {ScreenKey="above"};
            s.Reset();
            Check(s.ScreenKey=="above","Reset preserves the screen");
        }
        static void DisplayInteraction(float scale) {
            var primary=new DisplayTarget("p",1,new Rectangle(0,0,1920,1080),true);
            var other=new DisplayTarget("s",2,new Rectangle(-1440,-100,1440,2560),false);
            var attached=new[]{primary,other};
            var changes=attached;
            var prefs=new Settings();
            using(var form=new Studio(prefs,null,scale,()=>changes)) {
                form.Show(); Application.DoEvents();
                form.editing=true;
                form.Location=new Point(520,280);
                form.RefreshDesktop();
                var position=form.Location;
                Check(form.covered && form.displays.Active==primary,"Hide when editor covers the primary target");
                var button=form.AccessibilityObject.GetChild(ScreenId);
                Check(button.Role==AccessibleRole.ButtonDropDown && button.Value=="Screen 1" &&
                    button.Description.Contains("primary"),"Accessible screen picker");
                form.ClickAt(310,34);
                Application.DoEvents();
                Check(form.ScreenMenuOpen && form.screenMenu.Items.Count==4,"Open picker with auto, two screens and identify");
                Check((button.State&AccessibleStates.Expanded)!=0 && ((ScreenRow)form.screenMenu.Items[0]).Checked,
                    "Automatic mode initially marked");
                var row=(ScreenRow)form.screenMenu.Items[2];
                Check(row.AccessibleName.Contains("1440 × 2560") && row.AccessibleName.Contains("Left"),"Describe each target");
                row.PerformClick();
                Check(!form.ScreenMenuOpen && prefs.ScreenKey=="s" && form.displays.Active==other &&
                    form.Location==position && !form.covered,"Choose the other screen without moving the editor");
                Check(button.Value=="Screen 2" && (button.State&AccessibleStates.Collapsed)!=0,"Announce new target");
                form.Key(Keys.Down);
                Application.DoEvents();
                Check(form.ScreenMenuOpen && ((ScreenRow)form.screenMenu.Items[2]).Checked,"Keyboard reopens at the selection");
                changes=new[]{primary};
                var message=Message.Create(form.Handle,0x007e,IntPtr.Zero,IntPtr.Zero);
                form.WndProc(ref message);
                PumpUntil(()=>form.displays.Fallback);
                Check(!form.ScreenMenuOpen && form.displays.Active==primary && prefs.ScreenKey=="s" &&
                    form.ScreenDescription.Contains("disconnected"),"Hot unplug closes stale choices but keeps preference");
                changes=new DisplayTarget[0];
                form.ReloadScreens();
                form.OpenScreenMenu();
                Check(!form.ScreenMenuOpen && form.displays.Active==null && button.Value=="No screen","Handle an empty screen list");
                changes=new[]{other,primary};
                form.ReloadScreens();
                Check(form.displays.Active==other && !form.displays.Fallback,"Reconnect in a different order");
                form.Key(Keys.Enter);
                ((ScreenRow)form.screenMenu.Items[0]).PerformClick();
                Check(prefs.ScreenKey=="" && form.displays.Automatic && form.displays.Active==primary,"Return to follow primary");
                form.ClickAt(876,97);
                Check(form.displays.Automatic && !form.ScreenMenuOpen,"No menu remains after editing");
                form.Close();
                Application.DoEvents();
            }
        }
        sealed class GitHubStub : HttpMessageHandler {
            readonly Func<HttpRequestMessage,HttpResponseMessage> handler;
            internal GitHubStub(Func<HttpRequestMessage,HttpResponseMessage> reply) {handler=reply;}
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken cancel) {
                cancel.ThrowIfCancellationRequested();
                return Task.FromResult(handler(req));
            }
        }
        static HttpResponseMessage Reply(int code,string content="") {
            return new HttpResponseMessage((HttpStatusCode)code){Content=new StringContent(content)};
        }
        static UpdateResult Lookup(int status,int listStatus=200) {
            int count=0;
            using(var client=new HttpClient(new GitHubStub(req=>{
                count++;
                Check(req.Method==HttpMethod.Get && req.RequestUri.AbsoluteUri=="https://api.github.com/repos/JalterPlays/Sight/releases"+
                    (count==1?"/latest":"?per_page=1"),"Only query the configured release feed");
                Check(req.Headers.Authorization.Scheme=="Bearer" && req.Headers.Authorization.Parameter=="test-value","API authentication");
                return count==1?Reply(status):Reply(listStatus,"[]");
            }))) {
                var result=Updates.Check(client,"test-value",Updates.Installed,CancellationToken.None).GetAwaiter().GetResult();
                Check(count==(status==404?2:1),"Only disambiguate 404");
                return result;
            }
        }
        const string Payload="sample";
        static string Fixture {
            get {
                using(var stream=typeof(Studio).Assembly.GetManifestResourceStream("update-fixture.txt"))
                using(var reader=new System.IO.StreamReader(stream)) return reader.ReadToEnd().Trim();
            }
        }
        static string SignedNote {get{return "<!-- sight-sign-v1 "+Fixture+" -->";}}
        static string Package(string digest=null) {
            return "{\"name\":\"Sight.exe\",\"id\":125,\"state\":\"uploaded\",\"size\":6,\"digest\":\""+
                (digest??"sha256:"+Installer.Digest(Encoding.UTF8.GetBytes(Payload)))+
                "\",\"browser_download_url\":\"https://example.com/ignore\"}";
        }
        static UpdateResult Release(string version,string assets=null) {
            string json="{\"tag_name\":\""+version+"\",\"draft\":false,\"prerelease\":false,\"assets\":["+
                (assets??Package())+"],\"body\":\""+SignedNote+"\",\"html_url\":\"https://example.org/\"}";
            return Updates.ParseRelease(Encoding.UTF8.GetBytes(json),new Version(2,2,0,0));
        }
        static void CheckDownload(UpdateResult plan,string payload,string redirect,bool expectSuccess,string checksum=null) {
            int requests=0;
            using(var http=new HttpClient(new GitHubStub(req=>{
                requests++;
                var uri=req.RequestUri;
                Check(req.Method==HttpMethod.Get && uri.Scheme=="https","HTTPS GET only");
                if(uri.Host=="api.github.com"){
                    Check(req.Headers.Authorization.Parameter=="test-value","Credential used on GitHub API only");
                    if(uri.AbsolutePath.EndsWith("/assets/126")) return Reply(200,checksum);
                    Check(uri.AbsolutePath=="/repos/JalterPlays/Sight/releases/assets/125","Build URL from asset ID");
                    if(redirect!=null){
                        var reply=Reply(302);
                        reply.Headers.Location=new Uri(redirect);
                        return reply;
                    }
                } else {
                    Check(req.Headers.Authorization==null,"Never forward the token to the download host");
                    Check(Updates.AllowedRedirect(uri),"Refuse unsafe host before contacting it");
                }
                return Reply(200,payload);
            }))) {
                try {
                    var data=Updates.Download(http,"test-value",plan,null,CancellationToken.None).GetAwaiter().GetResult();
                    Check(expectSuccess && Encoding.UTF8.GetString(data)==Payload,"Accept only verified bytes");
                    Check(requests==1+(checksum==null?0:1)+(redirect==null?0:1),"Expected asset requests");
                } catch(UpdateError error) {
                    Check(!expectSuccess && error.Kind==UpdateState.Integrity,"Reject incorrect download");
                }
            }
        }
        static void TaggedChecks() {
            var digest=Installer.Digest(Encoding.UTF8.GetBytes(Payload));
            string marker="<!-- sight-dist-v1 6 "+digest+" -->";
            string json="{\"tag_name\":\"v2.8.0\",\"draft\":false,\"prerelease\":false,\"assets\":[],\"body\":\"Release notes\\r\\n"+marker+"\\r\\n"+SignedNote+"\\r\\n\"}";
            var plan=Updates.ParseRelease(Encoding.UTF8.GetBytes(json),new Version(2,2,0,0));
            Check(plan.State==UpdateState.Newer && plan.Package.DistTag=="v2.8.0","Tagged release metadata");
            using(var http=new HttpClient(new GitHubStub(req=>{
                Check(req.RequestUri.AbsoluteUri=="https://api.github.com/repos/JalterPlays/Sight/contents/dist/Sight.exe?ref=v2.8.0",
                    "Fetch only Sight.exe from the selected tag");
                Check(req.Headers.Authorization==null && req.Headers.Accept.ToString()=="application/vnd.github.raw+json","Public tagged file");
                return Reply(200,Payload);
            }))) {
                Check(Encoding.UTF8.GetString(Updates.Download(http,null,plan,null,CancellationToken.None).GetAwaiter().GetResult())==Payload,
                    "Verify the tagged executable");
            }
            foreach(string bad in new[]{marker+"\\n"+marker,marker.Replace(digest,"bad"),marker.Replace(" 6 "," 99000000 "),marker.Replace(" 6 "," https://example.org/ ")})
                Check(Updates.ParseRelease(Encoding.UTF8.GetBytes(json.Replace(marker,bad)),new Version(2,2,0,0)).State!=UpdateState.Newer,
                      "Reject invalid static package metadata");
        }
        static void AnonymousChecks() {
            int attempts=0;
            using(var client=new HttpClient(new GitHubStub(req=>{
                attempts++;
                Check(req.Headers.Authorization==null,"Public checks never send credentials");
                return Reply(200,"{\"tag_name\":\"v2.2.0\",\"draft\":false,\"prerelease\":false}");
            }))) {
                var result=Updates.Lookup(client,()=>{throw new Exception("Public check read a secret");},
                    new Version(2,2,0,0),CancellationToken.None).GetAwaiter().GetResult();
                Check(!result.RequiresToken && result.State==UpdateState.Current && attempts==1,"Anonymous public release");
            }
            int reads=0;
            using(var client=new HttpClient(new GitHubStub(req=>{
                if(req.Headers.Authorization==null) return Reply(404);
                Check(req.Headers.Authorization.Parameter=="test-value","Authentication after denial");
                return Reply(200,"{\"tag_name\":\"v2.2.0\",\"draft\":false,\"prerelease\":false}");
            }))) {
                var result=Updates.Lookup(client,()=>{reads++;return "test-value";},new Version(2,2,0,0),
                    CancellationToken.None).GetAwaiter().GetResult();
                Check(result.RequiresToken && reads==1 && result.State==UpdateState.Current,"Optional private fallback");
            }
            var plan=Release("v2.10.0");
            using(var client=new HttpClient(new GitHubStub(req=>{
                Check(req.Headers.Authorization==null,"Anonymous public download");
                return Reply(200,Payload);
            }))) {
                var data=Updates.Download(client,null,plan,null,CancellationToken.None).GetAwaiter().GetResult();
                Check(Encoding.UTF8.GetString(data)==Payload,"Public asset retrieved without credentials");
            }
        }
        static void InstallerChecks() {
            string root=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"Sight test "+Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(root);
            string current=System.IO.Path.Combine(root,"My Sight.exe");
            string source=System.IO.Path.Combine(root,"Sight.exe");
            // Generate an inert metadata fixture. This test never starts a downloaded file.
            var version=new Version(65534,0,0,0);
            var name=new System.Reflection.AssemblyName("Sight"){Version=version};
            var assembly=AppDomain.CurrentDomain.DefineDynamicAssembly(name,System.Reflection.Emit.AssemblyBuilderAccess.Save,root);
            assembly.DefineDynamicModule("Sight","Sight.exe");
            assembly.Save("Sight.exe");
            byte[] valid=System.IO.File.ReadAllBytes(source);
            byte[] original=Encoding.ASCII.GetBytes("previous copy");
            System.IO.File.WriteAllBytes(current,original);
            string previous=Installer.Digest(original), expected=Installer.Digest(valid);
            try {
                foreach(byte[] invalid in new[]{original,System.IO.File.ReadAllBytes(typeof(Studio).Assembly.Location)}) {
                    try {Installer.Stage(current,invalid,version);Check(false,"Invalid metadata accepted");}
                    catch(UpdateError error){Check(error.Kind==UpdateState.Integrity,"Reject malformed or unrelated assembly");}
                }
                try {Installer.Stage(current,valid,Updates.Installed);Check(false,"Reinstall accepted");}
                catch(UpdateError e){Check(e.Kind==UpdateState.Integrity,"Do not replace current version");}
                Check(Installer.HashFile(current)==previous,"Rejected files leave current application intact");
                var stage=Installer.Stage(current,valid,version);
                try {
                    System.IO.File.AppendAllText(stage.Candidate,"changed");
                    try {stage.Swap(expected,version);Check(false,"Changed payload accepted");}
                    catch(UpdateError error){Check(error.Kind==UpdateState.Integrity,"Verify again after staging");}
                    Check(Installer.HashFile(current)==previous,"Do not replace on tampering");
                    System.IO.File.WriteAllBytes(stage.Candidate,valid);
                    stage.Swap(expected,version);
                    Check(Installer.HashFile(current)==expected && Installer.HashFile(stage.Backup)==previous,"Atomic file replacement with backup");
                    stage.Restore(expected);
                    Check(Installer.HashFile(current)==previous && !System.IO.File.Exists(stage.Backup),"Restore previous version");
                } finally {stage.Clean();}
                Check(!System.IO.Directory.Exists(stage.Folder),"Clean up the staging folder");
            } finally {
                System.IO.File.Delete(source);
                System.IO.File.Delete(current);
                System.IO.Directory.Delete(root,false);
            }
        }
        static void UpdateChecks() {
            AnonymousChecks();
            TaggedChecks();
            InstallerChecks();
            using(var cancelled=new CancellationTokenSource()){
                cancelled.Cancel();
                try { Updates.CheckAsync(cancelled.Token).GetAwaiter().GetResult();Check(false,"Cancelled request started"); }
                catch(OperationCanceledException){Check(true,"Cancel before network access");}
            }
            Check(Updates.ParseVersion("v2.2")==new Version(2,2,0,0),"Zero-fill version fields");
            Check(Updates.Display(Updates.ParseVersion("2.1.3.4"))=="2.1.3.4","Display revision");
            foreach(string tag in new[]{null,"","v","v2","1.2-beta.1","//example.org","1.2.3x","1.2\n","1.2/../latest","65535.1","1.2.3.4.5"})
                Check(Updates.ParseVersion(tag)==null,"Reject an invalid version");
            var next=Release("v2.10.1");
            Check(next.State==UpdateState.Newer && next.Page=="https://github.com/JalterPlays/Sight/releases/tag/v2.10.1",
                "Compare versions numerically and ignore server-supplied links");
            Check(Release("v2.2.0").State==UpdateState.Current,"Equal release");
            Check(Release("v1.9.0").State==UpdateState.Current,"Never suggest downgrades");
            Check(Release("2.2.0.1").State==UpdateState.Newer,"Revision update");
            Check(Release("2.3-rc").State==UpdateState.Invalid,"Reject prerelease suffix");
            Check(Release("2.3/not-a-tag").State==UpdateState.Invalid,"Invalid link");
            foreach(string text in new[]{"", "bad data", "{}", "null", "{\"tag_name\":\"v3\"}",
                "{\"tag_name\":\"v3.0\",\"draft\":true,\"prerelease\":false}",
                "{\"tag_name\":\"v3.0\",\"draft\":false,\"prerelease\":true}"})
                Check(Updates.ParseRelease(Encoding.UTF8.GetBytes(text),Updates.Installed).State==UpdateState.Invalid,"Reject invalid release");
            Check(Lookup(404).State==UpdateState.NoRelease,"Repository available but no release");
            foreach(int code in new[]{401,403,404})
                Check(Lookup(404,code).State==UpdateState.Access,"Access required");
            Check(Lookup(401).State==UpdateState.Access,"Authentication failure");
            Check(Lookup(429).State==UpdateState.RateLimit,"Rate limiting");
            Check(Lookup(500).State==UpdateState.Offline,"Server failure");
            Check(Lookup(302).State==UpdateState.Offline,"Reject metadata redirects");
            Check(!GitHubAccess.Valid("plain password") && !GitHubAccess.Valid("") &&
                GitHubAccess.Valid("github_pat_"+new string('x',32)),"Fine-grained token input");
            foreach(string bad in new[]{"",Package(""),Package().Replace("125","0"),Package().Replace("Sight.exe","Sight.zip"),
                Package().Replace("uploaded","new"),Package().Replace("size\":6","size\":67108864")})
                Check(Release("v3.0",bad).State==UpdateState.MissingPackage,"Require one complete, verifiable executable");
            Check(Release("v3.0",Package()+","+Package()).State==UpdateState.Invalid,"Duplicate executable");
            Check(Release("v3.0",Package("sha256:bad")).State==UpdateState.Invalid,"Malformed hash");
            CheckDownload(next,Payload,null,true);
            CheckDownload(next,Payload,"https://release-assets.githubusercontent.com/github-production-release-asset/file?sig=opaque",true);
            CheckDownload(next,"edited",null,false);
            CheckDownload(next,"short",null,false);
            CheckDownload(next,"oversize",null,false);
            foreach(string bad in new[]{"http://release-assets.githubusercontent.com/file","https://example.org/file",
                "https://objects.githubusercontent.com.evil.test/file","https://objects.githubusercontent.com:444/file",
                "https://user@objects.githubusercontent.com/file","https://api.github.com/file"})
                CheckDownload(next,Payload,bad,false);
            string sum=Installer.Digest(Encoding.UTF8.GetBytes(Payload))+"  Sight.exe\n";
            var fallback=Release("v3.0",Package("")+",{\"name\":\"SHA256.txt\",\"id\":126,\"state\":\"uploaded\",\"size\":"+sum.Length+"}");
            CheckDownload(fallback,Payload,null,true,sum);
            CheckDownload(fallback,Payload,null,false,sum.Replace("Sight.exe","Other.exe"));
            CheckDownload(fallback,"edited",null,false,sum);
            Check(!Installer.Digest(Encoding.ASCII.GetBytes("a")).Equals(Installer.Digest(Encoding.ASCII.GetBytes("b"))),"Distinct integrity checks");
        }
        static void PumpUntil(Func<bool> condition) {
            var limit=System.Diagnostics.Stopwatch.StartNew();
            while(!condition() && limit.ElapsedMilliseconds<3000) {
                Application.DoEvents();System.Threading.Thread.Sleep(5);
            }
            Check(condition(),"Timed out waiting for UI");
        }
        void UpdateInteraction(ref double now) {
            var pending=new TaskCompletionSource<UpdateResult>();
            int calls=0;
            checkForUpdates=token=>{Interlocked.Increment(ref calls);return pending.Task;};
            ClickAt(575,34);ClickAt(575,34);
            PumpUntil(()=>calls>0);
            Check(calls==1 && updateRequest!=null && !Available(CheckId) && Spinner,"Prevent duplicate requests");
            Check(!Available(ScreenId),"Keep screen menu out of the transfer controls");
            ClickAt(620,150);
            Check(settings.Style==Shape.Dot,"Editing stays responsive");
            var transfer=new TaskCompletionSource<Installer>();
            prepareUpdate=(plan,progress,cancel)=>{
                cancel.Register(()=>transfer.TrySetCanceled());
                progress.Report(42);
                return transfer.Task;
            };
            pending.SetResult(Release("v2.10.0"));
            PumpUntil(()=>downloadPercent==42);
            PumpUntil(()=>update!=null);
            Check(update.State==UpdateState.Newer && names[ViewUpdate]=="View release" && Spinner && names[UpdateAction]=="Cancel","Automatic download state");
            Check(AccessibilityObject.GetChildCount()==TrayBtn+4 && AccessibilityObject.GetChild(ChildIndex(ViewUpdate)).Description.Contains("2.10.0"),
                "Expose update details to accessibility clients");
            now+=300;
            ClickAt(534,149);
            Check(settings.Style==Shape.Dot,"Block clicks through the results panel");
            Key(Keys.Tab);Check(focused==DismissUpdate,"Tab into popup");
            Key(Keys.Shift|Keys.Tab);Check(focused==UpdateAction,"Wrap popup focus");
            Key(Keys.Escape);
            PumpUntil(()=>updateRequest==null);
            Check(transfer.Task.IsCanceled && update==null && !Available(ViewUpdate),"Escape cancels a transfer");
            transfer=new TaskCompletionSource<Installer>();
            ClickAt(575,34);PumpUntil(()=>downloadPercent==42 && update!=null);
            ClickAt(642,102);
            Check(update==null && CanCancelInHeader && Available(CheckId) &&
                ItemLabel(CheckId).Contains("Cancel") && !transfer.Task.IsCanceled,"Dismiss leaves toolbar cancel available");
            ClickAt(575,34);PumpUntil(()=>updateRequest==null);
            Check(transfer.Task.IsCanceled && !CanCancelInHeader,"Toolbar cancels a hidden transfer");
            checkForUpdates=token=>Task.FromResult(new UpdateResult(UpdateState.Access));
            ClickAt(575,34);
            PumpUntil(()=>update!=null);
            Check(names[UpdateAction]=="Connect" && updateTitle.Contains("GitHub"),"Private repo instructions");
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
            Check(AccessibilityObject.GetChildCount()==TrayBtn+1,"Accessible child count");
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
            if(Native.Windows) Native.InitializeDpi();
            ProfileChecks();BindingChecks();PersistenceChecks();SignatureChecks();
            Geometry();
            DisplayGeometry();
            UpdateChecks();
            var t=new Tween(0);
            t.To(1,0,200);
            float mid=t.Get(80);t.To(0,80,100);
            Check(mid==t.Get(80) && mid>0 && mid<1 && t.Get(180)==0,"Tween reversal");
            Application.EnableVisualStyles();
            Console.WriteLine("Editor workspace {0}, maximum window {1}",Screen.PrimaryScreen.WorkingArea,SystemInformation.MaxWindowTrackSize);
            StudioChecks();
            LaunchChecks(args.Length==1?args[0]:null);
            PlacementGeometry();
            WithWindow(w=>w.HudInteraction());
            Console.WriteLine("Profiles, shortcuts, tray and displays passed");
            using(var editor=new Studio(new Settings())) {
                var area=Screen.PrimaryScreen.WorkingArea;
                Console.WriteLine("Default editor bounds {0}, client {1}",editor.Bounds,editor.ClientSize);
                Check(area.Contains(editor.Bounds) && editor.ClientSize.Width==Math.Round(W*editor.scale)
                    && editor.ClientSize.Height==Math.Round(H*editor.scale),"Default editor fits the Windows working area");
            }
            foreach(float zoom in new[]{.8f,1f,1.25f,1.5f,2f}) {
                if(!Native.Windows) DisplayInteraction(zoom);
                double now=0;
                var s=new Settings();
                using(var window=new Studio(s,()=>now,zoom)){
                    var expected=new Size((int)Math.Round(W*zoom),(int)Math.Round(H*zoom));
                    Console.WriteLine("Scale {0:P0} expected {1}, actual {2}, client {3}",zoom,expected,window.Size,window.ClientSize);
                    // WinForms limits a top-level window to the desktop tracking size.
                    // Verify both that native limit and the complete, unclipped virtual drawing.
                    var maximum=SystemInformation.MaxWindowTrackSize;
                    var nativeSize=Native.Windows?new Size(Math.Min(expected.Width,maximum.Width),
                        Math.Min(expected.Height,maximum.Height)):expected;
                    Check(window.Size==nativeSize && window.ClientSize==nativeSize,"Native window geometry at "+zoom);
                    using(var full=new Bitmap(expected.Width,expected.Height)) {
                        using(var g=Graphics.FromImage(full)) window.DrawFrame(g);
                        Check(full.GetPixel((int)(904*zoom),(int)(610*zoom)).ToArgb()==Art.Panel.ToArgb(),
                            "Tray button rendered at the bottom right at "+zoom);
                        Check(full.GetPixel((int)(640*zoom),(int)(529*zoom)).ToArgb()==Art.Accent.ToArgb(),
                            "Outline control at requested scale "+zoom);
                    }
                    var work=Screen.PrimaryScreen.WorkingArea.Size;
                    float fitted=FitScale(zoom,work);
                    Check(fitted<=zoom && Math.Round(W*fitted)<=work.Width-12 && Math.Round(H*fitted)<=work.Height-12,
                        "Production DPI fit at "+zoom);
                    Check(FitScale(zoom,new Size(3840,2160))==zoom,"Full requested scale on a 4K display");
                    if(args.Length==1) window.Snap(System.IO.Path.Combine(args[0],"ui"+(int)(100*zoom)+".png"));
                    if(!Native.Windows && zoom>=1 && zoom<=1.5f) window.Interaction(ref now);
                }
            }
            Console.WriteLine("Passed {0} checks.",passed);
        }
    }
}
