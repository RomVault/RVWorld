using System;
using System.Collections.Generic;
using System.IO;

namespace RomVaultCore.RvDB
{
    internal sealed partial class DesktopCache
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

            // During a window a parent can appear empty while most of its
            // children are deferred. Only prune after every edit is staged.
            private bool PruneEmptiedChildren(RvFile node)
            {
                _token.ThrowIfCancellationRequested();
                bool emptied = _folders.TryGetValue(node, out Folder folder) && folder.Removed > 0;
                for (int i = node.ChildCount - 1; i >= 0; i--)
                {
                    RvFile child = node.Child(i);
                    if (child.FileType != FileType.Dir || !PruneEmptiedChildren(child) ||
                        !CanChangeDirectory(child) || !string.IsNullOrEmpty(child.FileName))
                        continue;

                    // Leave uncached files, links and inaccessible paths alone.
                    string path = child.FullNameCase;
                    try
                    {
                        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) continue;
                        Directory.Delete(path, false);
                    }
                    catch (IOException) { continue; }
                    catch (UnauthorizedAccessException) { continue; }

                    if (child.FileRemove() == EFile.Delete) node.ChildRemove(i);
                    emptied = true;
                }
                return emptied && node.ChildCount == 0 && DeferredCount(node) == 0;
            }
        }
    }
}
