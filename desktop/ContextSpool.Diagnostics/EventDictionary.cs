using System.Globalization;
using System.Text.Json;

namespace ContextSpool.Diagnostics;

/// <summary>Local developer interpretations. These never modify the verified report.</summary>
public sealed class EventDictionary
{
    public const int MaxBytes=65536, MaxEntries=1024;
    public string AppId { get; }
    public string AppVersion { get; }
    readonly Dictionary<uint,EventMeaning> entries;
    EventDictionary(string app,string version,Dictionary<uint,EventMeaning> entries)
        => (AppId,AppVersion,this.entries)=(app,version,entries);
    public EventMeaning? Resolve(DiagnosticEvent e) => Resolve(e.AppId,e.AppVersion,e.Code);
    internal EventMeaning? Resolve(string app,string version,uint code) =>
        app==AppId && version==AppVersion && entries.TryGetValue(code,out var meaning)?meaning:null;
    public static EventDictionary Load(Stream stream)
    {
        using var buffer=new MemoryStream();
        byte[] chunk=new byte[4096];
        while(true)
        {
            int n=stream.Read(chunk,0,chunk.Length);
            if(n==0) break;
            if(buffer.Length+n>MaxBytes) throw new InvalidDataException("Dictionary exceeds 64 KiB.");
            buffer.Write(chunk,0,n);
        }
        try
        {
            using var doc=JsonDocument.Parse(buffer.ToArray(),new JsonDocumentOptions { MaxDepth=5 });
            static void Shape(JsonElement obj,params string[] fields)
            {
                if(obj.ValueKind!=JsonValueKind.Object) throw new InvalidDataException("Expected a dictionary object.");
                var seen=new HashSet<string>(StringComparer.Ordinal);
                foreach(var p in obj.EnumerateObject())
                    if(!fields.Contains(p.Name,StringComparer.Ordinal) || !seen.Add(p.Name))
                        throw new InvalidDataException("Unknown or duplicate dictionary field.");
                if(seen.Count!=fields.Length) throw new InvalidDataException("Missing dictionary field.");
            }
            static string Text(JsonElement obj,string key,int max,bool identifier=false)
            {
                var p=obj.GetProperty(key);
                if(p.ValueKind!=JsonValueKind.String) throw new InvalidDataException("Expected text.");
                string s=p.GetString()!;
                if(string.IsNullOrWhiteSpace(s) || s.Length>max || s.Any(c=>char.IsControl(c) || char.GetUnicodeCategory(c)==UnicodeCategory.Format) ||
                    (identifier && s.Any(c=>!char.IsAsciiLetterOrDigit(c) && !"._-+".Contains(c))))
                    throw new InvalidDataException("Invalid dictionary text.");
                return s;
            }
            var root=doc.RootElement;
            Shape(root,"schema","app_id","app_version","entries");
            if(Text(root,"schema",64)!="contextspool.codes/1") throw new InvalidDataException("Unsupported dictionary schema.");
            string app=Text(root,"app_id",48,true), version=Text(root,"app_version",32,true);
            var array=root.GetProperty("entries");
            if(array.ValueKind!=JsonValueKind.Array || array.GetArrayLength()>MaxEntries)
                throw new InvalidDataException("Too many dictionary entries.");
            var entries=new Dictionary<uint,EventMeaning>();
            foreach(var item in array.EnumerateArray())
            {
                Shape(item,"code","name","description");
                var code=item.GetProperty("code");
                if(code.ValueKind!=JsonValueKind.Number || !code.GetRawText().All(char.IsAsciiDigit) ||
                    !code.TryGetUInt32(out uint n) || n==0) throw new InvalidDataException("Invalid event code.");
                if(!entries.TryAdd(n,new EventMeaning(Text(item,"name",80),Text(item,"description",512))))
                    throw new InvalidDataException("Duplicate event code.");
            }
            return new EventDictionary(app,version,entries);
        }
        catch(JsonException ex) { throw new InvalidDataException("Malformed dictionary JSON.",ex); }
    }
    public static EventDictionary LoadLocal(string path)
    {
        if(!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\",StringComparison.Ordinal))
            throw new InvalidDataException("Choose an absolute local dictionary file.");
        string full=Path.GetFullPath(path);
        var drive=new DriveInfo(Path.GetPathRoot(full)!);
        if(drive.DriveType is not (DriveType.Fixed or DriveType.Removable or DriveType.Ram))
            throw new InvalidDataException("Choose a local dictionary file.");
        // The native reader opens each ancestor relative to a pinned directory
        // handle and refuses reparse points. No path-check/open window remains.
        try
        {
            using var stream=new MemoryStream(ContextSpool.LocalDictionary.Read(full),false);
            return Load(stream);
        }
        catch(ContextSpool.ContextSpoolException ex)
        {
            throw new InvalidDataException("Could not read a local dictionary without following links.",ex);
        }
    }
}
public sealed record EventMeaning(string Name,string Description);
