using System;
using System.Collections.Generic;
using System.IO;

namespace RomVaultCore.RvDB
{
    public sealed partial class CacheBrowser
    {
        internal sealed partial class RepairPages
        {
            private readonly List<RvFile> _renames = new List<RvFile>();
            internal int DirectoryRenames => _renames.Count;

            // Never rename the physical root of a directory mapping.
            private static bool CanChangeDirectory(RvFile node)
            {
                return node.Parent != DB.DirRoot && node.GotStatus == GotStatus.Got &&
                    RvFile.treeType(node) == RvTreeRow.TreeSelect.Selected &&
                    Path.GetFileName(node.Name) == node.Name && node.Name != "." && node.Name != ".." &&
                    node.FullName == Path.Combine(node.Parent.FullName, node.Name);
            }

            private void PlanDirectoryNames(RvFile node)
            {
                _token.ThrowIfCancellationRequested();
                if (!string.IsNullOrEmpty(node.FileName) && node.FileName != node.Name &&
                    string.Equals(node.Name, node.FileName, StringComparison.OrdinalIgnoreCase) &&
                    CanChangeDirectory(node))
                    _renames.Add(node);
                for (int i = 0; i < node.ChildCount; i++)
                    PlanDirectoryNames(node.Child(i));
            }

            private void ApplyDirectoryNames()
            {
                // Parents first, so that children and repair sources resolve
                // to the right path even on a case-sensitive filesystem.
                foreach (RvFile node in _renames)
                {
                    _token.ThrowIfCancellationRequested();
                    string parent = node.Parent.FullNameCase;
                    string source = Path.Combine(parent, node.FileName);
                    string temporary = Path.Combine(parent, Path.GetRandomFileName());
                    Directory.Move(source, temporary);
                    try
                    {
                        Directory.Move(temporary, Path.Combine(parent, node.Name));
                    }
                    catch
                    {
                        Directory.Move(temporary, source);
                        throw;
                    }
                    node.FileName = null;
                }
            }
        }
    }
}
