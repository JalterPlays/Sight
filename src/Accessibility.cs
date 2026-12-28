using System;
using System.Drawing;
using System.Windows.Forms;

namespace Sight {
    internal sealed partial class Studio {
        protected override AccessibleObject CreateAccessibilityInstance() {return new WindowReader(this);}
        sealed class WindowReader : ControlAccessibleObject {
            readonly Studio form;
            readonly ItemReader[] items=new ItemReader[Count];
            internal WindowReader(Studio owner):base(owner) {
                form=owner;
                for(int i=0;i<Count;i++) items[i]=new ItemReader(form,i,this);
            }
            public override int GetChildCount() {return form.VisibleItems;}
            public override AccessibleObject GetChild(int index) {return index<0 || index>=form.VisibleItems?null:items[index];}
            public override AccessibleObject GetFocused() {return GetChild(form.focused);}
            public override AccessibleObject HitTest(int x,int y) {
                return GetChild(form.Hit(form.PointToClient(new Point(x,y))))??base.HitTest(x,y);
            }
        }
        sealed class ItemReader : AccessibleObject {
            readonly Studio form;
            readonly int id;
            readonly AccessibleObject parent;
            internal ItemReader(Studio studio,int index,AccessibleObject window) {form=studio;id=index;parent=window;}
            public override AccessibleObject Parent {get{return parent;}}
            public override string Name {get{return form.ItemLabel(id);}}
            public override string Description {
                get {
                    if(id==ScreenId) return form.ScreenDescription;
                    if(id==ViewUpdate && form.update!=null)
                        return form.updateTitle+". "+form.updateDetail+" "+form.updateHint;
                    return null;
                }
            }
            public override Rectangle Bounds {
                get {
                    var b=form.regions[id];
                    float s=form.scale;
                    return form.RectangleToScreen(Rectangle.Round(new RectangleF(b.X*s,b.Y*s,b.Width*s,b.Height*s)));
                }
            }
            public override AccessibleRole Role {
                get {
                    if(id==ScreenId) return AccessibleRole.ButtonDropDown;
                    if(id>=Slider && id<Slider+5) return AccessibleRole.Slider;
                    if(id==OutlineId || id==AnimateId || id==OverlayBtn) return AccessibleRole.CheckButton;
                    if(id>=ShapeId && id<MoreColor || id>=SceneId && id<ResetId) return AccessibleRole.RadioButton;
                    return AccessibleRole.PushButton;
                }
            }
            public override string Value {
                get {
                    if(id==ScreenId) return form.displays.Active==null?"No screen":form.displays.Active.Name;
                    if(Role==AccessibleRole.Slider) return form.settings.Values[id-Slider].ToString();
                    if(id==MoreColor || id==Hex) return "#"+(form.settings.Ink.ToArgb()&0xffffff).ToString("X6");
                    return null;
                }
                set {
                    int n;
                    if(Role==AccessibleRole.Slider && int.TryParse(value,out n)) form.Slide(id-Slider,n,true);
                }
            }
            public override string DefaultAction {get{return Role==AccessibleRole.Slider?"Adjust":"Press";}}
            public override void DoDefaultAction() {if(Role==AccessibleRole.Slider)Select(AccessibleSelection.TakeFocus);else form.ActivateItem(id);}
            public override void Select(AccessibleSelection flags) {
                if(!form.Available(id)) return;
                form.focused=id;form.keyFocus=true;form.Invalidate();
            }
            public override AccessibleStates State {
                get {
                    var state=form.Available(id)?AccessibleStates.Focusable:AccessibleStates.Unavailable;
                    if(id==ScreenId) state|=form.ScreenMenuOpen?AccessibleStates.Expanded:AccessibleStates.Collapsed;
                    if(form.focused==id) state|=AccessibleStates.Focused;
                    if(form.Selected(id)) state|=AccessibleStates.Checked;
                    return state;
                }
            }
        }
    }
}
