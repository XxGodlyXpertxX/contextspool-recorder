using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ContextSpool.Diagnostics;

// Fixed-size managed chunks avoid large-object-heap fragmentation during
// replacement. Only the final chunk may be short. Rows retain the event
// source alone, and text is decoded only for an explicitly requested page.
public sealed class ReportBytes
{
    const int Size=65536;
    readonly byte[][] chunks;
    internal int Length { get; }
    internal IEnumerable<byte[]> Chunks => chunks;
    internal ReportBytes(byte[][] chunks)
    { this.chunks=chunks; Length=chunks.Sum(c=>c.Length); }
    internal static ReportBytes FromString(string value,CancellationToken token)
    {
        var chunks=new List<byte[]>();
        for(int pos=0;pos<value.Length;pos+=Size)
        {
            token.ThrowIfCancellationRequested();
            var part=value.AsSpan(pos,Math.Min(Size,value.Length-pos));
            foreach(char c in part) if(c>127) throw new InvalidDataException("Non-ASCII payload.");
            byte[] bytes=new byte[part.Length]; Encoding.ASCII.GetBytes(part,bytes); chunks.Add(bytes);
        }
        return new(chunks.ToArray());
    }
    internal byte this[int index] => chunks[index>>16][index&65535];
    internal int Find(byte value,int start)
    {
        for(int pos=start;pos<Length;)
        {
            int chunk=pos>>16, local=pos&65535;
            int n=chunks[chunk].AsSpan(local).IndexOf(value);
            if(n>=0) return pos+n;
            pos+=chunks[chunk].Length-local;
        }
        return -1;
    }
    internal int LastNewlineBefore(int end)
    {
        for(int pos=end-1;pos>=0;)
        {
            int chunk=pos>>16, local=pos&65535;
            int n=chunks[chunk].AsSpan(0,local+1).LastIndexOf((byte)'\n');
            if(n>=0) return (chunk<<16)+n;
            pos=(chunk<<16)-1;
        }
        return -1;
    }
    internal void CopyTo(int offset,Span<byte> target)
    {
        while(!target.IsEmpty)
        {
            int chunk=offset>>16, local=offset&65535;
            int n=Math.Min(target.Length,chunks[chunk].Length-local);
            chunks[chunk].AsSpan(local,n).CopyTo(target); target=target[n..]; offset+=n;
        }
    }
    internal string Read(int offset,int length) => string.Create(length,(Source:this,Offset:offset),
        static (chars,state)=> { for(int i=0;i<chars.Length;i++) chars[i]=(char)state.Source[state.Offset+i]; });
    internal int Newlines() => chunks.Sum(c=>c.AsSpan().Count((byte)'\n'));
}

public sealed class ReportPayload
{
    internal readonly ReportBytes Events;
    internal readonly ReportBytes? Timeline;
    internal readonly string Manifest, Statistics;
    internal ReportPayload(string manifest,ReportBytes? timeline,ReportBytes events,string statistics)
    { Manifest=manifest; Timeline=timeline; Events=events; Statistics=statistics; }
    public static ReportPayload Read(ContextSpool.BundleInspection bundle,CancellationToken token=default)
    {
        token.ThrowIfCancellationRequested(); string manifest=bundle.Manifest;
        // Native inspection verifies the original timeline against the events
        // and manifest. Recreate its canonical bytes lazily, checking the
        // digest again in Load, instead of retaining a second full payload.
        token.ThrowIfCancellationRequested(); var events=new ReportBytes(bundle.ReadEventsChunks(token));
        token.ThrowIfCancellationRequested(); return new(manifest,null,events,bundle.StatisticsJson);
    }
}

