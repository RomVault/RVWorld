using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace RVNkds;

internal static class Reclaim
{
    // The path alone cannot identify a checkout after a move or a remount.
    // Linux struct statx has a fixed layout across architectures.
    [StructLayout(LayoutKind.Explicit, Size = 256)]
    private struct Statx
    {
        [FieldOffset(0)] public uint Mask;
        [FieldOffset(0x20)] public ulong Inode;
        [FieldOffset(0x50)] public long CreatedSeconds;
        [FieldOffset(0x58)] public uint CreatedNanos;
        [FieldOffset(0x88)] public uint DeviceMajor;
        [FieldOffset(0x8c)] public uint DeviceMinor;
    }

    [DllImport("libc", EntryPoint = "statx", SetLastError = true)]
    private static extern int StatAt(int dir, string path, int flags, uint mask, out Statx stat);

    internal static string Identity(string path)
    {
        Pack.CheckDirectory(path);
        const uint inode = 0x100, birthTime = 0x800;
        const int cwd = -100, noFollow = 0x100;
        if (!OperatingSystem.IsLinux() || StatAt(cwd, path, noFollow, inode | birthTime, out var stat) != 0 ||
            (stat.Mask & inode) == 0 || stat.Inode == 0)
            throw new IOException("Cannot identify the linked ROM root. Leave automatic relinking off.");
        string id = $"{stat.DeviceMajor:X}-{stat.DeviceMinor:X}-{stat.Inode:X}";
        return (stat.Mask & birthTime) == 0 ? id : $"{id}-{stat.CreatedSeconds:X}-{stat.CreatedNanos:X}";
    }

    internal static void Run(Workspace state, NkdsJob job)
    {
        int replaced = 0, skipped = 0;
        long bytes = 0;
        try
        {
            var copy = state.Checkout;
            if (!OperatingSystem.IsLinux() || copy.Store != state.Store || copy.View != state.View ||
                state.Pending != null || copy.Manifest != state.Active)
                throw new IOException("Check the registered Linux working copy.");

            job.Report("Snapshot verified. Checking local files before relinking…");
            state.CheckReclaimRoot();
            var snapshot = Snapshot.ReadPublished(state.Manifest(copy.Manifest), copy.View);
            if (snapshot.Id != copy.Image)
                throw new IOException("The working copy and snapshot do not match.");

            foreach (var e in snapshot.Entries)
            {
                job.Progress("Relinking", replaced, bytes, e.Path);
                string path = Path.Join(copy.Root, e.Path);
                if (e.IsDirectory())
                {
                    Pack.CheckDirectory(path);
                    continue;
                }

                var file = new FileInfo(path);
                if (file.LinkTarget != null)
                    continue;
                if (!Matches(file, e, job.Cancellation))
                {
                    skipped++;
                    continue;
                }

                string blob = e.Blob(copy.View);
                Snapshot.Check(e, blob, job.Cancellation);
                state.CheckReclaimRoot();
                Replace(file, e, blob, job.Cancellation);
                replaced++;
                bytes += e.Size;
            }
        }
        catch (Exception ex)
        {
            throw new IOException($"Snapshot {state.Active[..12]} verified. Relinking stopped. {ex.Message}", ex);
        }
        job.ReclaimResult = $" Relinked {replaced:N0} {(replaced == 1 ? "file" : "files")}.";
        if (skipped > 0)
            job.ReclaimResult += $" Skipped {skipped:N0} changed or missing {(skipped == 1 ? "file" : "files")}.";
        job.Report(job.ReclaimResult.Trim());
    }

    private static bool Matches(FileInfo file, Entry e, CancellationToken token) =>
        file.Exists && file.LinkTarget == null && file.Length == e.Size &&
        file.LastWriteTimeUtc.Ticks == e.ModifiedUtcTicks && Snapshot.Hash(file.FullName, token) == e.Sha256;

    // Exchange leaves the complete original at a unique sibling until readback
    // succeeds. Never emulate this with delete followed by symlink creation.
    private static void Replace(FileInfo file, Entry e, string blob, CancellationToken token)
    {
        string path = file.FullName;
        string directory = file.DirectoryName;
        Pack.CheckDirectory(directory);
        var modified = Directory.GetLastWriteTimeUtc(directory);
        string temp = Path.Join(directory, $".rv-relink-{Guid.NewGuid():N}");
        token.ThrowIfCancellationRequested();
        File.CreateSymbolicLink(temp, blob);
        try
        {
            Swap(path, temp);
            try
            {
                if (!Matches(new FileInfo(temp), e, token) || new FileInfo(path).LinkTarget != blob ||
                    !File.Exists(blob))
                    throw new IOException($"File changed during relinking: {path}");
                token.ThrowIfCancellationRequested();
                File.Delete(temp);
            }
            catch
            {
                try
                {
                    if (new FileInfo(path).LinkTarget != blob)
                        throw new IOException($"The link at {path} changed.");
                    Swap(path, temp);
                }
                catch (Exception ex)
                {
                    throw new IOException($"Check the displaced original at {temp} before continuing.", ex);
                }
                throw;
            }
        }
        finally
        {
            if (new FileInfo(temp).LinkTarget == blob)
                File.Delete(temp);
            Directory.SetLastWriteTimeUtc(directory, modified);
        }
    }

    [DllImport("libc", EntryPoint = "renameat2", SetLastError = true)]
    private static extern int RenameAt2(int oldDir, string oldPath, int newDir, string newPath, uint flags);

    private static void Swap(string path, string temp)
    {
        const int cwd = -100;
        const uint exchange = 2;
        if (RenameAt2(cwd, path, cwd, temp, exchange) != 0)
            throw new IOException($"Cannot exchange {path} atomically. {new Win32Exception(Marshal.GetLastPInvokeError()).Message}");
    }
}
