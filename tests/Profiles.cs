using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Sight {
    internal sealed partial class Studio {
        static void ProfileChecks() {
            var s=new Settings();
            s.Set(3,0);s.Set(0,1);
            s.Ink=Color.Gold;s.Outline=false;
            string expected=s.Design.Code();
            s.Choose(Shape.Dot);
            Check(s.Values[3]==4,"Adapt an empty center for dot mode");
            s.Ink=Color.Red;s.Outline=true;
            s.Choose(Shape.Ring);
            Check(s.Values[0]==8,"Adapt a 1px arm for a ring");
            s.Choose(Shape.Cross);
            Check(s.Design.Code()==expected && s.Values[3]==0 && s.Values[0]==1,"Recover the original cross after switching");
            s.Choose(Shape.Dot);
            Check(s.Ink.ToArgb()==Color.Red.ToArgb() && s.Outline,"Per-shape appearance");
            s.Active.X=35;s.Active.Y=-18;
            var duplicate=s.Active.Duplicate("Test");
            duplicate.Current.Values[3]=8;
            duplicate.Choose(Shape.Cross);
            duplicate.Current.Values[3]=5;
            Check(s.Values[3]==4 && duplicate.X==35 && duplicate.Y==-18,"Deep copy and position");
            s.Choose(Shape.Cross);
            Check(s.Values[3]==0,"Duplicate does not share hidden shapes");
            Check(s.Active.Current.Code()==expected,"Position omitted from share code");

            var library=s.Profiles;
            Check(library.Add(duplicate) && library.Selected==3,"Append and select a profile");
            Check(!library.Add(duplicate.Duplicate("TEST")),"Case-insensitive name collision");
            foreach(var value in new[]{"","   ","A\nB","left\u202eright","\ud800",new string('a',25)})
                Check(!Profile.ValidName(value),"Reject unsafe or long names");
            Check(Profile.ValidName("夜景 ✦ 🎯") && Profile.ValidName("Day & Night"),"Accept Unicode and ordinary punctuation");
            library.Items[0].Name="夜景 🎯";
            string longName=new string('a',24);
            Check(library.Add(new Profile(longName,new Look())),"Maximum name length");
            Check(library.Unique(longName)==new string('a',22)+" 2","Unique truncated name");
            while(!library.Full) Check(library.Add(new Profile(library.Unique("New"),new Look())),"Fill profile slots");
            Check(!library.Add(new Profile("extra",new Look())) && library.Items.Count==Library.Limit,"Bounded library size");
            library.Cycle(1);
            Check(library.Selected==0,"Wrap forward through profiles");
            library.Cycle(-1);
            Check(library.Selected==Library.Limit-1,"Wrap backwards through profiles");
            library.Selected=3;
            byte[] bytes=library.Pack();
            var read=Library.Unpack(bytes);
            Check(read!=null && read.Items.Count==Library.Limit && read.Active.Name=="Test" &&
                read.Items[0].Name=="夜景 🎯" && read.Active.Y==-18,"Profile library round trip");
            Check(Convert.ToBase64String(read.Pack())==Convert.ToBase64String(bytes),"Stable library round trip");
            read.Active.Choose(Shape.Dot);
            Check(read.Active.Current.Values[3]==8,"Hidden shapes survive restart");
            for(int i=0;i<bytes.Length;i+=13) {
                byte[] truncated=new byte[i];
                Array.Copy(bytes,truncated,i);
                Check(Library.Unpack(truncated)==null,"Truncation leaves legacy recovery available");
            }
            Check(Library.Unpack(null)==null && Library.Unpack(new byte[8193])==null,"Reject missing and oversized libraries");
            foreach(int index in new[]{0,1,2,3,4}) {
                var bad=(byte[])bytes.Clone();bad[index]=255;
                Check(Library.Unpack(bad)==null,"Reject damaged profile data");
            }
            var trailing=new byte[bytes.Length+1];bytes.CopyTo(trailing,0);
            Check(Library.Unpack(trailing)==null,"Reject trailing profile data");
            while(read.Items.Count>1) read.RemoveActive();
            read.RemoveActive();
            Check(read.Items.Count==1 && read.Selected==0,"Retain the last profile");

            var codes=new HashSet<string>();
            for(int i=0;i<Presets.Count;i++) {
                var preset=Presets.Create(i);
                string code=preset.Current.Code();
                Check(preset.Current.Valid() && codes.Add(code),"Distinct, valid gallery presets");
                var imported=Look.Decode(" "+code+"\n");
                Check(imported!=null && imported.Code()==code,"Import a copied code");
                imported.Ink=Color.Black;
                Check(Presets.Create(i).Current.Code()==code,"Gallery remains immutable");
                for(int n=0;n<code.Length;n++){
                    string typo=code.Substring(0,n)+(code[n]=='A'?"B":"A")+code.Substring(n+1);
                    Check(Look.Decode(typo)==null,"Detect a one-character typo");
                }
            }
            foreach(string text in new[]{null,"",new string('A',200),"SIGHT1-!!!!!!!!!!!!!!!",expected+"=",
                "file://example","https://example.invalid","SIGHT1-AAAAAAAAAAAAAAA"})
                Check(Look.Decode(text)==null,"Reject arbitrary imports");
            var invalid=new Look();
            invalid.Values[4]=255;
            Check(Look.Decode(invalid.Code())==null,"Reject an out-of-range design even with a valid typo check");
            var screen=new DisplayTarget("left",2,new Rectangle(-1600,-900,1600,900),false);
            var bounds=screen.AtOffset(-37,25);
            Check(bounds.X+64==-837 && bounds.Y+64==-425,"Offsets on a screen left of and above primary");
            var small=new DisplayTarget("small",3,new Rectangle(55,28,641,481),true);
            Check(small.Bounds.Contains(small.AtOffset(500,-500)) &&
                small.AtOffset(0,0)==small.OverlayBounds,"Keep offsets within a smaller display");
        }

        static void BindingChecks() {
            var bindings=Shortcuts.Defaults();
            Check(Shortcuts.ValidSet(bindings) && Shortcuts.Modifiers(bindings[0])==0x4003,"Default bindings do not repeat");
            foreach(var bad in new[]{Keys.X,Keys.Shift|Keys.N,Keys.Alt|Keys.F4,Keys.Control|Keys.F12,
                Keys.Control|Keys.LWin,Keys.Alt|Keys.Delete,(Keys)(-1)})
                Check(!Shortcuts.Valid(bad),"Reject unsupported global shortcuts");
            Check(!Shortcuts.ValidSet(new[]{bindings[0],bindings[0],Keys.None}),"Reject duplicate saved hotkeys");
            Check(Shortcuts.ValidSet(new Keys[3]),"Every shortcut can be disabled");
            var registered=new Dictionary<int,Keys>();
            Keys busy=Keys.Alt|Keys.F7;
            using(var hotkeys=new Shortcuts(bindings,(i,k)=>{
                if(k==busy || registered.ContainsKey(i) || registered.ContainsValue(k)) return false;
                registered.Add(i,k);return true;
            },id=>registered.Remove(id))) {
                Check(hotkeys.Index(1)==0 && registered.Count==3,"Register all three actions");
                Check(hotkeys.Bind(0,busy)!=null && registered[1]==bindings[0],"Conflict preserves working shortcut");
                Check(hotkeys.Bind(2,bindings[0])!=null && registered.Count==3,"Cannot override a different action");
                var fresh=Keys.Control|Keys.Shift|Keys.D7;
                Check(hotkeys.Bind(0,fresh)==null && hotkeys.Index(4)==0 && !registered.ContainsKey(1) &&
                    Shortcuts.Describe(fresh)=="Ctrl + Shift + 7","Rebind a hotkey");
                Check(hotkeys.Bind(0,Keys.None)==null && registered.Count==2 && hotkeys.Index(4)<0,"Clear a hotkey");
                hotkeys.Reset();
                Check(registered.Count==3 && bindings[0]==Shortcuts.Defaults()[0],"Reset bindings");
            }
            Check(registered.Count==0,"Release all hotkeys at shutdown");
        }

        static void SignatureChecks() {
            var payload=Encoding.UTF8.GetBytes(Payload);
            Check(UpdateTrust.Verify(payload,Fixture),"Validate a signature made with the offline key");
            Check(!UpdateTrust.Verify(payload,new string('A',512)) &&
                !UpdateTrust.Verify(payload,null) && !UpdateTrust.Verify(payload,new string('?',512)) &&
                !UpdateTrust.Verify(new byte[]{0,1,2},Fixture),"Reject missing, corrupt or mismatched signatures");
            foreach(var bad in new[]{"",SignedNote+"\\n"+SignedNote,SignedNote.Replace("v1","v4"),"something "+SignedNote}){
                string json="{\"tag_name\":\"v9.0.0\",\"draft\":false,\"prerelease\":false,\"body\":\""+bad+
                    "\",\"assets\":["+Package()+"]}";
                Check(Updates.ParseRelease(Encoding.UTF8.GetBytes(json),Updates.Installed).State==UpdateState.Signature,
                    "Reject invalid release signatures before downloading");
            }
            string forged="edited";
            var plan=Release("v9.0.0",Package("sha256:"+Installer.Digest(Encoding.UTF8.GetBytes(forged))));
            using(var http=new System.Net.Http.HttpClient(new GitHubStub(req=>Reply(200,forged)))) {
                try {
                    Updates.Download(http,null,plan,null,CancellationToken.None).GetAwaiter().GetResult();
                    Check(false,"Checksum replacement must not bypass signing");
                } catch(UpdateError e) {Check(e.Kind==UpdateState.Signature,"Reject a substituted file and checksum");}
            }
            try {
                Installer.Prepare(payload,new Version(99,0,0,0),null,CancellationToken.None);
                Check(false,"Never stage unsigned bytes");
            } catch(UpdateError e) {Check(e.Kind==UpdateState.Signature,"Installer also checks signatures");}
        }

        static string TemporarySettings() {return @"Software\SightTests-"+Guid.NewGuid().ToString("N");}
        static void PersistenceChecks() {
            string test=TemporarySettings();
            try {
                using(var k=Registry.CurrentUser.CreateSubKey(test)) {
                    k.SetValue("Arm length",16);k.SetValue("OverlayScreen","virtual");
                    k.SetValue("Gap",11);k.SetValue("Color",Color.Coral.ToArgb());
                    k.SetValue("Style",2);k.SetValue("Outline",0);k.SetValue("Scene",2);k.SetValue("Zoom",0);
                }
                var s=Settings.Load(test);
                Check(s.Values[0]==16 && s.Ink.ToArgb()==Color.Coral.ToArgb() && s.Values[2]==11 &&
                    s.Style==Shape.Ring && !s.Outline && s.Scene==2 && s.Zoom==0 && s.ScreenKey=="virtual" &&
                    s.OverlayOn,"Upgrade legacy settings to a first profile");
                s.Active.X=-24;s.Active.Y=8;s.Active.Name="Night";
                s.Profiles.Cycle(1);
                s.OverlayOn=false;s.Bindings[1]=Keys.Control|Keys.Alt|Keys.F8;
                s.MinimizeToTray=true;
                Check(s.Save(),"Save the upgraded profile");
                var reopened=Settings.Load(test);
                Check(!reopened.OverlayOn && reopened.Profiles.Selected==1 && reopened.MinimizeToTray &&
                    reopened.Bindings[1]==s.Bindings[1],"Overlay off, shortcuts, tray and selected profile survive restart");
                reopened.Profiles.Cycle(-1);
                Check(reopened.Active.X==-24 && reopened.Active.Name=="Night" && reopened.Active.Y==8,
                    "Profile-specific positions survive restart");
                using(var k=Registry.CurrentUser.OpenSubKey(test,true)) {
                    k.SetValue("ProfilesV1",new byte[]{1,2,3});k.SetValue("Shortcut1",-5);
                }
                var recovered=Settings.Load(test);
                Check(recovered.Style==Shape.Dot && !recovered.OverlayOn && recovered.Bindings[1]==Shortcuts.Defaults()[1],
                    "Damaged profile data falls back to the last visible look");
            } finally {Registry.CurrentUser.DeleteSubKey(test,false);}
        }
    }
}
