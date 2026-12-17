using System;
using IOPath = System.IO.Path;

namespace RVIO
{
    public static class DirectoryPath
    {
        // Keep local folders portable without tying external folders to the launch location.
        public static string ForStorage(string path)
        {
            string fullPath = IOPath.GetFullPath(path);
            string basePath = Environment.CurrentDirectory;
            StringComparison comparison = Unix.IsUnix ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            if (string.Equals(fullPath, basePath, comparison))
                return ".";

            string prefix = basePath.TrimEnd(IOPath.DirectorySeparatorChar) + IOPath.DirectorySeparatorChar;
            if (!fullPath.StartsWith(prefix, comparison))
                return fullPath;

            return fullPath.Length == prefix.Length ? "." : fullPath.Substring(prefix.Length);
        }

        public static string FromCache(string path)
        {
            if (!Unix.IsUnix || string.IsNullOrEmpty(path) || IOPath.IsPathRooted(path))
                return path;

            // Windows drive and UNC paths have no implied Unix mount point.
            if (path.StartsWith("\\", StringComparison.Ordinal) || (path.Length > 1 && path[1] == ':'))
                return path;

            // A literal backslash is valid on Unix. Prefer an existing directory over a legacy spelling.
            if (path.Contains("\\") && !Directory.Exists(path))
            {
                string candidate = Path.FixSlash(path);
                if (path.StartsWith(@"..\", StringComparison.Ordinal) || Directory.Exists(candidate))
                    path = candidate;
            }

            return ForStorage(path);
        }
    }
}
