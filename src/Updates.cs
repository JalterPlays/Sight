using System;
using System.Globalization;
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
    internal enum UpdateState {
        Current, Newer, Access, RateLimit, Offline, Timeout, Invalid, NoRelease,
        MissingPackage, Integrity, Signature, InstallFailed, Installed, Restored
    }

    internal sealed class UpdateResult {
        internal readonly UpdateState State;
        internal readonly Version Remote;
        internal readonly string Tag;
        internal readonly Updates.Asset Package, Checksum;
        internal readonly string Signature;
        internal bool RequiresToken;
        internal UpdateResult(UpdateState state,Version remote=null,string tag=null,
                              Updates.Asset package=null,Updates.Asset checksum=null,string signature=null) {
            State=state;Remote=remote;Tag=tag;Package=package;Checksum=checksum;Signature=signature;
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
        const string Repo="https://api.github.com/repos/JalterPlays/Sight";
        const string Api=Repo+"/releases";
        const int MaxMetadata=1024*1024, MaxPackage=32*1024*1024;
        [DataContract]
        internal sealed class Asset {
            [DataMember(Name="id")] public long Id {get;set;}
            [DataMember(Name="name")] public string Name {get;set;}
            [DataMember(Name="size")] public long Size {get;set;}
            [DataMember(Name="digest")] public string Digest {get;set;}
            [DataMember(Name="state")] public string State {get;set;}
            // Only ParseRelease can select a tagged file. Never read a URL
            // or a download location from the release description.
            internal string DistTag;
            internal bool Valid(int limit) {
                return (Id>0 || DistTag!=null) && State=="uploaded" && Size>0 && Size<=limit;
            }
        }
        [DataContract]
        sealed class ReleaseInfo {
            [DataMember(Name="tag_name",IsRequired=true)] public string Tag {get;set;}
            [DataMember(Name="draft",IsRequired=true)] public bool Draft {get;set;}
            [DataMember(Name="prerelease",IsRequired=true)] public bool Prerelease {get;set;}
            [DataMember(Name="body")] public string Body {get;set;}
            [DataMember(Name="assets")] public Asset[] Assets {get;set;}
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
            if(remote<=local) return new UpdateResult(UpdateState.Current,remote,info.Tag);
            Asset package=null,checksum=null;
            foreach(var item in info.Assets??new Asset[0]){
                if(item==null) continue;
                if(item.Name=="Sight.exe") {
                    if(package!=null) return invalid;
                    package=item;
                }
                if(item.Name=="SHA256.txt"){
                    if(checksum!=null) return invalid;
                    checksum=item;
                }
            }
            // A static release may keep the build in dist/ on its own tag
            // instead of uploading attachments. Require a single pinned digest.
            if(package==null && !String.IsNullOrEmpty(info.Body)) {
                var record=Regex.Matches(info.Body,@"(?m)^<!-- sight-dist-v1 ([1-9][0-9]{0,7}) ([a-f0-9]{64}) -->\r?$");
                if(record.Count>1) return invalid;
                if(record.Count==1) package=new Asset {
                    Name="Sight.exe", State="uploaded", DistTag=info.Tag,
                    Size=long.Parse(record[0].Groups[1].Value,CultureInfo.InvariantCulture),
                    Digest="sha256:"+record[0].Groups[2].Value
                };
            }
            if(package==null || !package.Valid(MaxPackage))
                return new UpdateResult(UpdateState.MissingPackage,remote,info.Tag);
            if(String.IsNullOrEmpty(package.Digest)){
                if(checksum==null || !checksum.Valid(256) || checksum.Id==package.Id)
                    return new UpdateResult(UpdateState.MissingPackage,remote,info.Tag);
            } else if(!Regex.IsMatch(package.Digest,@"\Asha256:[a-fA-F0-9]{64}\z")) return invalid;
            string signature=UpdateTrust.Signature(info.Body);
            if(signature==null) return new UpdateResult(UpdateState.Signature,remote,info.Tag);
            return new UpdateResult(UpdateState.Newer,remote,info.Tag,package,checksum,signature);
        }
        internal static HttpClient Client() {
            return new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){
                Timeout=Timeout.InfiniteTimeSpan
            };
        }
        internal static bool AllowedRedirect(Uri url) {
            if(url==null || !url.IsAbsoluteUri || url.Scheme!=Uri.UriSchemeHttps ||
                !url.IsDefaultPort || url.UserInfo!="" || url.Fragment!="") return false;
            switch(url.IdnHost.ToLowerInvariant()){
                case "release-assets.githubusercontent.com":
                case "objects.githubusercontent.com":
                case "github-releases.githubusercontent.com":
                case "github-production-release-asset-2e65be.s3.amazonaws.com":
                    return true;
            }
            return false;
        }
        static UpdateState Failure(HttpResponseMessage response) {
            int status=(int)response.StatusCode;
            System.Collections.Generic.IEnumerable<string> remaining;
            if(status==429 || status==403 && response.Headers.TryGetValues("X-RateLimit-Remaining",out remaining)
                && System.Linq.Enumerable.Contains(remaining,"0")) return UpdateState.RateLimit;
            if(status==401 || status==403 || status==404) return UpdateState.Access;
            return UpdateState.Offline;
        }
        // Only the first request goes to the API with a credential. A private
        // release may redirect to a signed asset URL, which needs no token.
        static async Task<byte[]> Get(HttpClient http,string suffix,string token,Asset asset,
            IProgress<int> progress,CancellationToken cancel) {
            bool tagged=asset!=null && asset.DistTag!=null;
            Uri uri=tagged?new Uri(Repo+"/contents/dist/Sight.exe?ref="+Uri.EscapeDataString(asset.DistTag)):new Uri(Api+suffix);
            for(int hop=0;hop<=3;hop++) {
                cancel.ThrowIfCancellationRequested();
                using(var request=new HttpRequestMessage(HttpMethod.Get,uri)) {
                    request.Headers.UserAgent.ParseAdd("Sight/"+Display(Installed));
                    request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(asset==null?
                        "application/vnd.github+json":tagged?"application/vnd.github.raw+json":"application/octet-stream"));
                    if(hop==0 && !String.IsNullOrWhiteSpace(token))
                        request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",token.Trim());
                    using(var response=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,cancel).ConfigureAwait(false)) {
                        int code=(int)response.StatusCode;
                        if(asset!=null && (code==302 || code==307 || code==303 || code==301 || code==308)) {
                            uri=response.Headers.Location;
                            if(!AllowedRedirect(uri)) throw new UpdateError(UpdateState.Integrity);
                            continue;
                        }
                        if(code==404 && suffix=="/latest") return null;
                        if(code==404 && asset!=null) throw new UpdateError(UpdateState.MissingPackage);
                        if(code!=200) throw new UpdateError(Failure(response));
                        if(response.Content==null) throw new UpdateError(UpdateState.Invalid);
                        long limit=asset==null?MaxMetadata:asset.Size;
                        long? size=response.Content.Headers.ContentLength;
                        if(size>limit || (size.HasValue && asset!=null && size.Value!=limit))
                            throw new UpdateError(UpdateState.Integrity);
                        using(cancel.Register(response.Dispose))
                        using(var input=await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                        using(var output=new MemoryStream()){
                            byte[] buffer=new byte[65536];
                            int n,last=-1;
                            while((n=await input.ReadAsync(buffer,0,buffer.Length,cancel).ConfigureAwait(false))>0) {
                                if(output.Length+n>limit) throw new UpdateError(UpdateState.Integrity);
                                output.Write(buffer,0,n);
                                int percent=(int)(output.Length*100/limit);
                                if(progress!=null && percent!=last) {last=percent;progress.Report(percent);}
                            }
                            cancel.ThrowIfCancellationRequested();
                            if(asset!=null && output.Length!=limit) throw new UpdateError(UpdateState.Integrity);
                            return output.ToArray();
                        }
                    }
                }
            }
            throw new UpdateError(UpdateState.Integrity);
        }
        internal static async Task<UpdateResult> Check(HttpClient http,string token,Version local,CancellationToken cancel) {
            try {
                byte[] json=await Get(http,"/latest",token,null,null,cancel).ConfigureAwait(false);
                if(json!=null) return ParseRelease(json,local);
                // GitHub sends 404 for both a missing release and a private
                // repository. Confirm the caller can read releases separately.
                await Get(http,"?per_page=1",token,null,null,cancel).ConfigureAwait(false);
                return new UpdateResult(UpdateState.NoRelease);
            } catch(UpdateError e) {return new UpdateResult(e.Kind);}
        }
        internal static async Task<UpdateResult> Lookup(HttpClient client,Func<string> credential,Version local,CancellationToken cancel) {
            // Public releases need no account, even if private access was set up previously.
            var result=await Check(client,null,local,cancel).ConfigureAwait(false);
            if(result.State!=UpdateState.Access && result.State!=UpdateState.RateLimit) return result;
            string token=credential();
            if(String.IsNullOrWhiteSpace(token)) return result;
            result=await Check(client,token,local,cancel).ConfigureAwait(false);
            result.RequiresToken=true;
            return result;
        }
        internal static async Task<UpdateResult> CheckAsync(CancellationToken cancel) {
            cancel.ThrowIfCancellationRequested();
            using(var client=Client())
                return await Lookup(client,()=>GitHubAccess.Token,Installed,cancel).ConfigureAwait(false);
        }
        static string AssetPath(Asset asset) {return "/assets/"+asset.Id.ToString(CultureInfo.InvariantCulture);}
        internal static async Task<byte[]> Download(HttpClient http,string token,UpdateResult plan,
            IProgress<int> progress,CancellationToken cancel) {
            if(plan.State!=UpdateState.Newer || plan.Package==null || !plan.Package.Valid(MaxPackage))
                throw new UpdateError(UpdateState.MissingPackage);
            string expected;
            if(!String.IsNullOrEmpty(plan.Package.Digest)) expected=plan.Package.Digest.Substring("sha256:".Length);
            else {
                if(plan.Checksum==null || !plan.Checksum.Valid(256)) throw new UpdateError(UpdateState.Integrity);
                byte[] text=await Get(http,AssetPath(plan.Checksum),token,plan.Checksum,null,cancel).ConfigureAwait(false);
                var match=Regex.Match(Encoding.ASCII.GetString(text),@"\A([A-Fa-f0-9]{64})[ \t]+\*?Sight\.exe(?:\r?\n)?\z");
                if(!match.Success) throw new UpdateError(UpdateState.Integrity);
                expected=match.Groups[1].Value;
            }
            byte[] bytes=await Get(http,AssetPath(plan.Package),token,plan.Package,progress,cancel).ConfigureAwait(false);
            if(!String.Equals(Installer.Digest(bytes),expected,StringComparison.OrdinalIgnoreCase))
                throw new UpdateError(UpdateState.Integrity);
            if(!UpdateTrust.Verify(bytes,plan.Signature)) throw new UpdateError(UpdateState.Signature);
            return bytes;
        }
    }
}
