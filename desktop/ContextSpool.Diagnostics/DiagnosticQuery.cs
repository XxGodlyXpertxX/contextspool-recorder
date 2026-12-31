using System.Globalization;

namespace ContextSpool.Diagnostics;

[Flags]
public enum SeveritySet { None=0, Trace=1, Info=2, Warn=4, Error=8, Fatal=16, Critical=Error|Fatal, All=31 }

/// <summary>Inclusive bounds. All comparisons retain the source integer types.</summary>
public sealed record DiagnosticFilter(SeveritySet Levels=SeveritySet.All,string? Kind=null,uint? Code=null,
    long? MinValue=null,long? MaxValue=null,ulong? FromUtcMs=null,ulong? ToUtcMs=null,
    string? Session=null,string Search="",bool SearchDictionary=false)
{
    public static SeveritySet Level(string level) => level switch {
        "Trace"=>SeveritySet.Trace,"Info"=>SeveritySet.Info,"Warn"=>SeveritySet.Warn,
        "Error"=>SeveritySet.Error,"Fatal"=>SeveritySet.Fatal,_=>SeveritySet.None };
    public bool Matches(DiagnosticEvent e,EventDictionary? dictionary=null)
        => MatchesFields(EventFields.From(e),dictionary);
    internal bool MatchesFields(EventFields e,EventDictionary? dictionary)
    {
        if((Levels & Level(e.Level))==0 || (Kind is not null && e.Kind!=Kind) ||
            (Session is not null && e.Session!=Session) || (Code.HasValue && e.Code!=Code) ||
            (MinValue.HasValue && e.Value<MinValue) || (MaxValue.HasValue && e.Value>MaxValue) ||
            (FromUtcMs.HasValue && e.UnixMs<FromUtcMs) || (ToUtcMs.HasValue && e.UnixMs>ToUtcMs)) return false;
        if(string.IsNullOrEmpty(Search)) return true;
        bool Has(string s)=>s.Contains(Search,StringComparison.OrdinalIgnoreCase);
        // Format exact integers on the stack. Large searches otherwise allocate
        // two strings per event, including for queries that match no rows.
        Span<char> number=stackalloc char[20];
        bool numeric=e.Code.TryFormat(number,out int codeLength,provider:CultureInfo.InvariantCulture) &&
            number[..codeLength].Contains(Search.AsSpan(),StringComparison.OrdinalIgnoreCase);
        if(!numeric && e.Value.TryFormat(number,out int valueLength,provider:CultureInfo.InvariantCulture))
            numeric=number[..valueLength].Contains(Search.AsSpan(),StringComparison.OrdinalIgnoreCase);
        return numeric || Has(e.AppId) || Has(e.AppVersion) ||
            Has(e.Session) || Has(e.Kind) || Has(e.Level) ||
            (SearchDictionary && dictionary?.Resolve(e.AppId,e.AppVersion,e.Code) is { } meaning && Has(meaning.Name));
    }
    public static bool TryUtc(string text,out ulong ms)
    {
        ms=0;
        // Require an explicit UTC offset; local time must never be inferred.
        if(!(text.EndsWith("Z",StringComparison.Ordinal) || text.EndsWith("+00:00",StringComparison.Ordinal)) ||
            !DateTimeOffset.TryParse(text,CultureInfo.InvariantCulture,DateTimeStyles.None,out var t) ||
            t.Offset!=TimeSpan.Zero || t.ToUnixTimeMilliseconds()<0 || t.Ticks%TimeSpan.TicksPerMillisecond!=0) return false;
        ms=(ulong)t.ToUnixTimeMilliseconds(); return true;
    }
    public static bool TryValue(string text,out long value) =>
        long.TryParse(text,NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out value);
}

