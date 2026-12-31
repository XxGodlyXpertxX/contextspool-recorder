using System;
using System.IO;
using ContextSpool;

class Program {
    static int Main(string[] args) {
        if (args.Length != 1) { Console.Error.WriteLine("Pass an absolute private directory"); return 2; }
        using (var recorder=new Recorder(Path.GetFullPath(args[0]), "example", "1.0")) {
            Status result=recorder.Emit(EventKind.Breadcrumb, Level.Info, 1001, 42);
            if (result!=Status.Ok) return 3;
            using (var snapshot=recorder.Snapshot(5000)) {
                Console.Write(snapshot.Timeline);
                Console.WriteLine("Review digest: " + snapshot.Digest);
            }
            recorder.Shutdown(5000);
        }
        return 0;
    }
}
