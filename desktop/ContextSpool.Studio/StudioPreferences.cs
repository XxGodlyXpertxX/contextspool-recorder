using System.IO;
using System.Text.Json;

namespace ContextSpool.Studio;

/// <summary>Only non-sensitive window and layout preferences are stored.</summary>
internal sealed record StudioPreferences(bool Dark=true,double Width=1400,double Height=800,
    double NavigationWidth=260,double InspectorWidth=335,double[]? Columns=null,bool Maximized=false,
    int[]? Placement=null,bool[]? ColumnVisibility=null)
{
    static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ContextSpool");
    internal static StudioPreferences Load(string? directory=null)
    {
        try
        {
            var info=new FileInfo(Path.Combine(directory ?? Folder,"studio-preferences.json"));
            if(!info.Exists || info.Length>16384) return new();
            return JsonSerializer.Deserialize<StudioPreferences>(File.ReadAllText(info.FullName)) ?? new();
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException) { return new(); }
    }
    internal void Save(string? directory=null)
    {
        string? temporary=null;
        try
        {
            string folder=directory ?? Folder;
            Directory.CreateDirectory(folder);
            temporary=Path.Combine(folder,Guid.NewGuid().ToString("N")+".tmp");
            var safe=this with {
                Width=double.IsFinite(Width)?Width  : 1400,
                Height=double.IsFinite(Height)?Height : 800,
                NavigationWidth=double.IsFinite(NavigationWidth)?NavigationWidth : 260,
                InspectorWidth=double.IsFinite(InspectorWidth)?InspectorWidth : 335,
                Columns=Columns is { } columns && columns.All(double.IsFinite)?columns : null
            };
            File.WriteAllText(temporary,JsonSerializer.Serialize(safe));
            File.Move(temporary,Path.Combine(folder,"studio-preferences.json"),true);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException) { }
        finally { if(temporary is not null) try { File.Delete(temporary); } catch(IOException) { } catch(UnauthorizedAccessException) { } }
    }
}
