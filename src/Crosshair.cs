using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using System.Windows.Forms;

namespace Sight {
    internal enum Shape { Cross, Dot, Ring, Tee, Diagonal }

    internal class Settings {
        internal static readonly string[] Names = { "Arm length", "Thickness", "Gap", "Center dot", "Opacity" };
        internal static readonly int[] Max = {36,12,18,16,100};
        internal static readonly int[] Min = {0,1,0,0,10};
        internal static readonly Color[] Palette = {
            Color.FromArgb(0,255,127), Color.FromArgb(61,222,255), Color.FromArgb(169,134,255),
            Color.FromArgb(255,97,160), Color.FromArgb(255,102,80), Color.FromArgb(255,215,74), Color.White
        };
        const string Key = @"Software\SightCrosshair";
        readonly string storage;
        internal Settings(string key=Key) {storage=key;}
        internal Library Profiles=new Library();
        internal Profile Active {get{return Profiles.Active;}}
        internal Look Design {get{return Active.Current;}}
        internal int[] Values {get{return Design.Values;}}
        internal Shape Style {get{return Design.Style;}}
        internal Color Ink {get{return Design.Ink;}set{Design.Ink=value;}}
        internal bool Outline {get{return Design.Outline;}set{Design.Outline=value;}}
        internal bool Animate=true, OverlayOn=true, MinimizeToTray;
        internal Keys[] Bindings=Shortcuts.Defaults();
        internal int Scene,Zoom=1;
        internal string ScreenKey=""; // Empty follows the Windows primary display.

        internal static int Clamp(int n, int low, int high) { return Math.Max(low,Math.Min(n,high)); }
        internal int Minimum(int i) {return Design.Minimum(i);}
        internal bool Enabled(int i) {
            if(Style==Shape.Dot) return i>=3;
            return Style!=Shape.Ring || i!=2;
        }
        internal string Label(int i) {
            if(Style==Shape.Ring && i==0) return "Radius";
            if(Style==Shape.Dot && i==3) return "Diameter";
            return Names[i];
        }
        internal void Set(int i, int n) {
            Values[i]=Clamp(n,Minimum(i),Max[i]);
            // At least one element must remain visible, even for settings from v1.
            if(Values[0]==0 && Values[3]==0) Values[i==3?0:3]=1;
        }
        internal void Choose(Shape style) {Active.Choose(style);}
        internal void Reset() {Active.Reset(new Look());}
        static int Read(RegistryKey key,string name,int fallback) {
            object v=key.GetValue(name);
            return v is int ? (int)v : fallback;
        }
        internal static Settings Load(string keyPath=Key) {
            var s=new Settings(keyPath);
            try {
                using(var key=Registry.CurrentUser.OpenSubKey(keyPath)) {
                    if(key==null) return s;
                    var library=Library.Unpack(key.GetValue("ProfilesV1") as byte[]);
                    if(library==null) {
                        var look=new Look();
                        for(int i=0;i<5;i++) look.Values[i]=Read(key,Names[i],look.Values[i]);
                        look.Style=(Shape)Clamp(Read(key,"Style",0),0,4);
                        look.Ink=Art.Rgb(Read(key,"Color",look.Ink.ToArgb()));
                        look.Outline=Read(key,"Outline",1)!=0;
                        look.Normalize();
                        library=new Library(look);
                    }
                    s.Profiles=library;
                    s.OverlayOn=Read(key,"OverlayOn",1)!=0;
                    s.MinimizeToTray=Read(key,"MinimizeToTray",0)!=0;
                    var bindings=Shortcuts.Defaults();
                    for(int i=0;i<bindings.Length;i++) bindings[i]=(Keys)Read(key,"Shortcut"+i,(int)bindings[i]);
                    if(Shortcuts.ValidSet(bindings)) s.Bindings=bindings;
                    s.Animate=Read(key,"Animate",1)!=0;
                    s.Scene=Clamp(Read(key,"Scene",0),0,2);
                    s.Zoom=Clamp(Read(key,"Zoom",1),0,2);
                    s.ScreenKey=key.GetValue("OverlayScreen",null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string ?? "";
                }
            } catch(System.IO.IOException) {} catch(UnauthorizedAccessException) {} catch(System.Security.SecurityException) {}
            return s;
        }
        internal bool Save() {
            try {
                using(var key=Registry.CurrentUser.CreateSubKey(storage)) {
                    if(key==null) return false;
                    key.SetValue("ProfilesV1",Profiles.Pack(),RegistryValueKind.Binary);
                    key.SetValue("OverlayOn",OverlayOn?1:0);
                    key.SetValue("MinimizeToTray",MinimizeToTray?1:0);
                    for(int i=0;i<Bindings.Length;i++) key.SetValue("Shortcut"+i,(int)Bindings[i]);
                    // Preserve the visible design for a rollback to an earlier build.
                    for(int i=0;i<5;i++) key.SetValue(Names[i],Values[i]);
                    key.SetValue("Style",(int)Style);
                    key.SetValue("Color",Ink.ToArgb());
                    key.SetValue("Outline",Outline?1:0);
                    key.SetValue("Animate",Animate?1:0);
                    key.SetValue("Scene",Scene);
                    key.SetValue("Zoom",Zoom);
                    key.SetValue("OverlayScreen",ScreenKey);
                    return true;
                }
            } catch(System.IO.IOException) {} catch(UnauthorizedAccessException) {} catch(System.Security.SecurityException) {}
            return false;
        }
    }