public sealed record DiagnosticEvent(string Session, ulong Sequence, ulong Ordinal, ulong MonotonicNs,
    ulong UnixMs, string AppId, string AppVersion, string Kind, string Level, uint Code, long Value,
    string? Source=null,int SourceOffset=0,int SourceLength=0,ReportBytes? Bytes=null)
{
    // The shared raw payload can be very large. Never hash it per displayed row.
    public override int GetHashCode() => Ordinal.GetHashCode();
    public string TimeLabel => UnixMs <= 253402300799999UL
        ? DateTimeOffset.FromUnixTimeMilliseconds((long)UnixMs).UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture)
        : UnixMs.ToString(CultureInfo.InvariantCulture) + " ms";
    public string CodeLabel => Code.ToString(CultureInfo.InvariantCulture);
    public string ValueLabel => Value.ToString(CultureInfo.InvariantCulture);
    public override string ToString() => $"{TimeLabel} UTC, {Level}, {Kind}, code {CodeLabel}, value {ValueLabel}";
    public string Raw => Bytes is not null ? Bytes.Read(SourceOffset,SourceLength) : Source is not null ? Source.Substring(SourceOffset,SourceLength) : JsonSerializer.Serialize(new { session=Session, sequence=Sequence, ordinal=Ordinal,
        monotonic_ns=MonotonicNs, unix_ms=UnixMs, app_id=AppId, app_version=AppVersion,
        kind=Kind, level=Level, code=Code, value=Value }, new JsonSerializerOptions { WriteIndented=true });
}

// Store validated fields in bounded arrays. The public event record is created
// only when a consumer requests a row, keeping large reports compact while
// preserving the existing IReadOnlyList and record APIs.
internal readonly record struct EventFields(string Session, ulong Sequence, ulong Ordinal,
    ulong MonotonicNs, ulong UnixMs, string AppId, string AppVersion, string Kind,
    string Level, uint Code, long Value, int Offset, int Length)
{
    internal DiagnosticEvent Materialize(ReportBytes source) => new(Session,Sequence,Ordinal,
        MonotonicNs,UnixMs,AppId,AppVersion,Kind,Level,Code,Value,null,Offset,Length,source);
    internal static EventFields From(DiagnosticEvent e) => new(e.Session,e.Sequence,e.Ordinal,
        e.MonotonicNs,e.UnixMs,e.AppId,e.AppVersion,e.Kind,e.Level,e.Code,e.Value,e.SourceOffset,e.SourceLength);
}

