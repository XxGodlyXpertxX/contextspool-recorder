using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ContextSpool;
using ContextSpool.Diagnostics;

internal static class Program
{
    static readonly List<object> Results=new();
    static void Check(bool ok,string name)
    {
        Results.Add(new { test=name,passed=ok });
        if(!ok) throw new InvalidOperationException(name);
    }
    static void Reject(Action action,string name)
    {
        try { action(); } catch(Exception e) when(e is InvalidDataException or ContextSpoolException or OperationCanceledException)
        { Check(true,name); return; }
        Check(false,name);
    }
    static void Fixture(string destination,bool maximum,int? countOverride=null)
    {
        string root=Path.Combine(Path.GetDirectoryName(destination)!,"synthetic-store-"+Guid.NewGuid().ToString("N"));
        var options=new RecorderOptions { Segments=16,SegmentBytes=2097144,QueueCapacity=8192,
            Backpressure=Backpressure.Reject,Durability=Durability.OnDemand };
        try
        {
            using var recorder=new Recorder(root,"sample-desktop","1.4.0",options);
            int count=countOverride ?? (maximum ? ReportData.MaxEvents : 180);
            for(int i=0;i<count;i++)
            {
                var level=i==11?Level.Fatal:i%19==0?Level.Warn:i%37==0?Level.Error:i%5==0?Level.Trace:Level.Info;
                long value=i==0?long.MinValue:i==1?long.MaxValue:i*7L;
                Status status;
                while((status=recorder.Emit(i%4==0?EventKind.Breadcrumb:EventKind.Event,level,(uint)(100+i%80),value))==Status.QueueFull)
                    Thread.Yield();
                if(status!=Status.Ok) throw new InvalidOperationException("Emit failed: "+status);
                if(i%4096==4095) recorder.Flush(30000);
            }
            recorder.Flush(30000);
            using var snapshot=recorder.Snapshot(30000);
            using var approved=snapshot.Approve(snapshot.Digest);
            // This command explicitly creates synthetic qualification material.
            approved.Export(destination);
            recorder.Shutdown(30000);
        }
        finally { if(Directory.Exists(root)) Directory.Delete(root,true); }
    }
    static string Hash(string s)=>Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(s)));
    static void Presentation(string destination)
    {
        string root=Path.Combine(Path.GetDirectoryName(destination)!,"synthetic-store-"+Guid.NewGuid().ToString("N"));
        try
        {
            for(int run=0;run<2;run++)
            {
                using var recorder=new Recorder(root,"sample-desktop","1.4.0",
                    new RecorderOptions { Backpressure=Backpressure.Reject,Durability=Durability.OnDemand });
                for(int i=0;i<120;i++)
                {
                    var level=i==59?Level.Fatal:i%23==0?Level.Warn:i%41==0?Level.Error:i%7==0?Level.Trace:Level.Info;
                    var status=recorder.Emit(i%4==0?EventKind.Breadcrumb:EventKind.Event,level,(uint)(120+i%31),12+i*3);
                    if(status!=Status.Ok) throw new InvalidOperationException("Synthetic presentation emit failed.");
                    // Vary the actual recording cadence in this synthetic fixture.
                    Thread.Sleep(i%24<8 ? 5 : i%24<16 ? 32 : 12);
                    if(i%30==0) Thread.Sleep(110);
                }
                if(run==1)
                {
                    using var snapshot=recorder.Snapshot(30000);
                    using var approved=snapshot.Approve(snapshot.Digest);
                    approved.Export(destination);
                }
                recorder.Shutdown(30000);
            }
        }
        finally { if(Directory.Exists(root)) Directory.Delete(root,true); }
    }
    static string Manifest(string timeline,string events,string stats)
    {
        var files=new[] { ("timeline.txt",timeline),("events.jsonl",events),("statistics.json",stats) }
            .Select(p=>new { name=p.Item1,bytes=Encoding.UTF8.GetByteCount(p.Item2),sha256=Hash(p.Item2) });
        return JsonSerializer.Serialize(new { schema="contextspool.snapshot/1",files,
            included=new[] {"timeline","structured events","loss and recovery counters"},
            excluded=new[] {"raw memory","environment variables","arbitrary text"} });
    }
    static void Tests(string root)
    {
        string bundle=Path.Combine(root,"synthetic.zip");
        Fixture(bundle,false);
        using var inspection=new BundleInspection(bundle);
        string t=inspection.Timeline,e=inspection.EventsJsonLines,s=inspection.StatisticsJson,m=inspection.Manifest;
        var data=ReportData.Load(m,t,e,s);
        var compact=ReportData.Load(ReportPayload.Read(inspection));
        Check(compact.TimelineText==t && compact.EventsJsonLines==e,"compact source exact round trip");
        Check(compact.Events.Select(x=>x.Raw).SequenceEqual(data.Events.Select(x=>x.Raw)),"compact event raw fidelity");
        Check(compact.Events[0].Value==long.MinValue && compact.Events[1].Value==long.MaxValue,"compact integer extremes");
        var indexed=(System.Collections.IList)compact.Events;
        Check(indexed.IndexOf(compact.Events[31])==31 && indexed.Contains(compact.Events[31]),"indexed event lookup");
        Check(indexed.IndexOf(compact.Events[31] with { Value=123456789 })==-1,"indexed lookup rejects changed event");
        foreach(var filter in new[] { new DiagnosticFilter(),new DiagnosticFilter(Levels:SeveritySet.Critical),
            new DiagnosticFilter(Search:"9223372036854775808"),new DiagnosticFilter(Kind:"Breadcrumb") })
            Check(Enumerable.Range(0,compact.Events.Count).All(i=>compact.Matches(i,filter)==filter.Matches(compact.Events[i])),
                "indexed filter matches materialized events");
        foreach(bool timeline in new[] {false,true})
        {
            var text=new StringBuilder(); int offset=0,previous=0;
            while(offset<compact.PayloadLength(timeline))
            {
                var page=compact.PayloadPage(timeline,offset); text.Append(page.Text);
                if(offset>0) Check(compact.PreviousPayloadPage(timeline,offset)==previous,"compact page navigation");
                previous=offset; offset=page.End;
            }
            Check(text.ToString()==(timeline?t:e),"compact page exact source");
        }
        Reject(()=>ReportPayload.Read(inspection,new CancellationToken(true)),"compact read cancellation");
        Check(data.Events.Count==180,"valid synthetic export");
        Check(data.Events[0].Value==long.MinValue && data.Events[1].Value==long.MaxValue,"signed 64-bit values");
        Check(data.Digest==Hash(m),"manifest digest");
        Check(data.SessionSummaries.Sum(x=>x.Count)==180,"session counts");
        Check(data.Warnings==data.Events.Count(x=>x.Level=="Warn"),"severity counts");
        Check(new[] {"Trace","Info","Warn","Error","Fatal"}.All(l=>data.Events.Any(evt=>evt.Level==l)),"fixture covers all five severities");
        var extremes=new[] { data.Events[0] with { UnixMs=0 },data.Events[1] with { UnixMs=ulong.MaxValue } };
        var density=DensitySeries.Build(extremes,CancellationToken.None);
        var single=DensitySeries.Build(new[] { data.Events[0] with { UnixMs=123 } },CancellationToken.None);
        Check(single.First==123 && single.Last==123 && single.Counts.Sum()==1 &&
            single.BucketBounds(0)==(123UL,123UL),"single-time density");
        var none=DensitySeries.Build(Array.Empty<DiagnosticEvent>(),CancellationToken.None);
        Check(none.Counts.Sum()==0 && none.BucketBounds(0) is null,"empty density");
        Check(density.Index(0)==0 && density.Index(ulong.MaxValue)==95 && density.Counts.Sum()==2,"density unsigned boundaries");
        Check(density.BucketBounds(0)?.First==0 && density.BucketBounds(95)?.Last==ulong.MaxValue,"density full-range bucket edges");
        var shortDensity=DensitySeries.Build(new[] {data.Events[0] with { UnixMs=123 },data.Events[1] with { UnixMs=124 }},CancellationToken.None);
        Check(shortDensity.BucketBounds(shortDensity.Index(123))==(123UL,123UL) &&
            shortDensity.BucketBounds(shortDensity.Index(124))==(124UL,124UL),"density exact short bucket bounds");
        Check(shortDensity.BucketBounds(1) is null && shortDensity.Tick(123)!=shortDensity.Tick(124),"density empty bins and distinct millisecond labels");
        var crossDay=DensitySeries.Build(new[] {data.Events[0] with { UnixMs=86399999 },data.Events[1] with { UnixMs=86400000 }},CancellationToken.None);
        Check(crossDay.Tick(86399999).StartsWith("01-01") && crossDay.Tick(86400000).StartsWith("01-02"),"density date rollover labels");
        Check(data.Events[0].Raw==e[..e.IndexOf('\n')],"raw event preserves original bytes");
        Check(data.Events[0].GetHashCode()==(data.Events[0] with { Source="different raw text" }).GetHashCode(),
            "event hashing is independent of raw payload size");
        var severityDensity=DensitySeries.Build(new[] { data.Events[0] with { Level="Warn",UnixMs=0 },
            data.Events[1] with { Level="Error",UnixMs=100 } },CancellationToken.None);
        Check(severityDensity.Severity[0]==2 && severityDensity.Severity[95]==3,"density severity buckets");
        DiagnosticTests(data);
        Reject(()=>DensitySeries.Build(extremes,new CancellationToken(true)),"density cancellation");
        Reject(()=>ReportData.Load(m,t,e,s,new CancellationToken(true)),"cancelled load");
        Reject(()=>ReportData.Load(m,t,e[..^1],s),"truncation");
        int firstEnd=e.IndexOf('\n');
        using (var first=JsonDocument.Parse(e[..firstEnd]))
        {
            string reordered="{"+string.Join(",",first.RootElement.EnumerateObject().Reverse()
                .Select(p=>JsonSerializer.Serialize(p.Name)+":"+p.Value.GetRawText()))+"}"+e[firstEnd..];
            reordered=reordered.Replace("\"session\":","\"sess\\u0069on\":",StringComparison.Ordinal);
            var decoded=ReportData.Load(Manifest(t,reordered,s),t,reordered,s);
            Check(decoded.Events[0].Value==long.MinValue && decoded.Events[0].Session==data.Events[0].Session,
                "reordered fields and escaped property names");
        }
        foreach(var (name,change) in new (string,Func<string,string>)[] {
            ("duplicate",x=>x.Replace("\"code\":","\"code\":1,\"code\":",StringComparison.Ordinal)),
            ("unknown",x=>x.Replace("\"code\":","\"unexpected\":1,\"code\":",StringComparison.Ordinal)),
            ("overflow",x=>x.Replace("\"value\":-9223372036854775808","\"value\":9223372036854775808",StringComparison.Ordinal)),
            ("float",x=>x.Replace("\"code\":100","\"code\":1.5",StringComparison.Ordinal)),
            ("exponent",x=>x.Replace("\"value\":-9223372036854775808","\"value\":1e0",StringComparison.Ordinal)),
            ("nested",x=>x.Replace("\"value\":-9223372036854775808","\"value\":{}",StringComparison.Ordinal)),
            ("enum",x=>x.Replace("\"Warn\"","\"Unknown\"",StringComparison.Ordinal)),
            ("label",x=>x.Replace("sample-desktop","<script>",StringComparison.Ordinal)),
            ("ordinal",x=>x.Replace("\"ordinal\":1,","\"ordinal\":0,",StringComparison.Ordinal)),
            ("schema",x=>x.Replace("\"kind\":","\"schema\":2,\"kind\":",StringComparison.Ordinal)) })
        {
            string mutated=change(e);
            if(mutated==e) throw new InvalidOperationException(name+" mutation was not applied.");
            Reject(()=>ReportData.Load(Manifest(t,mutated,s),t,mutated,s),name+" with matching hashes");
        }
        var rng=new Random(47291);
        for(int i=0;i<100;i++)
        {
            int at=rng.Next(e.IndexOf('\n')); char[] chars=e.ToCharArray(); chars[at]='\0'; string mutated=new(chars);
            try { ReportData.Load(Manifest(t,mutated,s),t,mutated,s); throw new Exception("Fuzz accepted NUL"); }
            catch(InvalidDataException) { }
        }
        Check(true,"fixed seed 47291 structured fuzz 100");
        Reject(()=>ReportData.Load(Manifest(t+"x",e,s),t+"x",e,s),"timeline mismatch");
        Reject(()=>ReportData.Load(Manifest(t,e,"{}"),t,e,"{}"),"missing statistics");
        string empty=Manifest("","","{\"accepted\":0,\"dropped\":0,\"rejected\":0,\"persisted\":0,\"overwritten\":0,\"recovered\":0,\"corrupt\":0,\"synced\":0}");
        Check(ReportData.Load(empty,"","","{\"accepted\":0,\"dropped\":0,\"rejected\":0,\"persisted\":0,\"overwritten\":0,\"recovered\":0,\"corrupt\":0,\"synced\":0}").Events.Count==0,"empty report");
        string corrupt=Path.Combine(root,"truncated.zip");
        File.WriteAllBytes(corrupt,File.ReadAllBytes(bundle)[..32]);
        Reject(()=>{using var _=new BundleInspection(corrupt);},"native truncated archive");
        string existing=Path.Combine(root,"existing.zip"); File.WriteAllText(existing,"sentinel");
        string store=Path.Combine(root,"export-store-"+Guid.NewGuid().ToString("N"));
        try
        {
            using var recorder=new Recorder(store,"test-app","1");
            Check(recorder.Emit(EventKind.Event,Level.Info,1,42)==Status.Ok,"emit");
            using var snap=recorder.Snapshot(30000);
            Reject(()=>{using var _=snap.Approve("wrong");},"digest mismatch");
            using var approved=snap.Approve(snap.Digest);
            Reject(()=>approved.Export(existing),"no clobber");
            Check(File.ReadAllText(existing)=="sentinel","existing file preserved");
            Reject(()=>approved.Export(Path.Combine(root,"missing","out.zip")),"unwritable destination");
            Parallel.For(0,4,_=> { for(int j=0;j<100;j++) recorder.Emit(EventKind.Event,Level.Info,2,j); });
            Check(snap.Digest==Hash(snap.Manifest),"immutable snapshot during concurrent recording");
            recorder.Shutdown(30000);
        }
        finally { if(Directory.Exists(store)) Directory.Delete(store,true); }
    }
    static void DiagnosticTests(ReportData data)
    {
        const string example="""
        {"schema":"contextspool.codes/1","app_id":"sample-desktop","app_version":"1.4.0",
         "entries":[{"code":120,"name":"Connection timeout","description":"Synthetic example only."}]}
        """;
        static EventDictionary Parse(string s) => EventDictionary.Load(new MemoryStream(Encoding.UTF8.GetBytes(s)));
        var dict=Parse(example);
        var original=data.Events[0] with { Code=120 };
        string raw=original.Raw;
        Check(dict.Resolve(original)?.Name=="Connection timeout" && original.Raw==raw,"scoped dictionary preserves raw source");
        Check(dict.Resolve(original with { AppId="other" }) is null &&
            dict.Resolve(original with { AppVersion="other" }) is null &&
            dict.Resolve(original with { Code=121 }) is null,"dictionary unknown and scope");
        foreach(var (name,value) in new[] {
            ("malformed","{"),("oversized",new string(' ',EventDictionary.MaxBytes+1)),
            ("duplicate code",example.Replace("]}",",{\"code\":120,\"name\":\"Other\",\"description\":\"Conflict\"}]}")),
            ("duplicate property",example.Replace("\"code\":120","\"code\":120,\"code\":121")),
            ("overflow",example.Replace("120","4294967296")),("fraction",example.Replace("120","1.5")),
            ("zero",example.Replace("120","0")),
            ("format character",example.Replace("Connection timeout","Connection\\u202Etimeout")),
            ("unknown field",example.Replace("\"code\":120","\"url\":\"https://invalid\",\"code\":120")),
            ("wrong schema",example.Replace("codes/1","codes/2")) })
            Reject(()=>Parse(value),"dictionary "+name);
        Reject(()=>EventDictionary.LoadLocal("relative.json"),"dictionary relative path rejected");
        Reject(()=>EventDictionary.LoadLocal(@"\\server\share\codes.json"),"dictionary UNC path rejected");
        string local=Path.Combine(Path.GetTempPath(),"cs-dictionary-"+Guid.NewGuid().ToString("N")+".json");
        string oversized=local+".large";
        try
        {
            File.WriteAllText(local,example);
            Check(EventDictionary.LoadLocal(local).Resolve(original)?.Name=="Connection timeout","local dictionary anchored read");
            File.WriteAllText(oversized,new string(' ',EventDictionary.MaxBytes+1));
            Reject(()=>EventDictionary.LoadLocal(oversized),"local dictionary size bound");
        }
        finally { File.Delete(local); File.Delete(oversized); }
        Check(new DiagnosticFilter(Search:"-9223372036854775808").Matches(original with { Value=long.MinValue }) &&
            new DiagnosticFilter(Search:"18446744073709551615").Matches(original with { Value=long.MaxValue })==false &&
            new DiagnosticFilter(Search:"9223372036854775807").Matches(original with { Value=long.MaxValue }) &&
            new DiagnosticFilter(Search:"4294967295").Matches(original with { Code=uint.MaxValue }),
            "allocation-free search retains exact integer boundaries");
        Check(LocalFiles.RequireDirectory(Path.GetTempPath().Replace('\\','/'))==Path.GetFullPath(Path.GetTempPath()),
            "shell directory normalized");
        Reject(()=>LocalFiles.RequireDirectory("relative"),"relative shell directory rejected");
        var f=new DiagnosticFilter(SeveritySet.Critical,Code:120,MinValue:long.MinValue,MaxValue:long.MaxValue,
            FromUtcMs:0,ToUtcMs:ulong.MaxValue,Search:"Connection timeout",SearchDictionary:true);
        var critical=original with { Level="Fatal",Value=long.MinValue,UnixMs=ulong.MaxValue };
        Check(f.Matches(critical,dict) && !f.Matches(critical with { Level="Warn" },dict) &&
            !f.Matches(critical,null),"combined exact filters and optional label search");
        Check(!new DiagnosticFilter(MinValue:0).Matches(critical) &&
            new DiagnosticFilter(MinValue:long.MaxValue).Matches(critical with { Value=long.MaxValue }),
            "signed filter endpoints");
        Check(DiagnosticFilter.TryUtc("1970-01-01T00:00:00Z",out ulong epoch) && epoch==0 &&
            !DiagnosticFilter.TryUtc("1970-01-01T00:00:00",out _) &&
            !DiagnosticFilter.TryUtc("1969-12-31T23:59:59Z",out _) &&
            !DiagnosticFilter.TryUtc("2026-01-01T00:00:00.0001Z",out _),"UTC bounds and precision");
        var rows=new[] {
            original with { Ordinal=1,UnixMs=10,Session="a",Level="Info" },
            original with { Ordinal=2,UnixMs=20,Session="a",Level="Error" },
            original with { Ordinal=3,UnixMs=20,Session="b",Level="Fatal" },
            original with { Ordinal=4,UnixMs=30,Session="b",Level="Info" } };
        var nav=new FailureNavigator(rows.Reverse());
        Check(nav.Find(rows[1],1)?.Ordinal==3 && nav.Find(rows[2],-1)?.Ordinal==2 &&
            nav.Find(null,0)?.Ordinal==3,"failure navigation across sessions and timestamp ties");
        Check(nav.Context(rows[1],50).Select(x=>x.Ordinal).SequenceEqual(new ulong[] {1,2}) &&
            nav.Context(rows[2],1).Select(x=>x.Ordinal).SequenceEqual(new ulong[] {3,4}),"context respects session boundaries");
        var interleaved=Enumerable.Range(0,301).Select(i=>original with {
            Ordinal=(ulong)(i+1),UnixMs=(ulong)(i/2),Session=i%2==0?"a":"b",
            Level=i%17==0?"Fatal":"Info",Value=i }).ToArray();
        var mixed=new FailureNavigator(interleaved.Reverse());
        foreach(string session in new[] { "a","b" })
        foreach(int radius in new[] { 0,2,5,10,25,50,100 })
        {
            var scope=interleaved.Where(e=>e.Session==session).OrderBy(e=>e.UnixMs).ThenBy(e=>e.Ordinal).ToArray();
            foreach(int at in new[] { 0,1,scope.Length/2,scope.Length-2,scope.Length-1 })
            {
                int n=Math.Clamp(radius,0,50),start=Math.Max(0,at-n),end=Math.Min(scope.Length,at+n+1);
                Check(mixed.Context(scope[at],radius).Select(e=>e.Ordinal).SequenceEqual(scope[start..end].Select(e=>e.Ordinal)),
                    $"interleaved context {session} radius {radius} position {at}");
            }
        }
        Check(mixed.Context(original with { Ordinal=9999,UnixMs=9999 },5).Count==0,"unknown focal has no context");
        Check(mixed.Find(interleaved[0],-1) is null && mixed.Find(interleaved[289],1) is null &&
            mixed.Find(null,1)?.Ordinal==1,"failure navigation endpoints");
        Reject(()=>new FailureNavigator(interleaved,new CancellationToken(true)),"navigator cancellation");
        var insights=DiagnosticInsights.Build(data,null,CancellationToken.None);
        Check(insights.Density.Counts.Sum()==data.Events.Count && insights.RecentCritical.All(x=>x.Level is "Error" or "Fatal") &&
            insights.Frequent.All(x=>x.Level is "Warn" or "Error" or "Fatal"),"insights derived from validated events");
        var scoped=DiagnosticInsights.Build(data,data.Sessions[0],CancellationToken.None);
        Check(scoped.Total==data.Events.Count(e=>e.Session==data.Sessions[0]) &&
            scoped.Density.Counts.Sum()==scoped.Total && scoped.LevelCounts.Values.Sum()==scoped.Total,
            "scoped insights and density counts");
        var missing=DiagnosticInsights.Build(data,"absent",CancellationToken.None);
        Check(missing.Total==0 && missing.First is null && missing.BusiestBucket is null &&
            missing.Density.Counts.Sum()==0,"empty scoped insights");
        var maxTime=DensitySeries.BuildScoped(new[] { original with { UnixMs=ulong.MaxValue } },original.Session,CancellationToken.None);
        Check(maxTime.First==ulong.MaxValue && maxTime.Counts.Sum()==1,"scoped maximum timestamp");
    }
    static int Main(string[] args)
    {
        try
        {
            if(args.Length==2 && args[0]=="--presentation") { Presentation(Path.GetFullPath(args[1])); return 0; }
            if(args.Length==2 && args[0] is "--fixture-empty" or "--fixture-single")
            { Fixture(Path.GetFullPath(args[1]),false,args[0]=="--fixture-empty"?0:1); return 0; }
            if(args.Length>=2 && args[0]=="--fixture") { Fixture(Path.GetFullPath(args[1]),args.Contains("--maximum")); return 0; }
            if(args.Length!=2 || args[0]!="--test") { Console.Error.WriteLine("--fixture <absolute-zip> [--maximum] | --test <evidence-json>"); return 2; }
            string root=Path.Combine(Path.GetTempPath(),"contextspool-qualification-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var sw=Stopwatch.StartNew();
            try { Tests(root); }
            finally
            {
                File.WriteAllText(args[1],JsonSerializer.Serialize(new { elapsedMs=sw.ElapsedMilliseconds,results=Results },
                    new JsonSerializerOptions { WriteIndented=true }));
                Directory.Delete(root,true);
            }
            Console.WriteLine($"Passed {Results.Count} checks."); return 0;
        }
        catch(Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