public sealed record CodeFrequency(string Level,uint Code,int Count);
public sealed record DiagnosticInsights(IReadOnlyList<CodeFrequency> Frequent,
    IReadOnlyList<DiagnosticEvent> RecentCritical,ulong? First,ulong? Last,DensitySeries Density,int? BusiestBucket,
    IReadOnlyDictionary<string,int> LevelCounts,int Total)
{
    public static DiagnosticInsights Build(ReportData data,string? session,CancellationToken token)
    {
        var levels=new Dictionary<string,int>(StringComparer.Ordinal);
        int total=0;
        var counts=new Dictionary<(string,uint),int>();
        var critical=new List<DiagnosticEvent>();
        for(int i=0;i<data.Events.Count;i++)
        {
            if((i&1023)==0) token.ThrowIfCancellationRequested();
            var e=data.FieldsAt(i); if(session is not null && e.Session!=session) continue;
            total++; levels[e.Level]=levels.GetValueOrDefault(e.Level)+1;
            if(e.Level is "Warn" or "Error" or "Fatal")
                counts[(e.Level,e.Code)]=counts.GetValueOrDefault((e.Level,e.Code))+1;
            if(e.Level is "Error" or "Fatal")
            {
                critical.Add(data.Events[i]);
                critical.Sort(Chronological);
                if(critical.Count>5) critical.RemoveAt(0);
            }
        }
        var density=DensitySeries.BuildScoped(data.Events,session,token);
        int? busiest=total==0?null:Array.IndexOf(density.Counts,density.Counts.Max());
        return new(counts.GroupBy(p=>p.Key.Item1).OrderBy(g=>g.Key,StringComparer.Ordinal)
            .SelectMany(g=>g.OrderByDescending(p=>p.Value).ThenBy(p=>p.Key.Item2).Take(4))
            .Select(p=>new CodeFrequency(p.Key.Item1,p.Key.Item2,p.Value)).ToArray(),
            critical.OrderByDescending(e=>e.UnixMs).ThenByDescending(e=>e.Ordinal).ToArray(),
            total==0?null:density.First,total==0?null:density.Last,density,busiest,levels,total);
    }
    internal static int Chronological(DiagnosticEvent a,DiagnosticEvent b)
    {
        int c=a.UnixMs.CompareTo(b.UnixMs); return c!=0?c:a.Ordinal.CompareTo(b.Ordinal);
    }
}

/// <summary>Chronological navigation over recorded events, with context restricted to the focal session.</summary>
public sealed class FailureNavigator
{
    readonly DiagnosticEvent[] ordered;
    public FailureNavigator(IEnumerable<DiagnosticEvent> events,CancellationToken token=default)
    {
        token.ThrowIfCancellationRequested();
        // Sort references in place. The source is not guaranteed to be chronological.
        ordered=events.ToArray();
        token.ThrowIfCancellationRequested();
        Array.Sort(ordered,DiagnosticInsights.Chronological);
        token.ThrowIfCancellationRequested();
    }
    int LowerBound(DiagnosticEvent item)
    {
        int lo=0,hi=ordered.Length;
        while(lo<hi)
        {
            int mid=lo+(hi-lo)/2;
            if(DiagnosticInsights.Chronological(ordered[mid],item)<0) lo=mid+1; else hi=mid;
        }
        return lo;
    }
    public DiagnosticEvent? Find(DiagnosticEvent? from,int direction)
    {
        if(direction==0 || (direction<0 && from is null))
        {
            for(int i=ordered.Length-1;i>=0;i--) if(ordered[i].Level is "Error" or "Fatal") return ordered[i];
        }
        else if(direction>0)
        {
            int i=from is null?0:LowerBound(from);
            if(from is not null && i<ordered.Length && DiagnosticInsights.Chronological(ordered[i],from)==0) i++;
            for(;i<ordered.Length;i++) if(ordered[i].Level is "Error" or "Fatal") return ordered[i];
        }
        else if(from is not null)
            for(int i=LowerBound(from)-1;i>=0;i--) if(ordered[i].Level is "Error" or "Fatal") return ordered[i];
        return null;
    }
    public IReadOnlyList<DiagnosticEvent> Context(DiagnosticEvent focal,int radius)
    {
        radius=Math.Clamp(radius,0,50);
        int index=LowerBound(focal);
        if(index>=ordered.Length || ordered[index].Ordinal!=focal.Ordinal || ordered[index].Session!=focal.Session)
            return Array.Empty<DiagnosticEvent>();
        var rows=new List<DiagnosticEvent>(2*radius+1);
        for(int i=index-1;i>=0 && rows.Count<radius;i--)
            if(ordered[i].Session==focal.Session) rows.Add(ordered[i]);
        rows.Reverse(); rows.Add(ordered[index]);
        int limit=rows.Count+radius;
        for(int i=index+1;i<ordered.Length && rows.Count<limit;i++)
            if(ordered[i].Session==focal.Session) rows.Add(ordered[i]);
        return rows;
    }
}
