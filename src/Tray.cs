using System;
using System.Windows.Forms;

namespace Sight {
    internal sealed partial class Studio {
        Shortcuts shortcuts;
        NotifyIcon tray;
        ContextMenuStrip trayMenu;
        bool inTray;
        int recording=-1;
        readonly Timer saveDelay=new Timer {Interval=550};
        bool saveFailed;
        void ScheduleSave() {
            if(!Native.Windows || closing || !shown) return;
            saveDelay.Stop();
            saveDelay.Start();
        }
        void SetUpDesktop() {
            shortcuts=new Shortcuts(settings.Bindings,
                (id,keys)=>!Native.Windows || Native.RegisterHotKey(Handle,id,Shortcuts.Modifiers(keys),(uint)(keys&Keys.KeyCode)),
                id=>{if(Native.Windows) Native.UnregisterHotKey(Handle,id);});
            if(!Native.Windows) return;
            saveDelay.Tick+=(sender,e)=>{
                saveDelay.Stop();
                if(closing) return;
                saveFailed=!settings.Save();
                Invalidate();
            };
            SetUpTray();
        }
        void SetUpTray() {
            trayMenu=new ContextMenuStrip {ShowImageMargin=false,ShowCheckMargin=true};
            BuildTrayMenu();
            trayMenu.Opening+=(sender,e)=>{BuildTrayMenu();e.Cancel=false;};
            tray=new NotifyIcon {Icon=Icon,Text="Sight",ContextMenuStrip=trayMenu};
            tray.BalloonTipClicked+=(s,e)=>ShowTrayNotice();
            tray.MouseClick+=(sender,e)=>{if(e.Button==MouseButtons.Left) RestoreEditor();};
        }
        void UpdateTrayText() {
            if(tray==null || !tray.Visible) return;
            string status=!enabled?"Off":!secure?"Blocked":displays.Active==null?"On":displays.Active.Name;
            tray.Text=updateAvailable==null?"Sight  ·  "+settings.Active.Name+"  ·  "+status:
                "Sight "+AvailableVersion+" available  ·  "+status;
        }
        Action<NotifyIcon,string> showTrayTip=(icon,version)=>{
            if(Native.Windows) icon.ShowBalloonTip(5000,"Sight "+version+" is available",
                "Click to see release details.",ToolTipIcon.Info);
        };
        void NotifyTray() {
            if(tray==null || !tray.Visible) return;
            try {
                showTrayTip(tray,AvailableVersion);
            } catch(System.ComponentModel.Win32Exception) {
                // The tray menu still shows the update if the shell is unavailable.
            }
        }
        void ShowTrayNotice() {
            if(closing || updateAvailable==null) return;
            RestoreEditor();
            ShowUpdate(updateAvailable);
        }
        void BuildTrayMenu() {
            while(trayMenu.Items.Count>0) {
                var item=trayMenu.Items[0];
                trayMenu.Items.RemoveAt(0);
                item.Dispose();
            }
            trayMenu.Items.Add("Open Sight",null,(s,e)=>RestoreEditor());
            var toggle=new ToolStripMenuItem(enabled && !secure?"Retry overlay":"Overlay",null,(s,e)=>ToggleOverlay()) {
                Checked=enabled && secure
            };
            trayMenu.Items.Add(toggle);
            var profiles=new ToolStripMenuItem("Profiles");
            for(int i=0;i<settings.Profiles.Items.Count;i++){
                int index=i;
                var row=new ToolStripMenuItem(settings.Profiles.Items[i].Name.Replace("&","&&"),null,(s,e)=>SelectProfile(index));
                row.Checked=index==settings.Profiles.Selected;
                profiles.DropDownItems.Add(row);
            }
            trayMenu.Items.Add(profiles);
            trayMenu.Items.Add("Next profile",null,(s,e)=>CycleProfile(1));
            var drag=trayMenu.Items.Add("Drag HUD",null,(s,e)=>BeginInvoke(new Action(MoveHud)));
            drag.Enabled=CanPlaceHud;
            if(updateAvailable!=null)
                trayMenu.Items.Add("Sight "+AvailableVersion+" available",null,(s,e)=>ShowTrayNotice());
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("Exit Sight",null,(s,e)=>Close());
        }
        void HideToTray() {
            if(tray==null || inTray || closing || pickerOpen) return;
            if(PromptOpen) SetPanel(PanelKind.Closed);
            EndInput(true);
            recording=-1;
            DismissIdentification();
            tray.Visible=true;
            inTray=true;
            Hide();
            editing=false;
            RefreshDesktop();
            Finish();
        }
        void RestoreEditor() {
            if(closing) return;
            if(movingHud!=null) movingHud.Cancel();
            inTray=false;
            WindowState=FormWindowState.Normal;
            Show();
            KeepEditorVisible();
            Activate();
            if(tray!=null) tray.Visible=false;
            RefreshDesktop();
        }
        void ToggleOverlay() {
            if(!enabled || secure) enabled=!enabled;
            settings.OverlayOn=enabled;
            ScheduleSave();
            RefreshDesktop();
        }
        bool ShortcutMessage(int id) {
            if(shortcuts==null || closing) return false;
            int i=shortcuts.Index(id);
            if(i<0) return false;
            if(movingHud!=null) return true;
            if(recording>=0 && !inTray) {RecordKey(settings.Bindings[i]);return true;}
            if(i==0) ToggleOverlay();
            else if(!pickerOpen && !PromptOpen) CycleProfile(i==1?1:-1);
            return true;
        }
        void CycleProfile(int step) {
            if(PromptOpen || pickerOpen) return;
            EndInput(true);
            settings.Profiles.Cycle(step);
            ProfileChanged();
        }
        void RecordKey(Keys keys) {
            var k=keys&Keys.KeyCode;
            if(k==Keys.ControlKey || k==Keys.ShiftKey || k==Keys.Menu||k==Keys.LWin||k==Keys.RWin) return;
            if(k==Keys.Escape) {recording=-1;Note("");return;}
            if(k==Keys.Back || k==Keys.Delete) keys=Keys.None;
            string error=shortcuts.Bind(recording,keys);
            if(error!=null){Note(error,true);return;}
            recording=-1;
            Note(keys==Keys.None?"Shortcut turned off.":"Shortcut saved.");
            ScheduleSave();
        }
        void DisposeDesktop() {
            if(shortcuts!=null) {shortcuts.Dispose();shortcuts=null;}
            if(tray!=null) {tray.Visible=false;tray.Dispose();tray=null;}
            if(trayMenu!=null) {trayMenu.Dispose();trayMenu=null;}
            saveDelay.Dispose();
            DismissIdentification();
            identifyDelay.Dispose();
        }
    }
}
