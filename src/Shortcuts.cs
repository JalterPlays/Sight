using System;
using System.Windows.Forms;

namespace Sight {
    // Register only the selected combinations. There is no keyboard hook.
    internal sealed class Shortcuts : IDisposable {
        internal static readonly string[] Labels={"Toggle overlay","Next profile","Previous profile"};
        internal static Keys[] Defaults() {
            const Keys mod=Keys.Control|Keys.Alt;
            return new[]{mod|Keys.X,mod|Keys.C,mod|Keys.Z};
        }
        internal static bool Valid(Keys keys) {
            if(keys==Keys.None) return true;
            if((keys&~(Keys.KeyCode|Keys.Control|Keys.Shift|Keys.Alt))!=0 ||
                (keys&(Keys.Control|Keys.Alt))==0) return false;
            var k=keys&Keys.KeyCode;
            if(keys==(Keys.Control|Keys.P) || k==Keys.F12 || ((keys&Keys.Alt)!=0 && k==Keys.F4)) return false;
            return (k>=Keys.A && k<=Keys.Z) || (k>=Keys.D0 && k<=Keys.D9) ||
                (k>=Keys.F1 && k<=Keys.F11) || (k>=Keys.Left && k<=Keys.Down) ||
                k==Keys.PageDown || k==Keys.PageUp || k==Keys.Home || k==Keys.End;
        }
        internal static bool ValidSet(Keys[] keys) {
            if(keys==null || keys.Length!=3) return false;
            for(int i=0;i<keys.Length;i++) {
                if(!Valid(keys[i])) return false;
                if(keys[i]!=Keys.None && Array.IndexOf(keys,keys[i])!=i) return false;
            }
            return true;
        }
        internal static string Describe(Keys keys) {
            if(keys==Keys.None) return "Off";
            var k=keys&Keys.KeyCode;
            string label=k>=Keys.D0 && k<=Keys.D9?((int)k-(int)Keys.D0).ToString():
                k==Keys.PageDown?"PgDn":k==Keys.PageUp?"PgUp":k.ToString();
            return ((keys&Keys.Control)!=0?"Ctrl + ":"")+((keys&Keys.Alt)!=0?"Alt + ":"")+
                ((keys&Keys.Shift)!=0?"Shift + ":"")+label;
        }
        internal static uint Modifiers(Keys keys) {
            return 0x4000u | ((keys&Keys.Alt)!=0?1u:0u) | ((keys&Keys.Control)!=0?2u:0u) |
                ((keys&Keys.Shift)!=0?4u:0u);
        }

        readonly Func<int,Keys,bool> register;
        readonly Action<int> unregister;
        readonly int[] ids=new int[3];
        readonly Keys[] keys;
        internal Shortcuts(Keys[] values,Func<int,Keys,bool> register,Action<int> unregister) {
            keys=values;
            this.register=register;
            this.unregister=unregister;
            for(int i=0;i<3;i++) if(keys[i]!=Keys.None && register(i+1,keys[i])) ids[i]=i+1;
        }
        internal bool Conflict(int i) {return keys[i]!=Keys.None && ids[i]==0;}
        internal int Index(int id) {return id>0?Array.IndexOf(ids,id):-1;}
        internal string Bind(int index,Keys value) {
            if(!Valid(value)) return "Use Ctrl or Alt with a letter, number or function key.";
            int other=Array.IndexOf(keys,value);
            if(value!=Keys.None && other>=0 && other!=index) return "Already used by "+Labels[other].ToLowerInvariant()+".";
            if(keys[index]==value && !Conflict(index)) return null;
            // Claim a spare ID before releasing the old one. Failed edits leave
            // the previous combination registered.
            int id=ids[index]==index+1?index+4:index+1;
            if(value!=Keys.None && !register(id,value)) return "Shortcut in use. Choose another combination.";
            if(ids[index]!=0) unregister(ids[index]);
            ids[index]=value==Keys.None?0:id;
            keys[index]=value;
            return null;
        }
        internal void Reset() {
            Dispose();
            var defaults=Defaults();
            for(int i=0;i<keys.Length;i++) {
                keys[i]=defaults[i];
                if(register(i+1,keys[i])) ids[i]=i+1;
            }
        }
        public void Dispose() {
            for(int i=0;i<ids.Length;i++) {
                if(ids[i]!=0) unregister(ids[i]);
                ids[i]=0;
            }
        }
    }
}