    // Both surfaces use the same pixel mask. Compositing once avoids darker seams
    // where a translucent dot, outline and arms overlap.
    internal static class Crosshair {
        internal const int Size=128, Center=64;
        static bool Inside(Look s, int x, int y) {
            int[] v=s.Values;
            int length=v[0], width=v[1], gap=v[2], dot=v[3];
            double dx=x+((dot&1)==0 ? .5 : 0), dy=y+((dot&1)==0 ? .5 : 0);
            if(dot>0 && dx*dx+dy*dy<=dot*dot*.25) return true;
            if(s.Style==Shape.Dot) return false;
            if(s.Style==Shape.Ring) {
                double distance=(x+.5)*(x+.5)+(y+.5)*(y+.5);
                int inner=Math.Max(0,length-width);
                return distance<=length*length && distance>=inner*inner;
            }
            if(s.Style==Shape.Diagonal) {
                if(length==0) return false;
                // Snap both endpoints to the diagonal lattice. A 1 px arm can
                // otherwise fall entirely between samples at certain gaps.
                double u=Math.Abs(x+y+1)*.5, w=Math.Abs(x-y)*.5;
                const double cos45=.7071067811865476;
                double from=Math.Round(gap*cos45);
                double to=Math.Max(from+1,Math.Round((gap+length)*cos45));
                return (u>=from && u<to && w<=width*.5*cos45)
                    || (w>=from && w<to && u<=width*.5*cos45);
            }
            int ax=x<0?-x-1:x, ay=y<0?-y-1:y;
            return (ax>=gap && ax<gap+length && y>=-width/2 && y<width-width/2)
                || (ay>=gap && ay<gap+length && x>=-width/2 && x<width-width/2
                    && (s.Style!=Shape.Tee || y>=0));
        }
        internal static Bitmap Render(Settings s,bool preview=false) {return Render(s.Design,preview);}
        internal static Bitmap Render(Look s,bool preview=false) {
            int[] pixels=new int[Size*Size];
            int alpha=preview?(int)Math.Round(s.Values[4]*2.55):255;
            int ink=Color.FromArgb(alpha,s.Ink).ToArgb(), black=Color.FromArgb(alpha,Color.Black).ToArgb();
            for(int y=1;y<Size-1;y++) for(int x=1;x<Size-1;x++) {
                if(!Inside(s,x-Center,y-Center)) continue;
                int k=y*Size+x;
                if(s.Outline) for(int v=-1;v<=1;v++) for(int u=-1;u<=1;u++) {
                    int n=k+u+v*Size;
                    if(pixels[n]==0) pixels[n]=black;
                }
                pixels[k]=ink;
            }
            var map=new Bitmap(Size,Size,PixelFormat.Format32bppArgb);
            var data=map.LockBits(new Rectangle(0,0,Size,Size),ImageLockMode.WriteOnly,map.PixelFormat);
            try { Marshal.Copy(pixels,0,data.Scan0,pixels.Length); } finally { map.UnlockBits(data); }
            return map;
        }
    }
}
