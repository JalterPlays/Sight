using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Sight {
    internal enum UpdateState { Current, Newer, Access, RateLimit, Offline, Timeout, Invalid }

    internal sealed class UpdateResult {
        internal readonly UpdateState State;
        internal readonly Version Remote;
        internal readonly string Tag;
        internal UpdateResult(UpdateState state,Version remote=null,string tag=null) {
            State=state;Remote=remote;Tag=tag;
        }
        // The browser only navigates to the configured project. Never trust
        // URLs from release notes, assets, API errors or downloaded source.
        internal string Page {
            get {return Updates.Project+(Tag==null?"/tree/main":"/releases/tag/"+Uri.EscapeDataString(Tag));}
        }
    }

    internal static class Updates {
        internal const string Project="https://github.com/JalterPlays/Sight";
        internal const string CliPage="https://cli.github.com/";
        internal static readonly Version Installed=typeof(Updates).Assembly.GetName().Version;
        const string Api="repos/JalterPlays/Sight/";
        const string Release=Api+"releases/latest";
        const string Source=Api+"contents/src/Assembly.cs?ref=main";
        const string VersionLine=@"(?m)^\s*\[assembly:\s*AssemblyVersion\(""([0-9.]+)""\)\]\s*$";
        const int MaxBytes=1024*1024;

        [DataContract]
        sealed class ReleaseInfo {
            [DataMember(Name="tag_name",IsRequired=true)] public string Tag {get;set;}
            [DataMember(Name="draft",IsRequired=true)] public bool Draft {get;set;}
            [DataMember(Name="prerelease",IsRequired=true)] public bool Prerelease {get;set;}
        }

        internal static string Display(Version version) {
            return version.ToString(version.Revision>0?4:3);
        }
        internal static Version ParseVersion(string text) {
            if(String.IsNullOrEmpty(text) || text.Length>24 ||
               !Regex.IsMatch(text,@"\A[vV]?[0-9]{1,5}(?:\.[0-9]{1,5}){1,3}\z")) return null;
            Version v;
            if(!Version.TryParse(text.TrimStart('v','V'),out v)) return null;
            if(v.Major>65534 || v.Minor>65534 || v.Build>65534 || v.Revision>65534) return null;
            return new Version(v.Major,v.Minor,Math.Max(0,v.Build),Math.Max(0,v.Revision));
        }
        internal struct Reply {
            internal readonly int Status;
            internal readonly string Body;
            internal Reply(int status,string body=""){Status=status;Body=body;}
        }
        internal static async Task<UpdateResult> CompareAsync(Func<string,Task<Reply>> fetch,Version local) {
            Reply response=await fetch(Release).ConfigureAwait(false);
            // A private repository also returns 404 when access is missing.
            // Require an actual version on main before reporting success.
            bool source=response.Status==404;
            if(source) response=await fetch(Source).ConfigureAwait(false);
            switch(response.Status) {
                case 401: case 403: case 404: return new UpdateResult(UpdateState.Access);
                case 429: return new UpdateResult(UpdateState.RateLimit);
                case 200: break;
                default: return new UpdateResult(UpdateState.Offline);
            }
            string text=null,tag=null;
            if(String.IsNullOrWhiteSpace(response.Body) || response.Body.Length>MaxBytes)
                return new UpdateResult(UpdateState.Invalid);
            if(source) {
                MatchCollection versions=Regex.Matches(response.Body.TrimStart('\uFEFF'),VersionLine);
                if(versions.Count==1) text=versions[0].Groups[1].Value;
            } else {
                try {
                    var serializer=new DataContractJsonSerializer(typeof(ReleaseInfo));
                    using(var stream=new MemoryStream(Encoding.UTF8.GetBytes(response.Body))) {
                        var info=(ReleaseInfo)serializer.ReadObject(stream);
                        if(info!=null && !info.Draft && !info.Prerelease) text=tag=info.Tag;
                    }
                } catch(SerializationException) {} catch(System.Xml.XmlException) {}
            }
            var remote=ParseVersion(text);
            if(remote==null) return new UpdateResult(UpdateState.Invalid);
            return new UpdateResult(remote>local?UpdateState.Newer:UpdateState.Current,remote,tag);
        }

        static string FindCli() {
            if(!Native.Windows) return File.Exists("/usr/bin/gh")?"/usr/bin/gh":null;
            // Avoid resolving an arbitrary gh.exe from the working directory.
            string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            foreach(string directory in new[]{
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                Path.Combine(local,"Programs")}) {
                if(String.IsNullOrEmpty(directory) || !Path.IsPathRooted(directory)) continue;
                var path=Path.Combine(directory,"GitHub CLI","gh.exe");
                if(File.Exists(path)) return path;
            }
            return null;
        }
        static string Media(string path) {
            return path==Source?"application/vnd.github.raw+json":"application/vnd.github+json";
        }
        internal static Reply ReadCliResponse(string output,int exitCode) {
            // gh api --include places the HTTP status and headers before the body.
            string raw=output.Replace("\r\n","\n");
            int split=raw.IndexOf("\n\n",StringComparison.Ordinal);
            var status=Regex.Match(raw,@"\AHTTP/[0-9.]+ ([0-9]{3})\b");
            if(split<0 || !status.Success) return new Reply(exitCode==4?401:0);
            int code=int.Parse(status.Groups[1].Value);
            if(exitCode!=0 && code==200) return new Reply(0);
            if(code==403 && Regex.IsMatch(raw.Substring(0,split),@"(?im)^x-ratelimit-remaining: *0$")) code=429;
            return new Reply(code,raw.Substring(split+2));
        }
        static Reply ViaCli(string exe,string path,CancellationToken cancel) {
            cancel.ThrowIfCancellationRequested();
            var start=new ProcessStartInfo(exe,"api --hostname github.com --include -H Accept:"+Media(path)+" "+path) {
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,
                RedirectStandardError=true,RedirectStandardInput=true,StandardOutputEncoding=Encoding.UTF8
            };
            start.EnvironmentVariables["GH_PROMPT_DISABLED"]="1";
            start.EnvironmentVariables["GH_NO_UPDATE_NOTIFIER"]="1";
            start.EnvironmentVariables["NO_COLOR"]="1";
            using(var proc=Process.Start(start)) {
                proc.StandardInput.Close();
                proc.BeginErrorReadLine();
                using(cancel.Register(()=>{
                    try {if(!proc.HasExited) proc.Kill();}
                    catch(InvalidOperationException){} catch(System.ComponentModel.Win32Exception){}
                })) {
                    string output=proc.StandardOutput.ReadToEnd();
                    proc.WaitForExit();
                    cancel.ThrowIfCancellationRequested();
                    return ReadCliResponse(output,proc.ExitCode);
                }
            }
        }
        static async Task<Reply> ViaHttp(HttpClient http,string path,CancellationToken cancel) {
            using(var request=new HttpRequestMessage(HttpMethod.Get,"https://api.github.com/"+path)) {
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(Media(path)));
                using(var reply=await http.SendAsync(request,cancel).ConfigureAwait(false)) {
                    int code=(int)reply.StatusCode;
                    System.Collections.Generic.IEnumerable<string> remaining;
                    if(code==403 && reply.Headers.TryGetValues("X-RateLimit-Remaining",out remaining)
                        && System.Linq.Enumerable.Contains(remaining,"0")) code=429;
                    return new Reply(code,code==200?await reply.Content.ReadAsStringAsync().ConfigureAwait(false):"");
                }
            }
        }

        // Called on a worker thread. GitHub CLI keeps control of its own sign-in.
        // Only an explicitly configured Sight token is sent by the HTTP client.
        internal static async Task<UpdateResult> CheckAsync(CancellationToken cancel) {
            try {
                cancel.ThrowIfCancellationRequested();
                string token=Environment.GetEnvironmentVariable("SIGHT_GITHUB_TOKEN");
                string cli=String.IsNullOrWhiteSpace(token)?FindCli():null;
                if(cli!=null) {
                    var result=await CompareAsync(path=>Task.FromResult(ViaCli(cli,path,cancel)),Installed).ConfigureAwait(false);
                    if(result.State!=UpdateState.Access) return result;
                }
                using(var http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false})) {
                    http.MaxResponseContentBufferSize=MaxBytes;
                    http.DefaultRequestHeaders.UserAgent.ParseAdd("Sight/"+Display(Installed));
                    if(!String.IsNullOrWhiteSpace(token))
                        http.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",token.Trim());
                    return await CompareAsync(path=>ViaHttp(http,path,cancel),Installed).ConfigureAwait(false);
                }
            } catch(OperationCanceledException) {return new UpdateResult(UpdateState.Timeout);}
            catch(FormatException) {return new UpdateResult(UpdateState.Access);}
            catch(HttpRequestException) {} catch(IOException) {} catch(System.ComponentModel.Win32Exception) {}
            catch(UnauthorizedAccessException) {} catch(System.Security.SecurityException) {}
            return new UpdateResult(cancel.IsCancellationRequested?UpdateState.Timeout:UpdateState.Offline);
        }
    }
}