internal sealed class EventIndex : IReadOnlyList<DiagnosticEvent>, System.Collections.IList
{
    const int BlockSize=512;
    readonly EventFields[][] blocks;
    readonly ReportBytes source;
    // WPF item peers need stable row instances while realizing nearby items.
    // A bounded cache avoids retaining a public object for every event.
    readonly DiagnosticEvent?[] cache=new DiagnosticEvent?[1024];
    public int Count { get; private set; }
    internal EventIndex(int capacity,ReportBytes source)
    {
        this.source=source;
        blocks=new EventFields[(capacity+BlockSize-1)/BlockSize][];
        for(int i=0;i<blocks.Length;i++) blocks[i]=new EventFields[Math.Min(BlockSize,capacity-i*BlockSize)];
    }
    internal void Add(EventFields row) { blocks[Count/BlockSize][Count%BlockSize]=row; Count++; }
    internal EventFields FieldsAt(int index)
    {
        if((uint)index>=(uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
        return blocks[index/BlockSize][index%BlockSize];
    }
    public DiagnosticEvent this[int index]
    {
        get
        {
            var row=FieldsAt(index); int slot=index%cache.Length;
            lock(cache)
            {
                var existing=cache[slot];
                if(existing is not null && existing.SourceOffset==row.Offset) return existing;
                return cache[slot]=row.Materialize(source);
            }
        }
    }
    public IEnumerator<DiagnosticEvent> GetEnumerator() { for(int i=0;i<Count;i++) yield return this[i]; }
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    int System.Collections.IList.IndexOf(object? value)
    {
        if(value is not DiagnosticEvent e || !ReferenceEquals(e.Bytes,source)) return -1;
        int lo=0,hi=Count-1;
        while(lo<=hi)
        {
            int mid=lo+(hi-lo)/2; var row=FieldsAt(mid);
            if(row.Ordinal<e.Ordinal) lo=mid+1;
            else if(row.Ordinal>e.Ordinal) hi=mid-1;
            else return row.Offset==e.SourceOffset && this[mid].Equals(e) ? mid : -1;
        }
        return -1;
    }
    bool System.Collections.IList.Contains(object? value) => ((System.Collections.IList)this).IndexOf(value)>=0;
    object? System.Collections.IList.this[int index] { get=>this[index]; set=>throw new NotSupportedException(); }
    bool System.Collections.IList.IsReadOnly => true;
    bool System.Collections.IList.IsFixedSize => true;
    int System.Collections.IList.Add(object? value) => throw new NotSupportedException();
    void System.Collections.IList.Clear() => throw new NotSupportedException();
    void System.Collections.IList.Insert(int index,object? value) => throw new NotSupportedException();
    void System.Collections.IList.Remove(object? value) => throw new NotSupportedException();
    void System.Collections.IList.RemoveAt(int index) => throw new NotSupportedException();
    bool System.Collections.ICollection.IsSynchronized => false;
    object System.Collections.ICollection.SyncRoot => this;
    void System.Collections.ICollection.CopyTo(Array array,int index)
    { for(int i=0;i<Count;i++) array.SetValue(this[i],index+i); }
}

public sealed record ReportStatistics(ulong Accepted, ulong Dropped, ulong Rejected, ulong Persisted,
    ulong Overwritten, ulong Recovered, ulong Corrupt, ulong Synced);
public sealed record SessionSummary(string Id,int Count,ulong FirstUnixMs,ulong LastUnixMs);

/// <summary>Equal-width UTC time buckets, calculated with integer arithmetic.</summary>
public sealed record DensitySeries(ulong First,ulong Last,int[] Counts,int[] Severity)
{
    public int Index(ulong timestamp)
    {
        UInt128 span=(UInt128)Last-First+1;
        return Math.Min(Counts.Length-1,(int)(((UInt128)Math.Clamp(timestamp,First,Last)-First)*(uint)Counts.Length/span));
    }
    public (ulong First,ulong Last)? BucketBounds(int index)
    {
        if(index<0 || index>=Counts.Length) throw new ArgumentOutOfRangeException(nameof(index));
        if(Counts.All(n=>n==0)) return null;
        UInt128 span=(UInt128)Last-First+1, n=(uint)Counts.Length;
        UInt128 start=((UInt128)(uint)index*span+n-1)/n;
        UInt128 end=((UInt128)(uint)(index+1)*span+n-1)/n;
        if(start==end) return null;
        return ((ulong)((UInt128)First+start),(ulong)((UInt128)First+end-1));
    }
    public string Tick(ulong ms)
    {
        if(Last>253402300799999UL || ms>253402300799999UL)
            return ms.ToString(CultureInfo.InvariantCulture)+" ms";
        var timestamp=DateTimeOffset.FromUnixTimeMilliseconds((long)ms).UtcDateTime;
        var start=DateTimeOffset.FromUnixTimeMilliseconds((long)First).UtcDateTime;
        var end=DateTimeOffset.FromUnixTimeMilliseconds((long)Last).UtcDateTime;
        string format=start.Date!=end.Date?(Last-First<60000?"MM-dd HH:mm:ss.fff":"MM-dd HH:mm:ss"):(Last-First<60000?"HH:mm:ss.fff":"HH:mm:ss");
        return timestamp.ToString(format,CultureInfo.InvariantCulture);
    }
    public static DensitySeries Build(IReadOnlyList<DiagnosticEvent> events,CancellationToken token)
        => BuildScoped(events,null,token);
    public static DensitySeries BuildScoped(IReadOnlyList<DiagnosticEvent> events,string? session,CancellationToken token)
    {
        if(events.Count==0) return new(0,0,new int[96],new int[96]);
        EventFields Fields(int i) => events is EventIndex index ? index.FieldsAt(i) : EventFields.From(events[i]);
        ulong first=ulong.MaxValue,last=0; bool found=false;
        for(int i=0;i<events.Count;i++)
        {
            if((i&1023)==0) token.ThrowIfCancellationRequested();
            var e=Fields(i);
            if(session is not null && e.Session!=session) continue;
            found=true; first=Math.Min(first,e.UnixMs); last=Math.Max(last,e.UnixMs);
        }
        if(!found)
            return new(0,0,new int[96],new int[96]);
        var series=new DensitySeries(first,last,new int[96],new int[96]);
        for(int i=0;i<events.Count;i++)
        {
            if((i&1023)==0) token.ThrowIfCancellationRequested();
            var e=Fields(i);
            if(session is not null && e.Session!=session) continue;
            int bucket=series.Index(e.UnixMs);
            series.Counts[bucket]++;
            int severity=e.Level switch { "Info"=>1,"Warn"=>2,"Error"=>3,"Fatal"=>4,_=>0 };
            series.Severity[bucket]=Math.Max(series.Severity[bucket],severity);
        }
        return series;
    }
    public static string Time(ulong ms) => ms<=253402300799999UL
        ? DateTimeOffset.FromUnixTimeMilliseconds((long)ms).UtcDateTime.ToString("HH:mm:ss.fff",CultureInfo.InvariantCulture)
        : ms.ToString(CultureInfo.InvariantCulture)+" ms";
}

/// <summary>Validated, bounded presentation data. Integer values retain their full 64-bit precision.</summary>
public sealed class ReportData
{
    public const int MaxEvents = (32 * 1024 * 1024) / 168;
    public IReadOnlyList<DiagnosticEvent> Events { get; }
    internal EventFields FieldsAt(int index) => ((EventIndex)Events).FieldsAt(index);
    /// <summary>Tests a validated row without materializing a public event record.</summary>
    public bool Matches(int index,DiagnosticFilter filter,EventDictionary? dictionary=null) =>
        filter.MatchesFields(FieldsAt(index),dictionary);
    public IReadOnlyList<string> Sessions { get; }
    public IReadOnlyList<SessionSummary> SessionSummaries { get; }
    public IReadOnlyList<string> Applications { get; }
    public IReadOnlyList<string> Versions { get; }
    public int Warnings { get; }
    public int Errors { get; }
    public int Fatals { get; }
    public ReportStatistics Statistics { get; }
    public string ManifestJson { get; }
    public string StatisticsJson { get; }
    readonly ReportPayload payload;
    readonly int[]? timelineOffsets;
    readonly int timelineLength;
    // Compatibility accessors materialize only when explicitly requested.
    public string TimelineText => payload.Timeline is { } t ? t.Read(0,t.Length) : BuildTimeline(0,Events.Count);
    public string EventsJsonLines => payload.Events.Read(0,payload.Events.Length);
    public int PayloadLength(bool timeline) => timeline?timelineLength:payload.Events.Length;
    static string TimelineLine(DiagnosticEvent row) => string.Create(CultureInfo.InvariantCulture,
        $"{row.UnixMs} {row.MonotonicNs} #{row.Sequence} {row.Kind} {row.Level} code={row.Code} value={row.Value} app={row.AppId} version={row.AppVersion} session={row.Session}\n");
    string BuildTimeline(int first,int end)
    {
        var text=new StringBuilder();
        for(int i=first;i<end;i++) text.Append(TimelineLine(Events[i]));
        return text.ToString();
    }
    public (string Text,int End) PayloadPage(bool timeline,int offset,int lines=100)
    {
        if(timeline && payload.Timeline is null)
        {
            if(offset<0 || offset>timelineLength || lines<1) throw new ArgumentOutOfRangeException();
            if(offset==timelineLength) return ("",offset);
            int index=Array.BinarySearch(timelineOffsets!,offset);
            if(index<0) index=~index-1;
            int pageEnd=index+Math.Min(lines,Events.Count-index);
            string text=BuildTimeline(index,pageEnd);
            return (text[(offset-timelineOffsets![index])..],timelineOffsets[pageEnd]);
        }
        var bytes=timeline?payload.Timeline!:payload.Events;
        if(offset<0 || offset>bytes.Length || lines<1) throw new ArgumentOutOfRangeException();
        int end=offset;
        for(int i=0;i<lines && end<bytes.Length;i++) {
            int n=bytes.Find((byte)'\n',end); end=n<0?bytes.Length:n+1;
        }
        return (bytes.Read(offset,end-offset),end);
    }
    public int PreviousPayloadPage(bool timeline,int offset,int lines=100)
    {
        if(timeline && payload.Timeline is null)
        {
            if(offset<0 || offset>timelineLength || lines<1) throw new ArgumentOutOfRangeException();
            int index=Array.BinarySearch(timelineOffsets!,offset);
            if(index<0) index=(~index-1)+1;
            return timelineOffsets![Math.Max(0,index-lines)];
        }
        var bytes=timeline?payload.Timeline!:payload.Events;
        if(offset<0 || offset>bytes.Length || lines<1) throw new ArgumentOutOfRangeException();
        int pos=offset-1;
        for(int i=0;i<lines && pos>0;i++) pos=bytes.LastNewlineBefore(pos);
        return pos<0?0:pos+1;
    }
    public string Digest { get; }
    readonly Lazy<DensitySeries> fullDensity;
    public DensitySeries FullDensity => fullDensity.Value;
    private ReportData(EventIndex events, List<string> sessions, ReportStatistics stats,
        string manifest, string statistics, string digest,ReportPayload payload,int[]? timelineOffsets,int timelineLength)
    {
        Events=events; Sessions=sessions.AsReadOnly(); Statistics=stats;
        fullDensity=new(()=>DensitySeries.Build(Events,CancellationToken.None));
        var apps=new HashSet<string>(StringComparer.Ordinal);
        var versions=new HashSet<string>(StringComparer.Ordinal);
        var summaries=new Dictionary<string,(int Count,ulong First,ulong Last)>(StringComparer.Ordinal);
        int warnings=0,errors=0,fatals=0;
        for(int i=0;i<events.Count;i++)
        {
            var e=events.FieldsAt(i);
            apps.Add(e.AppId); versions.Add(e.AppVersion);
            if(summaries.TryGetValue(e.Session,out var s))
                summaries[e.Session]=(s.Count+1,Math.Min(s.First,e.UnixMs),Math.Max(s.Last,e.UnixMs));
            else summaries.Add(e.Session,(1,e.UnixMs,e.UnixMs));
            if(e.Level=="Warn") warnings++; else if(e.Level=="Error") errors++; else if(e.Level=="Fatal") fatals++;
        }
        Applications=apps.Order(StringComparer.Ordinal).ToArray();
        Versions=versions.Order(StringComparer.Ordinal).ToArray();
        SessionSummaries=sessions.Select(id=> { var s=summaries[id]; return new SessionSummary(id,s.Count,s.First,s.Last); }).ToArray();
        Warnings=warnings; Errors=errors; Fatals=fatals;
        ManifestJson=manifest; StatisticsJson=statistics; Digest=digest;
        this.payload=payload; this.timelineOffsets=timelineOffsets; this.timelineLength=timelineLength;
    }
    private static InvalidDataException Invalid() => new("The report contains invalid or unsupported structured data.");
    private static JsonDocument Parse(string text) =>
        JsonDocument.Parse(text, new JsonDocumentOptions { MaxDepth=5 });
    private static void Shape(JsonElement obj, params string[] names)
    {
        if (obj.ValueKind != JsonValueKind.Object) throw Invalid();
        var seen=new HashSet<string>(StringComparer.Ordinal);
        foreach (var p in obj.EnumerateObject())
            if (!seen.Add(p.Name) || !names.Contains(p.Name, StringComparer.Ordinal)) throw Invalid();
        if (seen.Count!=names.Length) throw Invalid();
    }
    private static string Text(JsonElement obj, string name, int max)
    {
        var p=obj.GetProperty(name);
        if (p.ValueKind!=JsonValueKind.String) throw Invalid();
        var s=p.GetString()!;
        if (s.Length==0 || s.Length>max) throw Invalid();
        return s;
    }
    private static ulong Unsigned(JsonElement obj, string name)
    {
        var p=obj.GetProperty(name);
        if (p.ValueKind!=JsonValueKind.Number || !p.GetRawText().All(char.IsAsciiDigit) || !p.TryGetUInt64(out var n))
            throw Invalid();
        return n;
    }
    private static long Signed(JsonElement obj, string name)
    {
        var p=obj.GetProperty(name);
        var raw=p.GetRawText();
        var digits=raw.StartsWith('-') ? raw[1..] : raw;
        if (p.ValueKind!=JsonValueKind.Number || digits.Length==0 || !digits.All(char.IsAsciiDigit) || !p.TryGetInt64(out var n))
            throw Invalid();
        return n;
    }
    private static bool Label(string s) => s.All(c => char.IsAsciiLetterOrDigit(c) || "._-+".Contains(c));
    // The payload hash check has already established ASCII input. Parse one bounded
    // record without allocating a JsonDocument and its property-name sets per row.
    private static EventFields ReadEvent(ReportBytes source,int offset,int length,Dictionary<string,string> pool)
    {
        Span<byte> line=stackalloc byte[2048];
        source.CopyTo(offset,line[..length]);
        var reader=new Utf8JsonReader(line[..length],new JsonReaderOptions { MaxDepth=4 });
        if(!reader.Read() || reader.TokenType!=JsonTokenType.StartObject) throw Invalid();
        string? session=null,id=null,version=null,kind=null,level=null;
        ulong sequence=0,ordinal=0,mono=0,unix=0,code=0; long value=0;
        int seen=0;
        static ulong U(ref Utf8JsonReader r)
        {
            if(r.TokenType!=JsonTokenType.Number || !r.ValueSpan.AllAsciiDigits() || !r.TryGetUInt64(out var n)) throw Invalid();
            return n;
        }
        static string S(ref Utf8JsonReader r,int max,Dictionary<string,string> pool)
        {
            if(r.TokenType!=JsonTokenType.String) throw Invalid();
            Span<char> chars=stackalloc char[48];
            int length;
            try { length=r.CopyString(chars[..max]); }
            catch(ArgumentException) { throw Invalid(); }
            if(length==0) throw Invalid();
            var value=chars[..length];
            if(pool.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(value,out string? existing)) return existing;
            string s=new(value);
            // Bound the cache even for reports with many distinct labels or sessions.
            if(pool.Count<1024) pool.Add(s,s);
            return s;
        }
        while(reader.Read())
        {
            if(reader.TokenType==JsonTokenType.EndObject)
            {
                if(seen!=2047 || reader.Read()) throw Invalid();
                return new(session!,sequence,ordinal,mono,unix,id!,version!,kind!,level!,(uint)code,value,offset,length);
            }
            if(reader.TokenType!=JsonTokenType.PropertyName) throw Invalid();
            int field=reader.ValueTextEquals("session"u8)?0:reader.ValueTextEquals("sequence"u8)?1:
                reader.ValueTextEquals("ordinal"u8)?2:reader.ValueTextEquals("monotonic_ns"u8)?3:
                reader.ValueTextEquals("unix_ms"u8)?4:reader.ValueTextEquals("app_id"u8)?5:
                reader.ValueTextEquals("app_version"u8)?6:reader.ValueTextEquals("kind"u8)?7:
                reader.ValueTextEquals("level"u8)?8:reader.ValueTextEquals("code"u8)?9:
                reader.ValueTextEquals("value"u8)?10:-1;
            if(field<0 || (seen & (1<<field))!=0 || !reader.Read()) throw Invalid();
            seen|=1<<field;
            switch(field)
            {
                case 0: session=S(ref reader,32,pool); break;
                case 1: sequence=U(ref reader); break;
                case 2: ordinal=U(ref reader); break;
                case 3: mono=U(ref reader); break;
                case 4: unix=U(ref reader); break;
                case 5: id=S(ref reader,48,pool); break;
                case 6: version=S(ref reader,32,pool); break;
                case 7: kind=S(ref reader,16,pool); break;
                case 8: level=S(ref reader,16,pool); break;
                case 9: code=U(ref reader); if(code>uint.MaxValue) throw Invalid(); break;
                case 10:
                    if(reader.TokenType!=JsonTokenType.Number || !reader.ValueSpan.SignedAsciiDigits() ||
                        !reader.TryGetInt64(out value)) throw Invalid();
                    break;
            }
        }
        throw Invalid();
    }
    private static string Hash(string text)
    {
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var bytes=new byte[8192];
        for (int i=0; i<text.Length; i+=bytes.Length)
        {
            var chars=text.AsSpan(i, Math.Min(bytes.Length,text.Length-i));
            foreach (var c in chars) if (c>127) throw Invalid();
            int n=Encoding.ASCII.GetBytes(chars,bytes);
            hash.AppendData(bytes,0,n);
        }
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }
    private static string Hash(ReportBytes bytes,CancellationToken token)
    {
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach(byte[] part in bytes.Chunks)
        {
            token.ThrowIfCancellationRequested();
            foreach(byte b in part) if(b>127) throw Invalid();
            hash.AppendData(part);
        }
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }
    public static ReportData Load(string manifest, string timeline, string events, string statistics,
        CancellationToken cancellationToken=default)
    {
        if (manifest.Length>16384 || timeline.Length>72*1024*1024 ||
            events.Length>112*1024*1024 || statistics.Length>4096) throw Invalid();
        return Load(new ReportPayload(manifest,ReportBytes.FromString(timeline,cancellationToken),
            ReportBytes.FromString(events,cancellationToken),statistics),cancellationToken);
    }
    public static ReportData Load(ReportPayload payload,CancellationToken cancellationToken=default)
    {
        string manifest=payload.Manifest, statistics=payload.Statistics;
        var timeline=payload.Timeline; var events=payload.Events;
        if(manifest.Length>16384 || (timeline?.Length ?? 0)>72*1024*1024 || events.Length>112*1024*1024 || statistics.Length>4096) throw Invalid();
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            using var md=Parse(manifest);
            var m=md.RootElement;
            Shape(m,"schema","files","included","excluded");
            if (Text(m,"schema",64)!="contextspool.snapshot/1") throw Invalid();
            static bool Matches(JsonElement a, params string[] expected) =>
                a.ValueKind==JsonValueKind.Array && a.EnumerateArray().Select(x=>x.ValueKind==JsonValueKind.String?x.GetString():null).SequenceEqual(expected);
            if (!Matches(m.GetProperty("included"),"timeline","structured events","loss and recovery counters") ||
                !Matches(m.GetProperty("excluded"),"raw memory","environment variables","arbitrary text")) throw Invalid();
            var files=m.GetProperty("files");
            if (files.ValueKind!=JsonValueKind.Array || files.GetArrayLength()!=3) throw Invalid();
            var seen=new HashSet<string>(StringComparer.Ordinal);
            int timelineLength=0;
            string? timelineDigest=null;
            foreach (var file in files.EnumerateArray())
            {
                Shape(file,"name","bytes","sha256");
                var name=Text(file,"name",32);
                if(!seen.Add(name)) throw Invalid();
                if(name=="timeline.txt" && timeline is null)
                {
                    ulong size=Unsigned(file,"bytes");
                    if(size>72*1024*1024) throw Invalid();
                    timelineLength=(int)size; timelineDigest=Text(file,"sha256",64);
                    continue;
                }
                (int length,string hash)=name switch {
                    "timeline.txt"=>(timeline!.Length,Hash(timeline,cancellationToken)),
                    "events.jsonl"=>(events.Length,Hash(events,cancellationToken)),
                    "statistics.json"=>(Encoding.UTF8.GetByteCount(statistics),Hash(statistics)), _=>throw Invalid() };
                if (Unsigned(file,"bytes")!=(ulong)length || Text(file,"sha256",64)!=hash) throw Invalid();
                cancellationToken.ThrowIfCancellationRequested();
            }
            using var sd=Parse(statistics);
            var s=sd.RootElement;
            Shape(s,"accepted","dropped","rejected","persisted","overwritten","recovered","corrupt","synced");
            var stats=new ReportStatistics(Unsigned(s,"accepted"),Unsigned(s,"dropped"),Unsigned(s,"rejected"),
                Unsigned(s,"persisted"),Unsigned(s,"overwritten"),Unsigned(s,"recovered"),Unsigned(s,"corrupt"),Unsigned(s,"synced"));
            if (stats.Synced>stats.Persisted || stats.Persisted>stats.Accepted) throw Invalid();
            if ((events.Length!=0 && events[events.Length-1]!=(byte)'\n') ||
                (timeline is not null && timeline.Length!=0 && timeline[timeline.Length-1]!=(byte)'\n')) throw Invalid();
            int recordCount=events.Newlines();
            if(recordCount>MaxEvents) throw Invalid();
            var rows=new EventIndex(recordCount,events);
            var strings=new Dictionary<string,string>(StringComparer.Ordinal);
            var sessions=new List<string>();
            var sessionSet=new HashSet<string>(StringComparer.Ordinal);
            ulong last=0;
            int pos=0, timePos=0;
            int[]? offsets=timeline is null?new int[recordCount+1]:null;
            using var timelineHash=timeline is null?IncrementalHash.CreateHash(HashAlgorithmName.SHA256):null;
            byte[]? hashBuffer=timeline is null?new byte[65536]:null;
            int buffered=0;
            Span<char> expectedBuffer=stackalloc char[512];
            while (pos<events.Length)
            {
                if ((rows.Count & 127)==0) cancellationToken.ThrowIfCancellationRequested();
                int end=events.Find((byte)'\n',pos);
                if (end<0 || end-pos>2048 || rows.Count>=MaxEvents) throw Invalid();
                var row=ReadEvent(payload.Events,pos,end-pos,strings);
                var session=row.Session; var id=row.AppId; var version=row.AppVersion;
                var kind=row.Kind; var level=row.Level;
                ulong seq=row.Sequence, ordinal=row.Ordinal, code=row.Code;
                if (session.Length!=32 || !session.All(c=>char.IsAsciiDigit(c) || c is >= 'a' and <= 'f') ||
                    !Label(id) || !Label(version) || kind is not ("Event" or "Breadcrumb") ||
                    level is not ("Trace" or "Info" or "Warn" or "Error" or "Fatal") ||
                    seq==0 || ordinal<=last || code==0 || code>uint.MaxValue) throw Invalid();
                if(!expectedBuffer.TryWrite(CultureInfo.InvariantCulture,
                    $"{row.UnixMs} {row.MonotonicNs} #{row.Sequence} {row.Kind} {row.Level} code={row.Code} value={row.Value} app={row.AppId} version={row.AppVersion} session={row.Session}",
                    out int expectedLength)) throw Invalid();
                if(timeline is not null)
                {
                    int timeEnd=timeline.Find((byte)'\n',timePos);
                    if(timeEnd<0 || timeEnd-timePos!=expectedLength) throw Invalid();
                    for(int j=0;j<expectedLength;j++) if(timeline[timePos+j]!=expectedBuffer[j]) throw Invalid();
                    timePos=timeEnd+1;
                }
                else
                {
                    offsets![rows.Count]=timePos;
                    if(buffered+expectedLength+1>hashBuffer!.Length)
                    { timelineHash!.AppendData(hashBuffer,0,buffered); buffered=0; }
                    for(int j=0;j<expectedLength;j++)
                    {
                        if(expectedBuffer[j]>127) throw Invalid();
                        hashBuffer[buffered++]=(byte)expectedBuffer[j];
                    }
                    hashBuffer[buffered++]=(byte)'\n';
                    timePos=checked(timePos+expectedLength+1);
                }
                pos=end+1; last=ordinal;
                rows.Add(row);
                if (sessionSet.Add(session)) sessions.Add(session);
            }
            if(timeline is null)
            {
                timelineHash!.AppendData(hashBuffer!,0,buffered);
                if(timePos!=timelineLength || Convert.ToHexStringLower(timelineHash.GetHashAndReset())!=timelineDigest) throw Invalid();
                offsets![rows.Count]=timePos;
            }
            else
            {
                timelineLength=timeline.Length;
                if(timePos!=timelineLength) throw Invalid();
            }
            return new ReportData(rows,sessions,stats,manifest,statistics,Hash(manifest),payload,offsets,timelineLength);
        }
        catch (JsonException ex) { throw new InvalidDataException("Malformed report JSON.",ex); }
        catch (InvalidOperationException ex) { throw new InvalidDataException("Invalid report field type.",ex); }
        catch (KeyNotFoundException ex) { throw new InvalidDataException("Missing report field.",ex); }
    }
}

internal static class JsonNumberBytes
{
    internal static bool AllAsciiDigits(this ReadOnlySpan<byte> bytes)
    {
        if(bytes.Length==0) return false;
        foreach(byte b in bytes) if(b is < (byte)'0' or > (byte)'9') return false;
        return true;
    }
    internal static bool SignedAsciiDigits(this ReadOnlySpan<byte> bytes) =>
        bytes.Length>0 && (bytes[0]==(byte)'-' ? bytes[1..].AllAsciiDigits() : bytes.AllAsciiDigits());
}
