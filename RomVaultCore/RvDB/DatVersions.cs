using System;
using System.Collections.Generic;

namespace RomVaultCore.RvDB
{
    public static class DatVersions
    {
        // Use the DATs actually loaded by RV. The files on disk may already
        // contain a newer update that the user hasn't applied.
        public static Dictionary<string, string> Loaded()
        {
            if (DB.DirRoot == null || DB.DirRoot.ChildCount == 0)
                return null;

            var versions = new Dictionary<string, string>(StringComparer.Ordinal);
            Collect(DB.DirRoot.Child(0), versions);
            return versions;
        }

        private static void Collect(RvFile dir, Dictionary<string, string> versions)
        {
            for (int i = 0; i < dir.DirDatCount; i++)
            {
                var dat = dir.DirDat(i);
                if (dat.Flag(DatFlags.AutoAddedDirectory))
                    continue;
                string path = dat.GetData(RvDat.DatData.DatRootFullName);
                if (!string.IsNullOrEmpty(path))
                    versions[path.Replace(System.IO.Path.DirectorySeparatorChar, '/')] = dat.GetData(RvDat.DatData.Version) ?? "";
            }
            for (int i = 0; i < dir.ChildCount; i++)
            {
                var child = dir.Child(i);
                if (child.FileType == FileType.Dir && child.Tree != null)
                    Collect(child, versions);
            }
        }
    }
}
