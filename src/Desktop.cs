using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Sight {
    internal static class Native {
        internal static readonly bool Windows=Environment.OSVersion.Platform==PlatformID.Win32NT;
        [DllImport("user32.dll")] internal static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint key);
        [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr h,int id);
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll")] internal static extern bool SystemParametersInfo(uint action,uint param,out int value,uint flags);
        [DllImport("user32.dll")] internal static extern bool SetWindowDisplayAffinity(IntPtr h,uint mode);
        [DllImport("user32.dll")] internal static extern bool GetWindowDisplayAffinity(IntPtr h,out uint mode);
        [DllImport("dwmapi.dll")] internal static extern int DwmSetWindowAttribute(IntPtr h,int attribute,ref int value,int size);
        const uint ExcludeFromCapture=0x11;
        internal static bool ExclusionConfirmed(IntPtr handle) {
            uint mode;
            return GetWindowDisplayAffinity(handle,out mode) && mode==ExcludeFromCapture;
        }
        internal static bool Exclude(IntPtr handle) {
            return SetWindowDisplayAffinity(handle,ExcludeFromCapture) && ExclusionConfirmed(handle);
        }
        internal static void InitializeDpi() {
            // Use physical pixels on every display, including mixed-DPI desktops.
            try {
                var perMonitorV2=new IntPtr(-4);
                if(SetProcessDpiAwarenessContext(perMonitorV2)) return;
            } catch(EntryPointNotFoundException) {}
            SetProcessDPIAware();
        }
        internal static bool MotionAllowed() {
            int allowed;
            return !Windows || !SystemParametersInfo(0x1042,0,out allowed,0) || allowed!=0;
        }
        internal static bool Supported() {
            if(!Windows) return false;
            try {
                int build;
                return int.TryParse(Convert.ToString(Registry.GetValue(
                    @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion","CurrentBuildNumber","")),out build)
                    && build>=19041;
            } catch(System.IO.IOException) {} catch(UnauthorizedAccessException) {} catch(System.Security.SecurityException) {}
            return false;
        }
    }

    internal sealed class Overlay : Form {
        readonly bool supported=Native.Supported();
        Bitmap mark;
        internal bool Protected {get; private set;}
        protected override bool ShowWithoutActivation {get{return true;}}
        protected override CreateParams CreateParams {
            get {
                var p=base.CreateParams;
                // No activation, layered, tool window, pointer events pass through.
                p.ExStyle |= 0x080800A0;
                return p;
            }
        }
        internal Overlay() {
            AutoScaleMode=AutoScaleMode.None;
            FormBorderStyle=FormBorderStyle.None;
            StartPosition=FormStartPosition.Manual;
            ShowInTaskbar=false;
            TopMost=true;
            ClientSize=new Size(Crosshair.Size,Crosshair.Size);
            BackColor=TransparencyKey=Color.FromArgb(1,2,3);
            DoubleBuffered=true;
        }
        protected override void OnHandleDestroyed(EventArgs e) {
            Protected=false; base.OnHandleDestroyed(e);
        }
        bool Confirmed() {
            return IsHandleCreated && Native.ExclusionConfirmed(Handle);
        }
        internal void RefreshMark(Bitmap image,Settings settings,Rectangle target,bool enabled,bool overEditor) {
            mark=image;
            if(!enabled || !supported || target.IsEmpty) { Hide(); Protected=false; return; }
            if(Bounds!=target) Bounds=target;
            var key=Color.FromArgb(1,2,3);
            if(settings.Ink.ToArgb()==key.ToArgb()) key=Color.FromArgb(2,3,4);
            if(key!=TransparencyKey) {
                Hide(); BackColor=TransparencyKey=key;
            }
            if(Math.Abs(Opacity-settings.Values[4]*.01)>.0001) Opacity=settings.Values[4]*.01;
            if(!Protected || !Confirmed()) {
                Hide();
                Protected=Native.Exclude(Handle);
            }
            if(!Protected || overEditor) { Hide(); return; }
            if(!Visible) Show();
            if(!Confirmed()) { Protected=false; Hide(); return; }
            Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e) {
            if(mark!=null && Protected && Confirmed()) e.Graphics.DrawImageUnscaled(mark,0,0);
        }
    }

    internal static class Program {
        [STAThread] static void Main(string[] args){
            if(Native.Windows) Native.InitializeDpi();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if(args.Length>0 && args[0]=="--sight-apply"){Installer.RunWorker(args);return;}
            using(var studio = new Studio(Settings.Load())) {
                studio.Shown+=(s,e)=>studio.BeginInvoke(new Action(()=>studio.OnLaunch(args)));
                Application.Run(studio);
            }
        }
    }
}
