using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace RomVaultCmd.Nkds;

internal sealed class FuseMount(SnapshotTree tree)
{
    private const int NoEntry = -2, IoError = -5, NotDirectory = -20;

    private delegate int Lookup(string path, out long size, out long ticks, IntPtr image, IntPtr hash);
    private delegate int Emit(IntPtr page, string name, long next);
    private delegate int ListDirectory(string path, long offset, IntPtr page, Emit emit);

    [DllImport("librvnkds.so", EntryPoint = "rv_mount")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory)]
    private static extern int Mount(string objects, string target, long group, long bytes, long count,
        Lookup lookup, ListDirectory list);

    public void Run(string view, string target, long group)
    {
        int rc = Mount(Path.Combine(view, "Directories"), target, group, tree.Bytes, tree.Count, Find, List);
        if (rc != 0)
            throw new IOException($"Could not mount the ROM tree (FUSE returned {rc}).");
    }

    // Exceptions must never cross the unmanaged callback boundary.
    private int Find(string path, out long size, out long ticks, IntPtr image, IntPtr hash)
    {
        size = -1;
        ticks = 0;
        try
        {
            var entry = tree.Find(path);
            if (entry == null)
                return NoEntry;
            ticks = entry.ModifiedUtcTicks;
            if (entry.IsDirectory())
                return 0;
            size = entry.Size;
            if (image != IntPtr.Zero)
            {
                // Snapshot.Read enforces a 32-character image ID and 64-character hash.
                Marshal.Copy(Encoding.ASCII.GetBytes(entry.Image), 0, image, 32);
                Marshal.Copy(Encoding.ASCII.GetBytes(entry.Sha256), 0, hash, 64);
            }
            return 0;
        }
        catch (Exception) { return IoError; }
    }

    private int List(string path, long offset, IntPtr page, Emit emit)
    {
        try
        {
            var names = tree.Children(path);
            if (names == null)
                return tree.Find(path) == null ? NoEntry : NotDirectory;
            for (long i = offset; i < names.Count + 2L; i++)
            {
                string name = i switch { 0 => ".", 1 => "..", _ => names[(int)(i - 2)] };
                if (emit(page, name, i + 1) != 0)
                    break;
            }
            return 0;
        }
        catch (Exception) { return IoError; }
    }
}
