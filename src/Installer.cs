using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Sight {
    // A running Windows executable may be locked. A copy of the *installed*
    // Sight waits for it to exit, swaps files, and waits for the new UI.
    internal sealed class Installer {
        const string Prefix="Sight-update-";
        internal readonly string Target,Folder,Helper,Candidate,Backup;
        readonly string id;

        Installer(string target,string key) {
            Guid parsed;
            if(!Guid.TryParseExact(key,"N",out parsed) || !Path.IsPathRooted(target)
                || !String.Equals(Path.GetExtension(target),".exe",StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException();
            id=key; Target=Path.GetFullPath(target);
            Folder=Path.Combine(Path.GetDirectoryName(Target),Prefix+id);
            Helper=Path.Combine(Folder,Path.GetFileName(Target));
            Candidate=Path.Combine(Folder,"next.bin");
            Backup=Path.Combine(Folder,"previous.bin");
        }
        static string Self {get{return typeof(Installer).Assembly.Location;}}
        string Flag(string name) {return Path.Combine(Folder,name);}
        static void Signal(string file) {
            using(new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {}
        }
        static bool Regular(string path) {
            return (File.GetAttributes(path)&FileAttributes.ReparsePoint)==0;
        }
        static string Hex(byte[] hash) {return BitConverter.ToString(hash).Replace("-","").ToLowerInvariant();}
        internal static string Digest(byte[] data) {
            using(var sha=SHA256.Create()) return Hex(sha.ComputeHash(data));
        }
        internal static string HashFile(string file) {
            using(var sha=SHA256.Create())
            using(var input=File.OpenRead(file)) return Hex(sha.ComputeHash(input));
        }
        static void Verify(string file,string digest,Version version) {
            if(!Regular(file) || HashFile(file)!=digest) throw new UpdateError(UpdateState.Integrity);
            AssemblyName identity;
            try {identity=AssemblyName.GetAssemblyName(file);}
            catch(BadImageFormatException) {throw new UpdateError(UpdateState.Integrity);}
            catch(FileLoadException) {throw new UpdateError(UpdateState.Integrity);}
            if(identity.Name!="Sight" || identity.Version!=version)
                throw new UpdateError(UpdateState.Integrity);
        }
        internal static Installer Stage(string current,byte[] data,Version next) {
            var job=new Installer(current,Guid.NewGuid().ToString("N"));
            if(next<=Updates.Installed || !Regular(current) || Directory.Exists(job.Folder))
                throw new UpdateError(UpdateState.Integrity);
            Directory.CreateDirectory(job.Folder);
            try {
                if(!Regular(job.Folder)) throw new InvalidDataException();
                using(var file=new FileStream(job.Candidate,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    file.Write(data,0,data.Length);
                    file.Flush(true);
                }
                Verify(job.Candidate,Digest(data),next);
                File.Copy(current,job.Helper,false);
                if(HashFile(job.Helper)!=HashFile(current)) throw new UpdateError(UpdateState.Integrity);
                return job;
            } catch {job.Clean();throw;}
        }
        static Process Start(string file,string args) {
            var start=new ProcessStartInfo(file,args) {
                UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(file)
            };
            // Mono's process path is the runtime rather than the managed program.
            if(!Native.Windows) {
                using(var self=Process.GetCurrentProcess()) start.FileName=self.MainModule.FileName;
                start.Arguments="\""+file.Replace("\"","\\\"")+"\" "+args;
            }
            var p=Process.Start(start);
            if(p==null) throw new IOException();
            return p;
        }

        // No credentials, command scripts or user-selected destination paths
        // are passed to the worker. Only the original filename is replaced.
        internal static Installer Prepare(byte[] data,Version version,string signature,CancellationToken cancel) {
            cancel.ThrowIfCancellationRequested();
            if(!UpdateTrust.Verify(data,signature)) throw new UpdateError(UpdateState.Signature);
            var job=Stage(Self,data,version);
            try {
                string args;
                using(var self=Process.GetCurrentProcess())
                    args="--sight-apply "+self.Id+" "+version+" "+Digest(data)+" "+signature;
                using(var worker=Start(job.Helper,args)){
                    for(int i=0;i<200;i++){
                        cancel.ThrowIfCancellationRequested();
                        if(worker.WaitForExit(50)) throw new IOException();
                        if(File.Exists(job.Flag("ready"))) return job;
                    }
                }
                throw new IOException();
            } catch {job.Cancel();throw;}
        }
        internal void Commit() {Signal(Flag("commit"));}
        internal void Cancel() {
            try {if(Directory.Exists(Folder) && Regular(Folder)) Signal(Flag("cancel"));} catch(IOException) {}
            catch(UnauthorizedAccessException) {}
            Task.Run((Action)Clean);
        }

        internal void Swap(string digest,Version version) {
            if(!Regular(Folder) || !Regular(Target) || !Regular(Helper) || File.Exists(Backup) ||
                HashFile(Helper)!=HashFile(Target) || version<=Updates.Installed)
                throw new UpdateError(UpdateState.Integrity);
            Verify(Candidate,digest,version);
            File.Replace(Candidate,Target,Backup);
        }
        internal void Restore(string digest) {
            if(!Regular(Folder) || !Regular(Backup) || !Regular(Target)
                || HashFile(Target)!=digest || HashFile(Backup)!=HashFile(Helper))
                throw new UpdateError(UpdateState.Integrity);
            File.Replace(Backup,Target,null);
        }

        bool Launch(bool rollback) {
            using(var child=Start(Target,(rollback?"--sight-restored ":"--sight-updated ")+id)) {
                for(int i=0;i<300;i++) {
                    if(File.Exists(Flag("shown"))) return true;
                    if(child.WaitForExit(100)) return File.Exists(Flag("shown"));
                }
                // Never replace a live process that is just slow to start.
                if(!child.HasExited) throw new TimeoutException();
                return File.Exists(Flag("shown"));
            }
        }
        void Apply(int parentId,string digest,Version version,string signature) {
            if(!Regular(Folder) || !Regular(Target) || HashFile(Target)!=HashFile(Helper)
                || version<=Updates.Installed) throw new InvalidDataException();
            Verify(Candidate,digest,version);
            UpdateTrust.VerifyFile(Candidate,signature);
            using(var parent=Process.GetProcessById(parentId)) {
                if(Native.Windows && !String.Equals(parent.MainModule.FileName,Target,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException();
                Signal(Flag("ready"));
                for(int i=0;i<400;i++) {
                    if(File.Exists(Flag("cancel")) || !File.Exists(Flag("ready"))) return;
                    if(parent.HasExited) break;
                    Thread.Sleep(100);
                }
                if(!parent.HasExited || !File.Exists(Flag("commit"))) return;
            }
            bool started=false;
            try {
                Swap(digest,version);
                Verify(Target,digest,version);
                started=Launch(false);
            } catch(TimeoutException) {throw;}
            catch(Exception) {
                // A file lock, an invalid replacement or a failed launch will
                // take the recovery path below. Recheck identities first.
            }
            if(!started) {
                if(File.Exists(Backup)) Restore(digest);
                if(HashFile(Target)!=HashFile(Helper) || !Launch(true)) throw new IOException();
            }
            Signal(Flag("done"));
        }
        internal static void RunWorker(string[] args) {
            try {
                if(args.Length!=5 || args[3].Length!=64 || args[4].Length!=512) return;
                var here=new DirectoryInfo(Path.GetDirectoryName(Self));
                if(here.Parent==null || !here.Name.StartsWith(Prefix,StringComparison.Ordinal)) return;
                var job=new Installer(Path.Combine(here.Parent.FullName,Path.GetFileName(Self)),here.Name.Substring(Prefix.Length));
                Version next=Updates.ParseVersion(args[2]);
                int pid;
                if(!int.TryParse(args[1],out pid) || next==null) return;
                job.Apply(pid,args[3],next,args[4]);
            } catch(Exception) {
                MessageBox.Show("Sight could not finish updating. Check the app folder for your original copy or previous.bin before trying again.",
                    "Sight update",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }
        }
        internal static void Acknowledge(string[] args,Studio form) {
            if(args.Length!=2 || (args[0]!="--sight-updated" && args[0]!="--sight-restored")) return;
            try {
                var job=new Installer(Self,args[1]);
                if(!Regular(job.Folder) || !File.Exists(job.Flag("commit")) || !File.Exists(job.Helper)) return;
                Signal(job.Flag("shown"));
                Task.Run(()=>{
                    for(int i=0;i<300;i++) {
                        if(File.Exists(job.Flag("done"))){job.Clean();return;}
                        Thread.Sleep(100);
                    }
                });
                form.AfterUpdate(args[0]=="--sight-restored");
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
        }
        internal void Clean() {
            // Never recursively delete a directory. Leave unknown files alone.
            for(int i=0;i<40;i++) {
                try {
                    if(!Directory.Exists(Folder) || !Regular(Folder)) return;
                    File.Delete(Helper);
                    File.Delete(Candidate);
                    if(File.Exists(Flag("done"))) File.Delete(Backup);
                    foreach(string name in new[]{"ready","commit","cancel","shown","done"}) File.Delete(Flag(name));
                    Directory.Delete(Folder,false);
                    return;
                } catch(IOException) {} catch(UnauthorizedAccessException) {}
                Thread.Sleep(100);
            }
        }
    }
}
