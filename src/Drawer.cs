using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Sight {
    internal sealed partial class Studio {
        enum PanelKind {Closed,Profiles,Presets,Position,Shortcuts,Create,Rename,Duplicate,Import,Copy,Remove}
        PanelKind panel,paintPanel;
        readonly Tween reveal=new Tween(),trayAnim=new Tween();
        readonly TextBox prompt=new TextBox{BorderStyle=BorderStyle.None,Visible=false,TabStop=false,
            BackColor=Art.Panel,ForeColor=Art.White};
        bool PromptOpen {get{return panel>=PanelKind.Create;}}
        bool ShowingLibrary {get{return panel==PanelKind.Profiles || panel==PanelKind.Presets;}}
        bool Gallery {get{return panel==PanelKind.Presets;}}
        int page;
        int PageSize {get{return Gallery?6:4;}}
        int Total {get{return Gallery?Presets.Count:settings.Profiles.Items.Count;}}
        int PageCount {get{return (Total+PageSize-1)/PageSize;}}
        string note="";
        bool problem;
        readonly Bitmap[] thumbs=new Bitmap[6];
        readonly Profile[] cards=new Profile[6];
        Bitmap sample;
        Look imported;
        int CardIndex(int i) {return page*PageSize+i;}
        bool AddTile(int i) {return !Gallery && CardIndex(i)==Total && Total<Library.Limit;}
        bool Full {get{return settings.Profiles.Full;}}
        void DrawerLayout() {
            Add(ProfilesBtn,44,104,271,36,"Profiles");
            Add(PositionBtn,431,592,138,36,"Position");
            Add(ShortcutsBtn,581,592,190,36,"Hotkeys");
            Add(TrayBtn,783,592,133,36,"Minimize to tray");
            Add(DrawerX,875,94,39,36,"Close panel");
            Add(MineTab,498,95,150,34,"My profiles");
            Add(GalleryTab,650,95,146,34,"Presets");
            Add(CreateBtn,824,94,39,36,"New profile");
            for(int i=0;i<6;i++) Add(Card+i,498+(i%2)*212,147+(i/2)*114,202,104,"Profile");
            Add(PrevPage,806,378,31,31,"Previous page");
            Add(NextPage,883,378,31,31,"Next page");
            Add(RenameBtn,498,424,126,38,"Rename");
            Add(DuplicateBtn,634,424,146,38,"Duplicate");
            Add(RemoveBtn,790,424,124,38,"Delete");
            Add(CopyBtn,498,476,202,43,"Copy code");
            Add(ImportBtn,710,476,204,43,"Import code");
            Add(PromptCancel,502,485,152,43,"Cancel");
            Add(PromptAccept,665,485,245,43,"Save");
            for(int i=0;i<2;i++) {
                int y=309+59*i;
                Add(XMinus+3*i,685,y,39,40,i==0?"Move left":"Move up");
                Add(XValue+3*i,735,y,126,40,i==0?"Horizontal offset":"Vertical offset");
                Add(XPlus+3*i,872,y,39,40,i==0?"Move right":"Move down");
            }
            for(int i=0;i<3;i++) Add(Bind+i,685,158+65*i,225,44,Shortcuts.Labels[i]+" shortcut");
            Add(DragHudBtn,708,94,151,36,"Drag HUD");
            Add(TrayOption,502,358,407,43,"Minimize to tray with the minimize button");
            Add(DefaultBtn,502,486,222,42,"Reset to center");
            Add(DoneBtn,736,486,174,42,"Done");

            Controls.Add(prompt);
            prompt.Font=new Font(Native.Windows?"Segoe UI":"Open Sans",15*scale,FontStyle.Regular,GraphicsUnit.Pixel);
            prompt.SetBounds((int)Math.Round(518*scale),(int)Math.Round(327*scale-prompt.Height/2.0),
                (int)Math.Round(376*scale),prompt.Height);
            prompt.TextChanged+=(s,e)=>{if(PromptOpen) ValidatePrompt();};
        }

        bool DrawerVisible(int id) {
            if(id==DragHudBtn) return panel==PanelKind.Position;
            if(id==DrawerX) return panel!=PanelKind.Closed;
            if(id==MineTab || id==GalleryTab || id==CreateBtn) return ShowingLibrary;
            if(id>=Card && id<Card+6) {
                int i=id-Card;
                return ShowingLibrary && i<PageSize && (CardIndex(i)<Total || AddTile(i));
            }
            if(id==PrevPage || id==NextPage) return ShowingLibrary && PageCount>1;
            if(id>=RenameBtn && id<=ImportBtn) return panel==PanelKind.Profiles;
            if(id==PromptCancel) return PromptOpen && panel!=PanelKind.Copy;
            if(id==PromptAccept) return PromptOpen;
            if(id>=XMinus && id<=YPlus) return panel==PanelKind.Position;
            if(id>=Bind && id<=TrayOption) return panel==PanelKind.Shortcuts;
            return panel==PanelKind.Position || panel==PanelKind.Shortcuts;
        }
        bool DrawerAvailable(int id) {
            if(id==PrevPage) return page>0;
            if(id==NextPage) return page+1<PageCount;
            if(id==RemoveBtn) return Total>1;
            if(Full && (id==CreateBtn || id==DuplicateBtn || id==ImportBtn ||
                (Gallery && id>=Card && id<Card+6))) return false;
            if(id==PromptAccept) return !problem || panel==PanelKind.Copy;
            if(id==DragHudBtn) return CanPlaceHud;
            if(id==TrayOption) return Native.Windows;
            if(id==XMinus || id==YMinus) return Offset(id==YMinus)>-OffsetLimit(id==YMinus);
            if(id==XPlus || id==YPlus) return Offset(id==YPlus)<OffsetLimit(id==YPlus);
            return true;
        }
        void Note(string message,bool error=false) {
            note=message;problem=error;Invalidate();
        }
        void DisposeCards() {
            for(int i=0;i<6;i++) {
                if(thumbs[i]!=null) thumbs[i].Dispose();
                thumbs[i]=null;cards[i]=null;
            }
            if(sample!=null) {sample.Dispose();sample=null;}
        }
        void RefreshCards() {
            DisposeCards();
            page=Settings.Clamp(page,0,PageCount-1);
            for(int i=0;i<PageSize;i++) {
                int index=CardIndex(i);
                names[Card+i]="New profile";
                if(index>=Total) continue;
                cards[i]=Gallery?Presets.Create(index):settings.Profiles.Items[index];
                thumbs[i]=Crosshair.Render(cards[i].Current,true);
                names[Card+i]=(Gallery?"Add preset ":"Select profile ")+cards[i].Name;
            }
            regions[PrevPage].Y=regions[NextPage].Y=Gallery?498:378;
            Note(Full?"Profile limit reached. Delete one to add more.":"",Full);
            AccessibilityNotifyClients(AccessibleEvents.Reorder,-1);
        }
        void SelectProfile(int index) {
            if(index<0 || index>=settings.Profiles.Items.Count || PromptOpen) return;
            EndInput(true);
            settings.Profiles.Selected=index;
            ProfileChanged();
        }
        void ProfileChanged() {
            if(panel==PanelKind.Profiles) {page=settings.Profiles.Selected/PageSize;RefreshCards();}
            UpdateMark(true,true);
            AccessibilityNotifyClients(AccessibleEvents.ValueChange,ChildIndex(ProfilesBtn));
        }
        int Opener {
            get { return panel==PanelKind.Position?PositionBtn:panel==PanelKind.Shortcuts?ShortcutsBtn:ProfilesBtn; }
        }
        void SetPanel(PanelKind next) {
            EndInput(true);
            recording=-1;
            int returnTo=Opener;
            bool opening=panel==PanelKind.Closed && next!=PanelKind.Closed;
            if(next==PanelKind.Closed && panel==next) return;
            prompt.Hide();ActiveControl=null;
            Note("");
            if(next!=PanelKind.Closed) {
                CloseUpdatePanel();
                paintPanel=next;
            }
            panel=next;
            int first=DrawerX;
            if(ShowingLibrary) {
                page=Gallery?0:settings.Profiles.Selected/PageSize;
                RefreshCards();
                first=Gallery?Card:Card+settings.Profiles.Selected%PageSize;
            } else if(PromptOpen) {
                StartPrompt();
                first=panel==PanelKind.Remove?PromptCancel:PromptAccept;
            } else if(panel==PanelKind.Position || panel==PanelKind.Shortcuts) {
                names[DefaultBtn]=panel==PanelKind.Position?"Reset to center":"Reset hotkeys";
                first=panel==PanelKind.Position?XValue:Bind;
            } else first=returnTo;
            if(opening || next==PanelKind.Closed)
                reveal.To(next==PanelKind.Closed?0:1,clock(),Motion?225:0);
            else reveal.Snap(1);
            focused=first;
            HoverItem(-1);
            AccessibilityNotifyClients(AccessibleEvents.Reorder,-1);
            Animate();
        }
        void StartPrompt() {
            var p=settings.Active;
            var lib=settings.Profiles;
            string initial="";
            bool name=panel==PanelKind.Create || panel==PanelKind.Duplicate || panel==PanelKind.Rename;
            switch(panel) {
                case PanelKind.Create:initial=lib.Unique("New profile");break;
                case PanelKind.Duplicate:initial=lib.Unique(p.Name+" copy");break;
                case PanelKind.Rename:initial=p.Name;break;
                case PanelKind.Copy:initial=p.Current.Code();break;
            }
            names[PromptAccept]=panel==PanelKind.Remove?"Delete profile":panel==PanelKind.Copy?"Done":
                panel==PanelKind.Import?"Import as new profile":panel==PanelKind.Rename?"Save changes":"Create profile";
            prompt.ReadOnly=panel==PanelKind.Copy;
            prompt.MaxLength=name?Profile.MaxName:100;
            prompt.AccessibleName=name?"Profile name":"Sight share code";
            prompt.Text=initial;
            ValidatePrompt();
            if(panel!=PanelKind.Remove) {
                prompt.Show();
                prompt.Focus();prompt.SelectAll();
            }
            if(panel==PanelKind.Copy) {
                try {
                    Clipboard.SetText(initial);
                    Note("Copied. Share this code with another Sight user.");
                } catch(ExternalException) {Note("Clipboard unavailable. Select and copy the code.",true);}
                  catch(System.Threading.ThreadStateException) {Note("Select the code and press Ctrl + C to copy.",true);}
            }
        }
        void ValidatePrompt() {
            var p=settings.Active;
            string text=prompt.Text.Trim();
            imported=null;
            var look=p.Current;
            if(panel==PanelKind.Import) {
                imported=look=Look.Decode(prompt.Text);
                Note(text.Length==0?"Paste a SIGHT1 code to preview it.":imported!=null?
                    "Verified format. Your existing profiles will stay intact.":"Invalid code. Check the full, case-sensitive code.",imported==null);
            } else if(panel==PanelKind.Create || panel==PanelKind.Duplicate || panel==PanelKind.Rename) {
                bool ok=settings.Profiles.CanName(text,panel==PanelKind.Rename?p:null);
                if(panel==PanelKind.Create) look=new Look();
                Note(ok?"Up to 24 characters.":Profile.ValidName(text)?"That name is already taken.":"Enter a valid profile name.",!ok);
            }
            if(sample!=null) sample.Dispose();
            sample=look==null?null:Crosshair.Render(look,true);
            Invalidate();
        }
        void AcceptPrompt() {
            if(!Available(PromptAccept)) return;
            string value=prompt.Text.Trim();
            var lib=settings.Profiles;
            var active=settings.Active;
            switch(panel) {
                case PanelKind.Create:lib.Add(new Profile(value,new Look()));break;
                case PanelKind.Rename:active.Name=value;break;
                case PanelKind.Duplicate:lib.Add(active.Duplicate(value));break;
                case PanelKind.Remove:lib.RemoveActive();break;
                case PanelKind.Import:lib.Add(new Profile(lib.Unique("Imported"),imported));break;
                case PanelKind.Copy:SetPanel(PanelKind.Profiles);return;
            }
            SetPanel(PanelKind.Profiles);
            ProfileChanged();
        }
        void SelectCard(int i) {
            int index=CardIndex(i);
            if(AddTile(i)) {SetPanel(PanelKind.Create);return;}
            if(Gallery) {
                var preset=Presets.Create(index);
                preset.Name=settings.Profiles.Unique(preset.Name);
                if(!settings.Profiles.Add(preset)) return;
                SetPanel(PanelKind.Profiles);
                ProfileChanged();
                Note("Preset added to your profiles.");
            } else {
                SelectProfile(index);
                SetPanel(PanelKind.Closed);
            }
        }
        void PageBy(int direction) {
            if(!ShowingLibrary) return;
            page=Settings.Clamp(page+direction,0,PageCount-1);
            RefreshCards();
            focused=Card;
        }
        int OffsetLimit(bool vertical) {return displays.Active==null?Profile.OffsetLimit:displays.Active.Limit(vertical);}
        int Offset(bool vertical) {return vertical?settings.Active.Y:settings.Active.X;}
        void SetOffset(bool vertical,int value) {
            int max=OffsetLimit(vertical);
            value=Settings.Clamp(value,-max,max);
            if(vertical) settings.Active.Y=value;else settings.Active.X=value;
            ScheduleSave();
            RefreshDesktop();Invalidate();
            AccessibilityNotifyClients(AccessibleEvents.ValueChange,ChildIndex(vertical?YValue:XValue));
        }
        void Nudge(bool vertical,int step) {
            SetOffset(vertical,Settings.Clamp(Offset(vertical),-OffsetLimit(vertical),OffsetLimit(vertical))+step);
        }
        void DrawerAction(int id) {
            if(id==ProfilesBtn) SetPanel(ShowingLibrary || PromptOpen?PanelKind.Closed:PanelKind.Profiles);
            else if(id==PositionBtn) SetPanel(panel==PanelKind.Position?PanelKind.Closed:PanelKind.Position);
            else if(id==ShortcutsBtn) SetPanel(panel==PanelKind.Shortcuts?PanelKind.Closed:PanelKind.Shortcuts);
            else if(id==TrayBtn) HideToTray();
            else if(id==DragHudBtn) MoveHud();
            else if(id==DrawerX || id==DoneBtn) SetPanel(PanelKind.Closed);
            else if(id==MineTab || id==PromptCancel) SetPanel(PanelKind.Profiles);
            else if(id==GalleryTab) SetPanel(PanelKind.Presets);
            else if(id==CreateBtn) SetPanel(PanelKind.Create);
            else if(id>=Card && id<Card+6) SelectCard(id-Card);
            else if(id==PrevPage || id==NextPage) PageBy(id==NextPage?1:-1);
            else if(id==RenameBtn) SetPanel(PanelKind.Rename);
            else if(id==DuplicateBtn) SetPanel(PanelKind.Duplicate);
            else if(id==RemoveBtn) SetPanel(PanelKind.Remove);
            else if(id==CopyBtn) SetPanel(PanelKind.Copy);
            else if(id==ImportBtn) SetPanel(PanelKind.Import);
            else if(id==PromptAccept) AcceptPrompt();
            else if(id==XValue || id==YValue) StartInput(id);
            else if(id>=XMinus && id<=YPlus) Nudge(id>=YMinus,id==XMinus || id==YMinus?-1:1);
            else if(id>=Bind && id<Bind+3) {
                recording=recording==id-Bind?-1:id-Bind;
                Note("");
            } else if(id==TrayOption) {
                settings.MinimizeToTray=!settings.MinimizeToTray;
                trayAnim.To(settings.MinimizeToTray?1:0,clock(),Motion?160:0);Animate();
                ScheduleSave();Invalidate();
            } else if(id==DefaultBtn) {
                if(panel==PanelKind.Position) {SetOffset(false,0);SetOffset(true,0);}
                else {shortcuts.Reset();recording=-1;Note("Default hotkeys restored.");ScheduleSave();}
            }
        }
    }
}
