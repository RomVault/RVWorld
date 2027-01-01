using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace RomVaultCore
{
    public static class LinuxMount
    {
        // Linux statx(2). Ask the kernel which mount the resolved directory actually
        // belongs to, including through symlinks, bind mounts and stacked mounts.
        [StructLayout(LayoutKind.Explicit, Size = 256)]
        private struct Statx
        {
            [FieldOffset(0)] public uint Mask;
            [FieldOffset(144)] public ulong MountId;
        }

        [DllImport("libc", EntryPoint = "statx")]
        private static extern int Stat(int dir, string path, int flags, uint mask, out Statx result);

        public static ulong GetId(string path)
        {
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
                return 0;

            const int AT_FDCWD = -100, AT_STATX_DONT_SYNC = 0x4000;
            const uint STATX_MNT_ID = 0x1000;
            try
            {
                if (Stat(AT_FDCWD, path, AT_STATX_DONT_SYNC, STATX_MNT_ID, out Statx info) == 0 &&
                    (info.Mask & STATX_MNT_ID) != 0)
                    return info.MountId;
            }
            catch (EntryPointNotFoundException) { } // Older libc without statx.
            return 0;
        }

        public static string GetShare(ulong id, IEnumerable<string> mounts)
        {
            // Keep the kernel's escaped fields. Mount IDs change across remounts,
            // so persist only the filesystem, source, mounted subtree and mount point.
            string prefix = id + " ";
            foreach (string line in mounts)
            {
                if (!line.StartsWith(prefix, StringComparison.Ordinal))
                    continue;

                string[] fields = line.Split(' ');
                int separator = fields.Length > 6 ? Array.IndexOf(fields, "-", 6) : -1;
                if (separator < 0 || separator + 2 >= fields.Length)
                    break;
                string type = fields[separator + 1];
                if (type != "cifs" && type != "smb3")
                    return null;

                return string.Join(" ", type, fields[separator + 2], fields[3], fields[4]);
            }
            throw new IOException("The mount changed while checking the storage. Retry when it is available.");
        }
    }
}
