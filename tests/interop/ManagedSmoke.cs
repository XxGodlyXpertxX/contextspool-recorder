using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using ContextSpool;

class ManagedSmoke {
    static int Main(string[] args) {
        if (args.Length != 2) return 2;
        var options=new RecorderOptions { QueueCapacity=64, Segments=2, SegmentBytes=168*16,
            FlushMs=100, Backpressure=Backpressure.Reject, Durability=Durability.OnDemand };
        using (var r=new Recorder(args[0], "test", "1.0", options)) {
            if (r.Emit(EventKind.Event, Level.Info, 7, 42)!=Status.Ok) return 3;
            using (var s=r.Snapshot(5000)) {
                if (!s.Timeline.Contains("code=7") || !s.EventsJsonLines.Contains("42") ||
                    !s.StatisticsJson.Contains("persisted")) return 4;
                try { using (var bad=s.Approve("wrong")) {} return 5; }
                catch (ContextSpoolException e) {
                    if (e.Status!=Status.ApprovalMismatch) return 6;
                }
                r.Shutdown(5000);
                r.Dispose();
                using (var approved=s.Approve(s.Digest)) approved.Export(args[1]);
                if (!File.Exists(args[1])) return 7;
                using (var inspection=new BundleInspection(args[1])) {
                    if (inspection.Manifest!=s.Manifest || inspection.EventsJsonLines!=s.EventsJsonLines) return 8;
                }
            }
        }
        // P/Invoke SafeHandle keeps an in-flight call alive during disposal.
        for (int round=0; round<10; round++) {
            var recorder=new Recorder(args[0]+"-race-"+round, "race", "1.0",
                new RecorderOptions { Backpressure=Backpressure.PreservePriority });
            using (var start=new CountdownEvent(2))
            using (var active=new CountdownEvent(2))
            using (var go=new ManualResetEvent(false)) {
                Action producer=delegate {
                    if (recorder.Emit(EventKind.Event, Level.Warn, 1, 0)!=Status.Ok)
                        throw new Exception("Initial emit failed");
                    start.Signal();
                    go.WaitOne();
                    for (int i=0; i<1000000; i++) {
                        try {
                            Status status=recorder.Emit(EventKind.Event, Level.Warn, 1, i);
                            if (i==0) active.Signal();
                            if (status!=Status.Ok && status!=Status.Dropped &&
                                status!=Status.Closed && status!=Status.Busy) throw new Exception("Unexpected status "+status);
                        } catch (ObjectDisposedException) { return; }
                    }
                };
                Task first=Task.Factory.StartNew(producer, TaskCreationOptions.LongRunning);
                Task second=Task.Factory.StartNew(producer, TaskCreationOptions.LongRunning);
                if (!start.Wait(30000)) { go.Set(); throw new Exception("Producers did not start"); }
                go.Set();
                if (!active.Wait(30000)) throw new Exception("Producers did not emit");
                recorder.Dispose();
                Task.WaitAll(first, second);
                recorder.Dispose();
            }
        }
        Console.WriteLine("Managed snapshot lifecycle passed");
        return 0;
    }
}
