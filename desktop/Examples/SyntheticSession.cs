using ContextSpool;
using System.IO;

namespace ContextSpool.Examples;

/// <summary>Creates synthetic data only. Keep the store alive until the snapshot is disposed.</summary>
public sealed class SyntheticSession : IDisposable
{
    readonly string directory;
    Snapshot? snapshot;
    SyntheticSession(string directory,Snapshot snapshot) { this.directory=directory; this.snapshot=snapshot; }
    public Snapshot TakeSnapshot() => Interlocked.Exchange(ref snapshot,null) ?? throw new InvalidOperationException("Snapshot already transferred.");
    public static SyntheticSession Create()
    {
        string path=Path.Combine(Path.GetTempPath(),"contextspool-demo-"+Guid.NewGuid().ToString("N"));
        try
        {
            using var recorder=new Recorder(path,"sample-desktop","1.4.0",
                new RecorderOptions { Backpressure=Backpressure.Reject, Durability=Durability.OnDemand });
            for(int i=1;i<=120;i++)
            {
                Status status;
                while((status=recorder.Emit(i%4==0?EventKind.Breadcrumb:EventKind.Event,
                    i%19==0?Level.Warn:Level.Info,(uint)(100+i%30),i*7L))==Status.QueueFull) Thread.Yield();
                if(status!=Status.Ok) throw new InvalidOperationException("Synthetic recording failed: "+status);
            }
            var snapshot=recorder.Snapshot(30000); recorder.Shutdown(30000);
            return new SyntheticSession(path,snapshot);
        }
        catch { if(Directory.Exists(path)) Directory.Delete(path,true); throw; }
    }
    public void Dispose()
    {
        Interlocked.Exchange(ref snapshot,null)?.Dispose();
        if(Directory.Exists(directory)) Directory.Delete(directory,true);
    }
}
