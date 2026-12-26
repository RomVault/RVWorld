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
    }
}
