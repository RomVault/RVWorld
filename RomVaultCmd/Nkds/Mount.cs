using RVNkds;
using System;
using System.Globalization;
using System.IO;
using System.Linq;

namespace RomVaultCmd.Nkds;

// Keep the raw NKDS view private. Samba sees only the read-only ROM tree.
internal static class Mount
{
    public static void Run(string manifest, string target, string group)
    {
        long gid = -1;
        if (group != null && (!long.TryParse(group, NumberStyles.None, CultureInfo.InvariantCulture, out gid) ||
                              gid >= uint.MaxValue))
            throw new ArgumentException("Supply a numeric Linux group ID after --gid.");

        manifest = Path.GetFullPath(manifest);
        target = Path.TrimEndingDirectorySeparator(Path.GetFullPath(target));
        if (!Revision.IsManifest(Path.GetFileName(manifest)) || Path.GetExtension(manifest) != ".json" ||
            !File.Exists(manifest) || new FileInfo(manifest).LinkTarget != null)
            throw new IOException("Choose a published snapshot JSON file in the datastore.");

        string store = Path.GetDirectoryName(manifest);
        string scratch = Path.GetFullPath(Path.GetTempPath());
        CheckDirectory(store);
        CheckDirectory(scratch);
        CheckTarget(target);
        if (Inside(store, target) || Inside(target, scratch) || Inside(store, scratch))
            throw new IOException("Keep the mount point outside the datastore and TMPDIR outside both.");
        if (!File.Exists(Path.Combine(AppContext.BaseDirectory, "librvnkds.so")))
            throw new IOException("Build RomVaultCmd with -p:NkdsFuse=true on Linux to enable mounting.");

        var view = Directory.CreateTempSubdirectory("rv-nkds-view-");
        try
        {
            using var session = new MountSession();
            session.Connect(store, view.FullName, new NkdsJob());
            Console.WriteLine("Checking the snapshot and backing file sizes…");
            var tree = new SnapshotTree(manifest, view.FullName);
            CheckTarget(target);
            Console.WriteLine($"Mounting {tree.Count - 1:N0} entries read-only at {target}. Keep this process running.");
            new FuseMount(tree).Run(view.FullName, target, gid);
        }
        finally
        {
            // Never recurse into an NKDS mount that is still shutting down.
            view.Delete();
        }
    }

    private static bool Inside(string parent, string path) =>
        path == parent || path.StartsWith(Path.Join(parent, "/"), StringComparison.Ordinal);

    private static void CheckDirectory(string path)
    {
        for (var dir = new DirectoryInfo(path); dir != null; dir = dir.Parent)
            if (!dir.Exists || dir.LinkTarget != null)
                throw new IOException($"Expected an existing directory without symbolic links. Check {dir.FullName}.");
    }

    private static void CheckTarget(string path)
    {
        CheckDirectory(path);
        if (Directory.EnumerateFileSystemEntries(path).Any() ||
            DriveInfo.GetDrives().Any(d => Path.TrimEndingDirectorySeparator(d.Name) == path))
            throw new IOException("Use an empty, unmounted directory. RV will not cover an existing tree.");
    }
}
