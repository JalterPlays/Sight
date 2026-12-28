using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Sight {
    // A screen number is a label. Windows can change it when displays are
    // connected or moved, so remember the monitor interface when available.
    internal sealed class DisplayTarget {
        internal readonly string Key;
        internal readonly int Number;
        internal readonly Rectangle Bounds;
        internal readonly bool Primary;

        internal DisplayTarget(string key,int number,Rectangle bounds,bool primary) {
            Key=key; Number=number; Bounds=bounds; Primary=primary;
        }
        internal string Name {get{return "Screen "+Number;}}
        internal string Resolution {get{return Bounds.Width+" × "+Bounds.Height;}}
        internal string Position(DisplayTarget primary) {
            if(this==primary) return "Primary";
            if(Bounds.Right<=primary.Bounds.Left) return "Left of primary";
            if(Bounds.Left>=primary.Bounds.Right) return "Right of primary";
            if(Bounds.Bottom<=primary.Bounds.Top) return "Above primary";
            if(Bounds.Top>=primary.Bounds.Bottom) return "Below primary";
            return "Extended";
        }
        internal Rectangle OverlayBounds {
            get {return AtOffset(0,0);}
        }
        internal int Limit(bool vertical) {
            // A smaller temporary screen never throws away the saved position.
            return Settings.Clamp((vertical?Bounds.Height:Bounds.Width)/2-Crosshair.Center,0,Profile.OffsetLimit);
        }
        internal Rectangle AtOffset(int x,int y) {
            return new Rectangle(Bounds.Left+Bounds.Width/2-Crosshair.Center+Settings.Clamp(x,-Limit(false),Limit(false)),
                Bounds.Top+Bounds.Height/2-Crosshair.Center+Settings.Clamp(y,-Limit(true),Limit(true)),Crosshair.Size,Crosshair.Size);
        }

        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct DisplayDevice {
            internal int Size;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] internal string Name;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] internal string Description;
            internal int Flags;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] internal string Id;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] internal string RegistryKey;
        }
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern bool EnumDisplayDevices(string name,int index,ref DisplayDevice device,int flags);

        static string MonitorKey(string name) {
            if(Native.Windows) {
                const int GetDeviceInterfaceName=1, Active=1;
                var device=new DisplayDevice{Size=Marshal.SizeOf(typeof(DisplayDevice))};
                for(int i=0;EnumDisplayDevices(name,i,ref device,GetDeviceInterfaceName);i++) {
                    if((device.Flags&Active)!=0 && !String.IsNullOrWhiteSpace(device.Id)) return device.Id;
                }
            }
            // Virtual and remote screens may only have a GDI device name.
            return name;
        }
        internal static int ScreenNumber(string name,int fallback) {
            const string prefix=@"\\.\DISPLAY";
            int number;
            return name.StartsWith(prefix,StringComparison.OrdinalIgnoreCase) &&
                Int32.TryParse(name.Substring(prefix.Length),out number) && number>0 ? number : fallback;
        }
        internal static DisplayTarget[] Connected() {
            var screens=Screen.AllScreens;
            var result=new DisplayTarget[screens.Length];
            for(int i=0;i<screens.Length;i++) {
                var screen=screens[i];
                var name=screen.DeviceName.TrimEnd('\0');
                result[i]=new DisplayTarget(MonitorKey(name),ScreenNumber(name,i+1),screen.Bounds,screen.Primary);
            }
            Array.Sort(result,(left,right)=>left.Number.CompareTo(right.Number));
            return result;
        }
    }

    internal sealed class DisplaySelection {
        internal readonly DisplayTarget[] Screens;
        internal readonly DisplayTarget Primary, Active;
        internal readonly bool Fallback, Automatic;

        internal DisplaySelection(DisplayTarget[] screens,string preference) {
            Screens=screens;
            Automatic=String.IsNullOrEmpty(preference);
            if(screens.Length==0) return;
            Primary=Array.Find(screens,s=>s.Primary)??screens[0];
            var saved=Automatic?null:Array.Find(screens,s=>String.Equals(
                s.Key,preference,StringComparison.OrdinalIgnoreCase));
            Fallback=!Automatic && saved==null;
            Active=saved??Primary;
        }
    }
}
