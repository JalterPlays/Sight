using System;
using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Sight {
    // This public key ships with the installed app. GitHub supplies the
    // release and its SHA-256 checksum, but cannot supply a new trust key.
    internal static class UpdateTrust {
        static readonly string publicKey=ReadKey();
        static string ReadKey() {
            using(var stream=typeof(UpdateTrust).Assembly.GetManifestResourceStream("updates.xml"))
            using(var reader=new StreamReader(stream)) return reader.ReadToEnd().Trim();
        }
        internal static string Signature(string body) {
            if(String.IsNullOrEmpty(body)) return null;
            var records=Regex.Matches(body,@"(?m)^<!-- sight-sign-v1 ([A-Za-z0-9+/]{512}) -->\r?$");
            return records.Count==1?records[0].Groups[1].Value:null;
        }
        internal static bool Verify(byte[] data,string signature) {
            if(data==null || String.IsNullOrEmpty(signature) || signature.Length!=512) return false;
            try {
                using(var provider=RSA.Create()) {
                    provider.FromXmlString(publicKey);
                    return provider.KeySize==3072 && provider.VerifyData(data,Convert.FromBase64String(signature),
                        HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
                }
            } catch(FormatException) {return false;} catch(CryptographicException) {return false;}
        }
        internal static void VerifyFile(string path,string signature) {
            if(new FileInfo(path).Length>32*1024*1024 || !Verify(File.ReadAllBytes(path),signature))
                throw new UpdateError(UpdateState.Signature);
        }
    }
}
