using System;
using System.Drawing;
using System.Windows.Forms;

namespace Sight {
    internal sealed partial class Studio {
        int VisibleItems {get{return ChildIndex(Count);}}
        int ChildIndex(int id) {
            int index=0;
            for(int i=0;i<id;i++) if(Present(i)) index++;
            return index;
        }
        protected override AccessibleObject CreateAccessibilityInstance() {return new WindowReader(this);}
        sealed class WindowReader : ControlAccessibleObject {
            readonly Studio form;
            readonly ItemReader[] items=new ItemReader[Count];
            internal WindowReader(Studio owner):base(owner) {
                form=owner;
                for(int i=0;i<Count;i++) items[i]=new ItemReader(form,i,this);
            }
            public override int GetChildCount() {return form.VisibleItems;}
            public override AccessibleObject GetChild(int index) {
                if(index<0) return null;
                for(int i=0;i<Count;i++) if(form.Present(i) && index--==0) return items[i];
                return null;
            }
            public override AccessibleObject GetFocused() {
                if(form.prompt.Visible && form.prompt.Focused) return form.prompt.AccessibilityObject;
                if(form.field.Visible && form.field.Focused) return form.field.AccessibilityObject;
                return form.Present(form.focused)?items[form.focused]:null;
            }
            public override AccessibleObject HitTest(int x,int y) {
                int id=form.Hit(form.PointToClient(new Point(x,y)));
                return id<0?base.HitTest(x,y):items[id];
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
                    if(id==ProfilesBtn) return "Profile library and presets. Current profile "+form.settings.Active.Name;
                    if(id>=Bind && id<Bind+3) return "Press to record a new hotkey. Backspace clears it.";
                    if(id==ShortcutsBtn) return "Edit hotkeys and tray preferences.";
                    if(id==DragHudBtn) return "Drag and release on the selected screen, or use arrows and Enter. Escape cancels.";
                    if(id==PositionBtn) return "Adjust the active profile in pixels.";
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
                    if(id==XValue || id==YValue) return AccessibleRole.SpinButton;
                    if(id==MineTab || id==GalleryTab) return AccessibleRole.PageTab;
                    if(id>=Card && id<Card+6 && !form.Gallery && !form.AddTile(id-Card)) return AccessibleRole.RadioButton;
                    if(id==OutlineId || id==AnimateId || id==OverlayBtn || id==TrayOption) return AccessibleRole.CheckButton;
                    if(id>=ShapeId && id<MoreColor || id>=SceneId && id<ResetId) return AccessibleRole.RadioButton;
                    return AccessibleRole.PushButton;
                }
            }
            public override string Value {
                get {
                    if(id==ScreenId) return form.displays.Active==null?"No screen":form.displays.Active.Name;
                    if(Role==AccessibleRole.Slider) return form.settings.Values[id-Slider].ToString();
                    if(id==XValue || id==YValue) return form.Offset(id==YValue).ToString();
                    if(id>=Bind && id<Bind+3) return Shortcuts.Describe(form.settings.Bindings[id-Bind]);
                    if(id==ProfilesBtn) return form.settings.Active.Name;
                    if(id==MoreColor || id==Hex) return "#"+(form.settings.Ink.ToArgb()&0xffffff).ToString("X6");
                    return null;
                }
                set {
                    int n;
                    if(!form.Available(id) || !int.TryParse(value,out n)) return;
                    if(Role==AccessibleRole.Slider) form.Slide(id-Slider,n,true);
                    else if(id==XValue || id==YValue) form.SetOffset(id==YValue,n);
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
