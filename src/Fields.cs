using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace Sight {
    internal sealed partial class Studio {
        readonly TextBox field=new TextBox { Visible=false,BorderStyle=BorderStyle.None,
            TextAlign=HorizontalAlignment.Center,TabStop=false,BackColor=Art.Panel,ForeColor=Art.White };
        int editingId=-1;
        bool validInput=true;
        void SetUpField() {
            Controls.Add(field);
            field.Font=new Font(Native.Windows?"Segoe UI":"Open Sans",14*scale,FontStyle.Regular,GraphicsUnit.Pixel);
            field.LostFocus+=(s,e)=>EndInput(true);
            field.TextChanged+=(s,e)=>{
                int v;
                validInput=ParseInput(out v);
                Invalidate();
            };
        }
        void StartInput(int id) {
            if(!Available(id)) return;
            editingId=id;
            keyFocus=false;
            bool hex=id==Hex;
            bool position=id==XValue || id==YValue;
            field.AccessibleName=ItemLabel(id);
            field.MaxLength=hex?7:position?6:3;
            field.CharacterCasing=CharacterCasing.Upper;
            int y=hex?215:position?id==XValue?329:388:279+(id-Slider)*44;
            field.Width=(int)Math.Round((hex?82:position?112:54)*scale);
            field.Location=new Point((int)Math.Round((hex?831:position?742:856)*scale),(int)Math.Round(y*scale-field.Height*.5));
            field.Text=position?Offset(id==YValue).ToString(CultureInfo.InvariantCulture):hex?"#"+(settings.Ink.ToArgb()&0xffffff).ToString("X6"):settings.Values[id-Slider].ToString();
            validInput=true;
            field.Show();field.Focus();field.SelectAll();hint.Hide(this);Invalidate();
        }
        bool ParseInput(out int value) {
            string text=field.Text.Trim();
            value=0;
            if(editingId==XValue || editingId==YValue)
                return int.TryParse(text,NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out value);
            if(editingId==Hex){
                if(text.StartsWith("#")) text=text.Substring(1);
                return text.Length==6 && int.TryParse(text,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out value);
            }
            return int.TryParse(text,NumberStyles.None,CultureInfo.InvariantCulture,out value);
        }
        void EndInput(bool commit) {
            int id=editingId;
            if(id<0 || closing) return;
            int v;
            bool valid=ParseInput(out v);
            editingId=-1;
            field.Hide();
            ActiveControl=null;
            if(commit && valid) {
                if(id==Hex) {
                    settings.Ink=Art.Rgb(v);
                    UpdateMark(true,true);
                } else if(id==XValue || id==YValue) SetOffset(id==YValue,v);
                else Slide(id-Slider,v,true);
            }
            Invalidate();
        }
        bool InputKey(Keys key) {
            if(key==Keys.Escape){EndInput(false);return true;}
            if(key==Keys.Enter){
                if(validInput) EndInput(true);
                else field.SelectAll();
                return true;
            }
            if(key==Keys.Tab) EndInput(true);
            return false;
        }
    }
}
