using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Sight {
    // A profile owns a separate snapshot for each visited shape. The first
    // visit starts with the previous values, adapted for the shape's limits.
    internal sealed class Look {
        internal Shape Style;
        internal Color Ink=Settings.Palette[0];
        internal bool Outline=true;
        internal int[] Values={10,2,4,2,100};
        internal Look Clone() {
            var copy=(Look)MemberwiseClone();
            copy.Values=(int[])Values.Clone();
            return copy;
        }
        internal int Minimum(int i) {
            if(i==0 && Style==Shape.Ring) return 2;
            if(i==3 && Style==Shape.Dot) return 1;
            return Settings.Min[i];
        }
        internal void Normalize() {
            if(Style==Shape.Dot && Values[3]==0) Values[3]=4;
            if(Style==Shape.Ring && Values[0]<2) Values[0]=8;
            for(int i=0;i<5;i++) Values[i]=Settings.Clamp(Values[i],Minimum(i),Settings.Max[i]);
            if(Values[0]==0 && Values[3]==0) Values[0]=10;
        }
        internal bool Valid() {
            if((int)Style<0 || (int)Style>4 || (Values[0]==0 && Values[3]==0)) return false;
            for(int i=0;i<5;i++) if(Values[i]<Minimum(i) || Values[i]>Settings.Max[i]) return false;
            return true;
        }
        internal void Write(BinaryWriter writer) {
            writer.Write((byte)((int)Style+(Outline?8:0)));
            writer.Write(Ink.R);writer.Write(Ink.G);writer.Write(Ink.B);
            foreach(int value in Values) writer.Write((byte)value);
        }
        internal static Look Read(BinaryReader reader) {
            int flags=reader.ReadByte();
            var look=new Look {Style=(Shape)(flags&7),Outline=(flags&8)!=0,
                Ink=Color.FromArgb(reader.ReadByte(),reader.ReadByte(),reader.ReadByte())};
            for(int i=0;i<5;i++) look.Values[i]=reader.ReadByte();
            if(flags>15 || !look.Valid()) throw new InvalidDataException();
            return look;
        }

        // Fixed format: nine bytes of appearance plus a two-byte typo check.
        // A code contains no path, name, monitor, position, shortcut or command.
        const string Prefix="SIGHT1-";
        internal string Code() {
            using(var stream=new MemoryStream())
            using(var writer=new BinaryWriter(stream))
            using(var sha=SHA256.Create()) {
                Write(writer);
                writer.Write(sha.ComputeHash(stream.ToArray()),0,2);
                return Prefix+Convert.ToBase64String(stream.ToArray()).TrimEnd('=').Replace('+','-').Replace('/','_');
            }
        }
        internal static Look Decode(string input) {
            if(input==null || input.Length>100) return null;
            string text=input.Trim();
            if(text.Length!=Prefix.Length+15 || !text.StartsWith(Prefix,StringComparison.Ordinal)) return null;
            try {
                byte[] data=Convert.FromBase64String(text.Substring(Prefix.Length).Replace('-','+').Replace('_','/')+"=");
                using(var reader=new BinaryReader(new MemoryStream(data))) {
                    var look=Read(reader);
                    return text==look.Code()?look:null;
                }
            } catch(FormatException) {} catch(InvalidDataException) {} catch(EndOfStreamException) {}
            return null;
        }
    }

    internal sealed class Profile {
        internal const int MaxName=24, OffsetLimit=short.MaxValue;
        internal string Name;
        internal int X,Y;
        internal Look Current;
        readonly Look[] shapes=new Look[5];
        internal Profile(string name, Look look) {
            Name=name;
            Reset(look);
        }
        internal void Reset(Look look) {
            Array.Clear(shapes,0,shapes.Length);
            Current=shapes[(int)look.Style]=look;
        }
        internal void Choose(Shape style) {
            if(shapes[(int)style]==null) {
                var look=Current.Clone();
                look.Style=style;
                look.Normalize();
                shapes[(int)style]=look;
            }
            Current=shapes[(int)style];
        }
        internal Profile Duplicate(string name) {
            var p=new Profile(name,Current.Clone()){X=X,Y=Y};
            foreach(var look in shapes)
                if(look!=null && look!=Current) p.shapes[(int)look.Style]=look.Clone();
            return p;
        }
        internal static bool ValidName(string name) {
            if(String.IsNullOrWhiteSpace(name) || name.Length>MaxName || name!=name.Trim()) return false;
            for(int i=0;i<name.Length;i++) {
                var kind=Char.GetUnicodeCategory(name,i);
                if(Char.IsControl(name,i) || kind==System.Globalization.UnicodeCategory.Format ||
                    kind==System.Globalization.UnicodeCategory.LineSeparator ||
                    kind==System.Globalization.UnicodeCategory.ParagraphSeparator ||
                    kind==System.Globalization.UnicodeCategory.Surrogate) return false;
                if(Char.IsSurrogatePair(name,i)) i++;
            }
            return true;
        }
        internal void Write(BinaryWriter w) {
            var name=Encoding.UTF8.GetBytes(Name);
            w.Write((byte)name.Length);w.Write(name);
            w.Write((short)X);w.Write((short)Y);
            w.Write((byte)(int)Current.Style);
            w.Write((byte)Array.FindAll(shapes,l=>l!=null).Length);
            foreach(var look in shapes) if(look!=null) look.Write(w);
        }
        internal static Profile Read(BinaryReader r) {
            int length=r.ReadByte();
            if(length>MaxName*4) throw new InvalidDataException();
            string name=new UTF8Encoding(false,true).GetString(r.ReadBytes(length));
            int x=r.ReadInt16(),y=r.ReadInt16(),active=r.ReadByte(),count=r.ReadByte();
            if(!ValidName(name) || Math.Abs(x)>OffsetLimit || Math.Abs(y)>OffsetLimit ||
                active>=5 || count<1 || count>5) throw new InvalidDataException();
            var p=new Profile(name,Look.Read(r)){X=x,Y=y};
            for(int i=1;i<count;i++) {
                var look=Look.Read(r);
                if(p.shapes[(int)look.Style]!=null) throw new InvalidDataException();
                p.shapes[(int)look.Style]=look;
            }
            p.Current=p.shapes[active];
            if(p.Current==null) throw new InvalidDataException();
            return p;
        }
    }

    internal sealed class Library {
        internal const int Limit=32;
        internal readonly List<Profile> Items=new List<Profile>();
        internal int Selected;
        internal Profile Active {get{return Items[Selected];}}
        internal bool Full {get{return Items.Count>=Limit;}}
        internal Library():this(new Look()) {}
        internal Library(Look first) {
            Items.Add(new Profile("My crosshair",first));
            Items.Add(Presets.Create(0));
            Items.Add(Presets.Create(1));
        }
        internal bool CanName(string name,Profile except=null) {
            return Profile.ValidName(name) && !Items.Exists(p=>p!=except &&
                String.Equals(p.Name,name,StringComparison.OrdinalIgnoreCase));
        }
        static string Shorten(string name,int max) {
            if(name.Length<=max) return name;
            return name.Substring(0,Char.IsHighSurrogate(name[max-1])?max-1:max).TrimEnd();
        }
        internal string Unique(string name) {
            string value=Shorten(name,Profile.MaxName);
            if(!Profile.ValidName(value)) value="Profile";
            for(int n=2;!CanName(value);n++) {
                string suffix=" "+n;
                value=Shorten(name,Profile.MaxName-suffix.Length)+suffix;
            }
            return value;
        }
        internal bool Add(Profile item) {
            if(Full || !CanName(item.Name)) return false;
            Selected=Items.Count;
            Items.Add(item);
            return true;
        }
        internal void Cycle(int step) {Selected=(Selected+step+Items.Count)%Items.Count;}
        internal void RemoveActive() {
            if(Items.Count<=1) return;
            Items.RemoveAt(Selected);
            Selected=Math.Min(Selected,Items.Count-1);
        }
        internal byte[] Pack() {
            using(var stream=new MemoryStream())
            using(var w=new BinaryWriter(stream)) {
                w.Write((byte)1);w.Write((byte)Items.Count);w.Write((byte)Selected);
                foreach(var p in Items) p.Write(w);
                return stream.ToArray();
            }
        }
        internal static Library Unpack(byte[] bytes) {
            if(bytes==null || bytes.Length>8192) return null;
            try {
                using(var r=new BinaryReader(new MemoryStream(bytes))) {
                    if(r.ReadByte()!=1) return null;
                    int count=r.ReadByte(),index=r.ReadByte();
                    if(count>Limit || index>=count) return null;
                    var library=new Library();
                    library.Items.Clear();
                    for(int n=0;n<count;n++) if(!library.Add(Profile.Read(r))) return null;
                    if(r.BaseStream.Position!=bytes.Length) return null;
                    library.Selected=index;
                    return library;
                }
            } catch(EndOfStreamException) {} catch(InvalidDataException) {} catch(DecoderFallbackException) {}
            return null;
        }
    }

    internal static class Presets {
        static Profile Make(string name,Shape style,int color,int length,int width,int gap,int dot,bool outline=true) {
            return new Profile(name,new Look{Style=style,Ink=Art.Rgb(color),Outline=outline,
                Values=new[]{length,width,gap,dot,100}});
        }
        static readonly Profile[] collection={
            Make("Ice dot",Shape.Dot,0x5ceaff,7,1,3,4),
            Make("Orbit",Shape.Ring,0xff8059,9,2,3,2),
            Make("Pinpoint",Shape.Cross,0xffffff,5,1,2,0),
            Make("Split",Shape.Tee,0xffda52,10,2,4,0),
            Make("Violet X",Shape.Diagonal,0xc6a2ff,12,2,5,2),
            Make("Mint",Shape.Cross,0x55ffbc,8,2,3,0,false),
            Make("Halo",Shape.Ring,0xff73b9,6,1,4,0),
            Make("Flare",Shape.Dot,0xff553e,6,1,2,6,false),
            Make("Compass",Shape.Diagonal,0x60deff,7,1,3,0),
            Make("Trident",Shape.Tee,0x93ff52,7,2,3,2),
            Make("Eclipse",Shape.Ring,0xffffff,12,1,4,3),
            Make("Solar",Shape.Cross,0xffcf48,12,3,5,2)
        };
        internal static int Count {get{return collection.Length;}}
        internal static Profile Create(int index) {var p=collection[index];return p.Duplicate(p.Name);}
    }
}
