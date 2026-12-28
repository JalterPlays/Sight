using System;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Sight {
    internal sealed partial class Studio {
        void Press(int id) {
            var r=regions[id];
            ClickAt(r.X+r.Width/2,r.Y+r.Height/2);
        }
        void CheckControls() {
            var reader=AccessibilityObject;
            Check(reader.GetChildCount()==VisibleItems,"Visible controls only");
            for(int i=0;i<VisibleItems;i++) {
                var node=reader.GetChild(i);
                Check(node!=null && !String.IsNullOrEmpty(node.Name) && node.Bounds.Width>0 && node.Bounds.Height>0,
                    "Named and reachable control "+i);
            }
        }
        void LibraryInteraction(ref double now) {
            Show();Application.DoEvents();
            var original=settings.Active;
            Slide(3,0,false);Slide(0,1,false);
            string design=settings.Design.Code();
            Press(ShapeId+1);Press(ShapeId+2);Press(ShapeId);
            Check(settings.Design.Code()==design && mark.GetPixel(64,64).A==0,"Round trip through dot and ring");
            Press(ProfilesBtn);
            now+=80;
            Check(panel==PanelKind.Profiles && (Motion?reveal.Get(now)>0 && reveal.Get(now)<1:reveal.Get(now)==1),
                "Open the library with motion preference");
            now+=350;
            CheckControls();
            Check(!Available(ShapeId) && Available(Card) && Selected(Card) &&
                AccessibilityObject.GetChild(ChildIndex(ProfilesBtn)).Value==original.Name,"Replace editor controls with library");
            Press(Card+3);
            Check(panel==PanelKind.Create && prompt.Visible,"New profile from empty tile");
            prompt.Text="  ";
            Key(Keys.Enter);
            Check(problem && panel==PanelKind.Create && !Available(PromptAccept),"Empty name blocked");
            prompt.Text="ICE DOT";
            Check(problem && !Available(PromptAccept),"Reject case-only collision");
            prompt.Text="Custom";
            Key(Keys.Enter);
            Check(panel==PanelKind.Profiles && settings.Active.Name=="Custom" && Total==4 && !Present(Card+4),
                "Create and select a new profile");
            Press(RenameBtn);prompt.Text="Scope";Press(PromptAccept);
            Check(settings.Active.Name=="Scope" && Total==4,"Rename without changing count");
            Press(DuplicateBtn);
            Key(Keys.Enter);
            Check(Total==5 && settings.Active.Name=="Scope copy" && page==1 && Selected(Card),"Duplicate navigates to next page");
            Press(PrevPage);
            Check(page==0 && Available(NextPage),"Previous library page");
            Key(Keys.PageDown);
            Check(page==1 && Available(PrevPage),"Keyboard paging");
            Press(RemoveBtn);
            Key(Keys.Escape);
            Check(Total==5 && panel==PanelKind.Profiles,"Cancel deletion");
            Press(RemoveBtn);Press(PromptAccept);
            Check(Total==4 && settings.Active.Name=="Scope" && page==0,"Confirm deletion and select neighbour");

            Press(GalleryTab);
            Check(Gallery && PageCount==2 && !Available(RemoveBtn) && Available(Card+5),"Open six gallery tiles");
            CheckControls();
            Press(NextPage);
            string fromPreset=Presets.Create(6).Current.Code();
            Press(Card);
            Check(panel==PanelKind.Profiles && settings.Design.Code()==fromPreset &&
                settings.Profiles.Items.Contains(original) && Total==5,"Preset becomes a new editable profile");
            if(!Native.Windows) {
                Press(CopyBtn);
                Check(panel==PanelKind.Copy && prompt.ReadOnly && prompt.Text==fromPreset && Clipboard.GetText()==fromPreset,
                    "Copy a code to the isolated clipboard");
                Key(Keys.Enter);
            }
            Press(ImportBtn);prompt.Text="SIGHT1-xxxxxxxxxxxxxxx";
            Key(Keys.Enter);
            Check(problem && imported==null && !Available(PromptAccept) && panel==PanelKind.Import,"Invalid code stays in the editor");
            prompt.Text=design;
            Check(!problem && imported!=null && sample!=null,"Preview a valid design");
            Press(PromptAccept);
            Check(Total==6 && settings.Active.Name=="Imported" && settings.Design.Code()==design &&
                settings.Active.X==0 && settings.Active.Y==0,"Import without affecting placement");
            Press(PrevPage);Press(Card);
            Check(settings.Active==original && panel==PanelKind.Closed,"Direct selection returns to editor");
            Key(Keys.Control|Keys.P);
            Check(panel==PanelKind.Profiles,"Open library shortcut");
            Key(Keys.Escape);
            Check(panel==PanelKind.Closed,"Close library without losing active profile");
            now+=300;
            Press(PositionBtn);now+=300;
            Check(panel==PanelKind.Position,"Open position controls");
            CheckControls();
            Press(XMinus);Press(YPlus);
            Check(original.X==-1 && original.Y==1,"Single-pixel nudge");
            Key(Keys.Right|Keys.Shift);Key(Keys.Up);
            Check(original.X==9 && original.Y==0,"Shift nudge and normal arrow");
            Press(XValue);field.Text="-23";Key(Keys.Enter);
            Press(YValue);field.Text="42";Key(Keys.Enter);
            Check(original.X==-23 && original.Y==42,"Type signed offsets");
            Press(YValue);field.Text="-1";Key(Keys.Escape);
            Check(original.Y==42,"Cancel typed offset");
            Press(XValue);field.Text="999";Key(Keys.Enter);
            Check(original.X==OffsetLimit(false),"Clamp offset on commit");
            Press(DefaultBtn);
            Check(original.X==0 && original.Y==0,"Reset to exact center");
            SetOffset(false,13);Press(DoneBtn);
            CycleProfile(1);
            Check(settings.Active.X==0,"Positions independent between profiles");
            CycleProfile(-1);
            Check(original==settings.Active && original.X==13,"Recover the selected profile's own offset");

            Press(ShortcutsBtn);now+=300;
            Check(panel==PanelKind.Shortcuts && Available(Bind),"Hotkeys available");
            CheckControls();
            if(!Native.Windows) {
                Press(Bind);Key(settings.Bindings[1]);
                Check(recording==0 && problem,"Report collision without losing the previous binding");
                Key(Keys.Control|Keys.Shift|Keys.F6);
                Check(recording==-1 && settings.Bindings[0]==(Keys.Control|Keys.Shift|Keys.F6),"Change overlay shortcut");
                Press(Bind+2);Key(Keys.Back);
                Check(settings.Bindings[2]==Keys.None,"Disable a cycle shortcut");
                Press(DefaultBtn);
                ShortcutMessage(2);
                Check(settings.Profiles.Selected==1,"Next profile message");
                ShortcutMessage(3);
                Check(settings.Profiles.Selected==0,"Previous profile message");
                Press(Bind);Key(Keys.Escape);
                Check(recording==-1 && panel==PanelKind.Shortcuts,"Escape exits recording");
            }
            Press(DoneBtn);now+=300;
            if(!Native.Windows) {
                Press(ScreenId);Application.DoEvents();
                var item=screenMenu.Items[screenMenu.Items.Count-1];
                Check(item is IdentifyRow && item.AccessibleName=="Identify screens","Screen menu has identify");
                item.PerformClick();
                Check(badges.Count==2 && identifyDelay.Enabled && badges[0].Visible && badges[1].Visible &&
                    badges[0].Text=="Screen 1" && badges[1].Text=="Screen 2","Number the connected monitors");
                ReloadScreens();
                Check(badges.Count==0 && !identifyDelay.Enabled,"Clear labels on a display change");
            }
            Close();Application.DoEvents();
        }

        static void StudioChecks() {
            var first=new DisplayTarget("primary",1,new Rectangle(0,0,1920,1080),true);
            var second=new DisplayTarget("portrait",2,new Rectangle(-1080,-300,1080,1920),false);
            foreach(float size in new[]{.8f,1f,1.25f,1.5f,2f}) {
                string key=TemporarySettings();
                try {
                    var s=new Settings(key){OverlayOn=false,Animate=size!=1.5f};
                    if(Native.Windows) s.Bindings=new Keys[3];
                    double now=0;
                    using(var w=new Studio(s,()=>now,size,()=>new[]{first,second}))
                        w.LibraryInteraction(ref now);
                } finally {Registry.CurrentUser.DeleteSubKey(key,false);}
            }
            DesktopChecks();
            if(Native.Windows) {
                string key=TemporarySettings();
                try {
                    var s=new Settings(key){OverlayOn=false,Bindings=new Keys[3]};
                    double now=0;
                    using(var w=new Studio(s,()=>now)) {
                        w.Show();Application.DoEvents();
                        w.allowMotion=true; // Exercise animated updates even on a reduced-motion runner.
                        w.UpdateInteraction(ref now);
                        w.Close();
                    }
                } finally {Registry.CurrentUser.DeleteSubKey(key,false);}
            }
        }

        static void DesktopChecks() {
            string key=TemporarySettings();
            try {
                var options=new Settings(key){OverlayOn=false,Bindings=new Keys[3],Animate=false};
                using(var w=new Studio(options)) {
                    w.Show();Application.DoEvents();
                    Check(w.displays.Active!=null && !w.enabled && (w.layer==null || !w.layer.Visible),"Open with overlay explicitly off");
                    if(!Native.Windows) {
                        w.SetUpTray();
                        options.MinimizeToTray=true;
                    } else {w.Press(ShortcutsBtn);w.Press(TrayOption);w.Press(DoneBtn);}
                    Check(options.MinimizeToTray,"Windows tray preference");
                    if(Native.Windows) {
                        // Use an uncommon combination and release it before leaving this test.
                        const Keys combo=Keys.Control|Keys.Alt|Keys.Shift|Keys.F9;
                        Check(w.shortcuts.Bind(1,combo)==null && w.shortcuts.Index(2)==1,
                            "Windows registers an available combination");
                        var msg=Message.Create(w.Handle,0x0312,new IntPtr(2),IntPtr.Zero);
                        w.WndProc(ref msg);
                        Check(options.Profiles.Selected==1,"A Windows hotkey message switches the active profile");
                        Check(w.shortcuts.Bind(1,Keys.None)==null && w.shortcuts.Index(2)<0,
                            "Windows shortcut can be released");
                        w.SelectProfile(0);
                        w.Press(TrayBtn);
                    } else w.HideToTray();
                    Application.DoEvents();
                    Check(w.inTray && !w.Visible && w.tray.Visible,"Hide to notification area");
                    w.BuildTrayMenu();w.BuildTrayMenu();
                    w.trayMenu.Items[3].PerformClick();
                    Check(options.Profiles.Selected==1,"Change profiles in the tray");
                    w.trayMenu.Items[0].PerformClick();Application.DoEvents();
                    Check(!w.inTray && w.Visible && !w.tray.Visible,"Restore the editor from the tray");
                    w.Identify();
                    Check(w.badges.Count==w.displays.Screens.Length,"Identify Windows displays");
                    w.DismissIdentification();
                    w.SetOffset(false,11);w.SetOffset(true,-8);
                    w.HideToTray();Application.DoEvents();
                    w.ToggleOverlay();Application.DoEvents();
                    Check(w.layer==null || !w.layer.Visible || w.layer.Protected,"Display only after Windows confirms capture exclusion");
                    if(Native.Windows) {
                        var screen=w.displays.Active;
                        Console.WriteLine("Windows overlay protected={0}, visible={1}, position={2}",w.layer.Protected,
                            w.layer.Visible,w.layer.Bounds);
                        Check(!w.covered && w.layer.Visible==w.layer.Protected,"Tray overlay follows Windows capture status");
                        if(Native.Supported()) Check(w.layer.Bounds==screen.AtOffset(11,-8),"Apply signed offsets on Windows");
                    }
                    if(!Native.Windows) w.secure=true;
                    if(w.secure) {
                        w.ToggleOverlay();
                        Check(!options.OverlayOn && !w.enabled && options.Save() && !Settings.Load(key).OverlayOn,
                            "Toggling the overlay off writes a persistent preference");
                    }
                    w.Close();
                    Check(w.tray==null && w.shortcuts==null,"Close frees tray and shortcut registrations");
                }
            } finally {Registry.CurrentUser.DeleteSubKey(key,false);}
        }
    }
}
