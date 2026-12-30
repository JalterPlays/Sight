using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Sight {
    // Sight 2.2–2.4.0 can replace their own EXE and then launch this build.
    // Acknowledge that first launch so the old helper can finish and exit.
    // This version never stages, starts or applies an update itself.
    internal sealed class LegacyUpdate {
        const string Prefix="Sight-update-";
        readonly string Folder,Helper,Candidate,Backup;
        readonly string id;

        LegacyUpdate(string target,string key) {
            Guid parsed;
            if(!Guid.TryParseExact(key,"N",out parsed) || !Path.IsPathRooted(target)
                || !String.Equals(Path.GetExtension(target),".exe",StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException();
            id=key; target=Path.GetFullPath(target);
            Folder=Path.Combine(Path.GetDirectoryName(target),Prefix+id);
            Helper=Path.Combine(Folder,Path.GetFileName(target));
            Candidate=Path.Combine(Folder,"next.bin");
            Backup=Path.Combine(Folder,"previous.bin");
        }
        static string Self {get{return typeof(LegacyUpdate).Assembly.Location;}}
        string Flag(string name) {return Path.Combine(Folder,name);}
        static void Signal(string file) {
            using(new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {}
        }
        static bool Regular(string path) {
            return (File.GetAttributes(path)&FileAttributes.ReparsePoint)==0;
        }
        internal static void Acknowledge(string[] args,Studio form) {
            if(args.Length!=2 || (args[0]!="--sight-updated" && args[0]!="--sight-restored")) return;
            try {
                var job=new LegacyUpdate(Self,args[1]);
                if(!Regular(job.Folder) || !File.Exists(job.Flag("commit")) || !File.Exists(job.Helper)) return;
                Signal(job.Flag("shown"));
                Task.Run(()=>{
                    for(int i=0;i<300;i++) {
                        if(File.Exists(job.Flag("done"))){job.Clean();return;}
                        Thread.Sleep(100);
                    }
                });
                form.AfterUpdate(args[0]=="--sight-restored");
            } catch(InvalidDataException) {} catch(IOException) {} catch(UnauthorizedAccessException) {}
        }
        void Clean() {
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
