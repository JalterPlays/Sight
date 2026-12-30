using System;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Sight {
    internal enum UpdateState {
        Current, Newer, Access, RateLimit, Offline, Timeout, Invalid, NoRelease, Installed, Restored
    }

    internal sealed class UpdateResult {
        internal readonly UpdateState State;
        internal readonly Version Remote;
        internal readonly string Tag;
        internal UpdateResult(UpdateState state,Version remote=null,string tag=null) {
            State=state;Remote=remote;Tag=tag;
        }
        internal string Page {
            get {return Updates.Project+(Tag==null?"/releases":"/releases/tag/"+Uri.EscapeDataString(Tag));}
        }
    }

    internal sealed class UpdateError : Exception {
        internal readonly UpdateState Kind;
        internal UpdateError(UpdateState kind) { Kind=kind; }
    }

    internal static class Updates {
        internal const string Project="https://github.com/JalterPlays/Sight";
        internal static readonly Version Installed=typeof(Updates).Assembly.GetName().Version;
        const string Api="https://api.github.com/repos/JalterPlays/Sight/releases";
        const int MaxMetadata=1024*1024;
        // Notices only need a stable version tag. Ignore all asset names, URLs
        // and release body content, even when the release includes an installer.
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
        internal static UpdateResult ParseRelease(byte[] json, Version local) {
            var invalid=new UpdateResult(UpdateState.Invalid);
            if(json==null || json.Length==0 || json.Length>MaxMetadata) return invalid;
            ReleaseInfo info;
            try {
                using(var stream=new MemoryStream(json))
                    info=(ReleaseInfo)new DataContractJsonSerializer(typeof(ReleaseInfo)).ReadObject(stream);
            } catch(SerializationException) {return invalid;} catch(System.Xml.XmlException) {return invalid;}
            if(info==null || info.Draft || info.Prerelease) return invalid;
            Version remote=ParseVersion(info.Tag);
            if(remote==null) return invalid;
            return new UpdateResult(remote>local?UpdateState.Newer:UpdateState.Current,remote,info.Tag);
        }
        internal static HttpClient Client() {
            return new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){
                Timeout=Timeout.InfiniteTimeSpan
            };
        }
        static UpdateState Failure(HttpResponseMessage response) {
            int status=(int)response.StatusCode;
            System.Collections.Generic.IEnumerable<string> remaining;
            if(status==429 || status==403 && response.Headers.TryGetValues("X-RateLimit-Remaining",out remaining)
                && System.Linq.Enumerable.Contains(remaining,"0")) return UpdateState.RateLimit;
            if(status==401 || status==403 || status==404) return UpdateState.Access;
            return UpdateState.Offline;
        }
        static async Task<byte[]> Get(HttpClient http,bool latest,string token,CancellationToken cancel) {
            cancel.ThrowIfCancellationRequested();
            using(var request=new HttpRequestMessage(HttpMethod.Get,Api+(latest?"/latest":"?per_page=1"))) {
                request.Headers.UserAgent.ParseAdd("Sight/"+Display(Installed));
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
                if(!String.IsNullOrWhiteSpace(token))
                    request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",token.Trim());
                using(var response=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,cancel).ConfigureAwait(false)) {
                    int code=(int)response.StatusCode;
                    if(code==404 && latest) return null;
                    if(code!=200) throw new UpdateError(Failure(response));
                    if(!latest) return null; // Only the status of the fallback request matters.
                    if(response.Content==null || response.Content.Headers.ContentLength>MaxMetadata)
                        throw new UpdateError(UpdateState.Invalid);
                    using(cancel.Register(response.Dispose))
                    using(var input=await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using(var output=new MemoryStream()) {
                        byte[] buffer=new byte[16384];
                        int n;
                        while((n=await input.ReadAsync(buffer,0,buffer.Length,cancel).ConfigureAwait(false))>0) {
                            if(output.Length+n>MaxMetadata) throw new UpdateError(UpdateState.Invalid);
                            output.Write(buffer,0,n);
                        }
                        cancel.ThrowIfCancellationRequested();
                        return output.ToArray();
                    }
                }
            }
        }
        internal static async Task<UpdateResult> Check(HttpClient http,string token,Version local,CancellationToken cancel) {
            try {
                byte[] json=await Get(http,true,token,cancel).ConfigureAwait(false);
                if(json!=null) return ParseRelease(json,local);
                // GitHub sends 404 for both a missing release and a private
                // repository. Confirm the caller can read releases separately.
                await Get(http,false,token,cancel).ConfigureAwait(false);
                return new UpdateResult(UpdateState.NoRelease);
            } catch(UpdateError e) {return new UpdateResult(e.Kind);}
        }
        internal static async Task<UpdateResult> Lookup(HttpClient client,Func<string> credential,Version local,CancellationToken cancel) {
            // Public releases need no account, even if private access was set up previously.
            var result=await Check(client,null,local,cancel).ConfigureAwait(false);
            if(result.State!=UpdateState.Access && result.State!=UpdateState.RateLimit) return result;
            string token=credential();
            if(String.IsNullOrWhiteSpace(token)) return result;
            return await Check(client,token,local,cancel).ConfigureAwait(false);
        }
        internal static async Task<UpdateResult> CheckAsync(CancellationToken cancel) {
            cancel.ThrowIfCancellationRequested();
            using(var client=Client())
                return await Lookup(client,()=>GitHubAccess.Token,Installed,cancel).ConfigureAwait(false);
        }
    }
}
