#if QUICK_PLAY
using System;
using System.IO;

namespace SoloStone.ClientSetup;

internal static class BoardLocation
{
    internal static string Resolve(string item, string source, string copy)
    {
        string path = item switch
        {
            "source" => source,
            "copy" or "client" or "saves" or "backups" => copy,
            _ => throw new InvalidDataException("unknown_location")
        };
        if (string.IsNullOrWhiteSpace(path) || path.IndexOfAny(new[] { '\t', '\n', '\r', '\0', '"' }) >= 0 ||
            !Path.IsPathRooted(path) || path.StartsWith(@"\\", StringComparison.Ordinal) ||
            path.StartsWith("//", StringComparison.Ordinal))
            throw new InvalidDataException("invalid_location");
        if (Path.DirectorySeparatorChar == '\\' &&
            (path.Length < 3 || path[1] != ':' || path[2] is not ('\\' or '/') || path.IndexOf(':', 2) >= 0))
            throw new InvalidDataException("invalid_location");
        string full = Path.GetFullPath(path);
        return item == "source" || item == "copy" ? full : Path.Combine(full, item);
    }

    // A not-yet-created copy may be inside a not-yet-created per-account directory.
    // Show the chosen base in that case. Never create files just to browse a location.
    internal static string? Folder(string item, string path, string selectedBase)
    {
        if (Directory.Exists(path)) return path;
        if (item != "copy" || !Directory.Exists(selectedBase)) return null;
        string parent = Path.GetFullPath(selectedBase).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return path.StartsWith(parent, StringComparison.OrdinalIgnoreCase) ? selectedBase : null;
    }
}
#endif
