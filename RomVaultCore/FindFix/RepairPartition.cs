using System;
using System.Collections.Generic;
using System.Linq;
using RomVaultCore.RvDB;

namespace RomVaultCore.FindFix
{
    // One partition at a time. Match using the same ordered CRC, SHA1, MD5
    // and alternate indexes as the editable database.
    internal static class RepairPartition
    {
        internal static FileGroup[] Match(List<RvFile> present, List<RvFile> missing)
        {
            FindFixes.MergeGotFiles(present, out FileGroup[] groups);
            if (missing.Count != 0)
            {
                bool secondary = missing.Any(f => f.CRC == null);
                bool alternate = missing.Any(f => f.HeaderFileType != HeaderFileType.Nothing);
                FileGroup[] Index(bool needed, Func<FileGroup, bool> filter, Comparison<FileGroup> order)
                {
                    if (!needed) return Array.Empty<FileGroup>();
                    return groups.Where(filter).OrderBy(g => g, Comparer<FileGroup>.Create(order)).ToArray();
                }

                FindFixes.MergeInMissingFiles(groups,
                    Index(secondary, FindFixes.FindSHA1, FindFixes.FamilySortSHA1),
                    Index(secondary, FindFixes.FindMD5, FindFixes.FamilySortMD5),
                    Index(alternate, FindFixes.FindAltCRC, FindFixes.FamilySortAltCRC),
                    Index(alternate, FindFixes.FindAltSHA1, FindFixes.FamilySortAltSHA1),
                    Index(alternate, FindFixes.FindAltMD5, FindFixes.FamilySortAltMD5), missing);
            }

            foreach (var group in groups) FindFixesListCheck.ListCheck(group);
            return groups;
        }
    }
}
