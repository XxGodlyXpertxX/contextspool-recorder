using System.IO;

namespace ContextSpool.Diagnostics;

public static class LocalFiles
{
    public static string RequireDirectory(string path)
    {
        if (!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\",StringComparison.Ordinal))
            throw new InvalidDataException("Choose an absolute local directory.");
        string full=Path.GetFullPath(path);
        var drive=new DriveInfo(Path.GetPathRoot(full)!);
        if (drive.DriveType is not (DriveType.Fixed or DriveType.Removable or DriveType.Ram) || !Directory.Exists(full))
            throw new InvalidDataException("Choose an available local directory.");
        return full;
    }
    public static string RequireZip(string path)
    {
        if (!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\",StringComparison.Ordinal) ||
            !string.Equals(Path.GetExtension(path),".zip",StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Choose an absolute local ZIP path.");
        string full=Path.GetFullPath(path);
        var drive=new DriveInfo(Path.GetPathRoot(full)!);
        if (drive.DriveType is DriveType.Network or DriveType.Unknown or DriveType.NoRootDirectory)
            throw new InvalidDataException("Network and unavailable drives are not supported.");
        return full;
    }
}
