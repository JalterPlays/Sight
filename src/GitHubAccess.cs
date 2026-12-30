using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Sight {
    // The token is optional for public releases. Only the user can opt into
    // saving it, and only a Windows DPAPI ciphertext goes into the registry.
    internal static class GitHubAccess {
        const string Key=@"Software\SightCrosshair",Value="ReleaseAccess";
        static string session;
        internal static bool Saved {
            get {
                if(session!=null) return true;
                if(!Native.Windows) return false;
                try {
                    return Registry.GetValue(@"HKEY_CURRENT_USER\"+Key,Value,null) is byte[];
                } catch(UnauthorizedAccessException) {} catch(System.Security.SecurityException) {} catch(System.IO.IOException) {}
                return false;
            }
        }
        internal static string Token {
            get {
                if(!String.IsNullOrEmpty(session)) return session;
                string env=Environment.GetEnvironmentVariable("SIGHT_GITHUB_TOKEN");
                if(!String.IsNullOrWhiteSpace(env)) return env.Trim();
                if(!Native.Windows) return null;
                try {
                    byte[] encrypted=Registry.GetValue(@"HKEY_CURRENT_USER\"+Key,Value,null) as byte[];
                    if(encrypted==null) return null;
                    byte[] data=ProtectedData.Unprotect(encrypted,null,DataProtectionScope.CurrentUser);
                    try {return Encoding.UTF8.GetString(data);}
                    finally {Array.Clear(data,0,data.Length);}
                } catch(CryptographicException) {} catch(UnauthorizedAccessException) {}
                catch(System.Security.SecurityException) {} catch(System.IO.IOException) {}
                return null;
            }
        }
        internal static bool Valid(string input) {
            return !String.IsNullOrEmpty(input) && Regex.IsMatch(input,@"\Agithub_pat_[A-Za-z0-9_]{20,240}\z");
        }
        internal static void Set(string token,bool remember) {
            if(Native.Windows) {
                using(var key=Registry.CurrentUser.CreateSubKey(Key)) {
                    if(remember && token!=null){
                        byte[] bytes=Encoding.UTF8.GetBytes(token);
                        try {
                            var encrypted=ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser);
                            key.SetValue(Value,encrypted,RegistryValueKind.Binary);
                        } finally {Array.Clear(bytes,0,bytes.Length);}
                    } else key.DeleteValue(Value,false);
                }
            }
            session=token;
        }
    }

    internal sealed class AccessDialog : Form {
        const string SettingsUrl="https://github.com/settings/personal-access-tokens/new?name=Sight%20updates&contents=read";
        readonly TextBox entry=new TextBox();
        readonly CheckBox remember=new CheckBox();
        readonly Label feedback=new Label();
        readonly Button save=new Button(),forget=new Button();
        readonly float scale;
        int Px(int n){return (int)Math.Round(n*scale);}
        void Put(Control item,int x,int y,int w,int h,string text) {
            item.Text=text;
            item.SetBounds(Px(x),Px(y),Px(w),Px(h));
            Controls.Add(item);
        }
        void Style(Button button,bool accent) {
            button.FlatStyle=FlatStyle.Flat;
            button.FlatAppearance.BorderSize=0;
            button.BackColor=accent?Art.Accent:Art.Track;
            button.ForeColor=accent?Art.Background:Art.White;
            button.Cursor=Cursors.Hand;
        }
        internal AccessDialog(float uiScale) {
            scale=uiScale;
            Text="Sight  /  GitHub access";
            ShowInTaskbar=false;
            MaximizeBox=MinimizeBox=false;
            FormBorderStyle=FormBorderStyle.FixedDialog;
            StartPosition=FormStartPosition.CenterParent;
            AutoScaleMode=AutoScaleMode.None;
            ClientSize=new Size(Px(482),Px(366));
            BackColor=Art.Background;ForeColor=Art.Text;
            string face=Native.Windows?"Segoe UI":"Open Sans";
            Font=new Font(face,Px(14),FontStyle.Regular,GraphicsUnit.Pixel);
            var title=new Label{ForeColor=Art.White,Font=new Font(face,Px(19),FontStyle.Bold,GraphicsUnit.Pixel)};
            Put(title,24,18,430,33,"Private release checks");
            Put(new Label(),24,59,438,50,"Use a fine-grained GitHub token limited to JalterPlays/Sight with read-only Contents access.");
            var link=new LinkLabel{LinkColor=Art.Accent,ActiveLinkColor=Art.White};
            Put(link,24,108,435,28,"Create a token on GitHub");
            link.LinkClicked+=(s,e)=>{
                try {using(Process.Start(new ProcessStartInfo(SettingsUrl){UseShellExecute=true})) {}}
                catch(Win32Exception){feedback.Text="Open GitHub Settings → Developer settings → Tokens.";}
            };
            entry.UseSystemPasswordChar=true;
            entry.MaxLength=260;
            entry.BackColor=Art.Panel;entry.ForeColor=Art.White;entry.BorderStyle=BorderStyle.FixedSingle;
            entry.AccessibleName="Fine-grained GitHub access token";
            Put(entry,24,146,434,32,"");
            entry.TabIndex=0;
            bool supplied=!String.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SIGHT_GITHUB_TOKEN"));
            remember.Enabled=Native.Windows && !supplied;
            Put(remember,24,183,435,30,"Remember for my Windows account");
            feedback.ForeColor=Art.Secondary;
            Put(feedback,24,224,434,67,supplied?"SIGHT_GITHUB_TOKEN is set. Remove it to manage saved access here.":
                Native.Windows?"Saved tokens are encrypted for your Windows account. Leave this off to use the token only until Sight closes.":
                "Preview mode keeps the token in memory only.");
            Style(forget,false);Style(save,true);
            Put(forget,24,304,125,39,"Forget token");
            var cancel=new Button{DialogResult=DialogResult.Cancel};
            Style(cancel,false);
            Put(cancel,176,304,102,39,"Cancel");
            Put(save,289,304,169,39,"Connect && check");
            entry.Enabled=save.Enabled=!supplied;
            CancelButton=cancel;AcceptButton=save;
            forget.Click+=(s,e)=>Store(null);
            save.Click+=(s,e)=>{
                string value=entry.Text.Trim();
                if(!GitHubAccess.Valid(value)){
                    feedback.ForeColor=Art.Accent;
                    feedback.Text="Paste a fine-grained token beginning with github_pat_.";
                    return;
                }
                Store(value);
            };
            Shown+=(s,e)=>entry.Focus();
        }
        void Store(string value) {
            try {
                GitHubAccess.Set(value,remember.Checked);
                entry.Clear();
                DialogResult=value==null?DialogResult.No:DialogResult.OK;
            } catch(Exception) {
                feedback.ForeColor=Art.Accent;
                feedback.Text="Windows could not save this change. Check your profile permissions or leave Remember off.";
            }
        }
    }
}
