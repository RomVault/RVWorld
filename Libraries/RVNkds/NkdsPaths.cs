using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RVNkds;

public static class NkdsPaths
{
    // Use host rules for physical folders, exact slash-separated keys in manifests.
    internal static StringComparer HostComparer => OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
        ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    public static bool Same(string left, string right) => HostComparer.Equals(left, right);

    internal static bool Under(string parent, string path) =>
        Same(parent, path) || (path.Length > parent.Length && HostComparer.Equals(parent, path[..parent.Length]) &&
            (Path.EndsInDirectorySeparator(parent) || path[parent.Length] == Path.DirectorySeparatorChar));

    internal static string Relative(string root, string path) =>
        Key(Path.GetRelativePath(root, path));

    internal static string Key(string path) => path.Replace(Path.DirectorySeparatorChar, '/');

    internal static string Parent(string key)
    {
        if (key.Length == 0)
            return null;
        int slash = key.LastIndexOf('/');
        return slash < 0 ? "" : key[..slash];
    }

    // Reject Windows device aliases and alternate data streams before creating
    // even the first directory. Never silently rename or merge archived paths.
    internal static void CheckDestination(IEnumerable<Entry> entries)
    {
        if (!OperatingSystem.IsWindows() && !OperatingSystem.IsMacOS())
            return;

        var seen = new HashSet<string>(HostComparer);
        foreach (var e in entries)
        {
            string key = OperatingSystem.IsMacOS() ? e.Path.Normalize() : e.Path;
            if (!seen.Add(key) || OperatingSystem.IsWindows() && key.Split('/').Any(InvalidWindowsName))
                throw new InvalidDataException($"Ambiguous or unsupported destination path: {e.Path}");
        }
    }

    private static bool InvalidWindowsName(string name)
    {
        if (name.EndsWith(' ') || name.EndsWith('.') || name.Any(c => c < 32 || "<>:\"|?*".Contains(c)))
            return true;
        string stem = name.Split('.')[0].TrimEnd(' ').ToUpperInvariant();
        return stem is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$" ||
               stem.Length == 4 && (stem[..3] is "COM" or "LPT") && "0123456789¹²³".Contains(stem[3]);
    }
}
