using RomVaultCore.FixFile;
using System;
using System.IO;

namespace RomVaultCore.RvDB
{
    internal sealed partial class DesktopCache
    {
        internal sealed partial class RepairPages
        {
            private bool NeedsWork(Item item)
            {
                if (item.Deleted || RvFile.treeType(item.Folder.Node) != RvTreeRow.TreeSelect.Selected)
                    return false;
                if (item.Inspect) return true;
                for (int i = item.First; i < item.First + item.Count; i++)
                {
                    switch ((RepStatus)_status[i])
                    {
                        case RepStatus.CanBeFixed:
                        case RepStatus.CorruptCanBeFixed:
                        case RepStatus.MoveToSort:
                        case RepStatus.MoveToCorrupt:
                        case RepStatus.Delete:
                        case RepStatus.Rename:
                            return true;
                    }
                }
                return false;
            }

            internal void Apply(ThreadWorker worker)
            {
                Report.Set(worker);
                try
                {
                    ApplyDirectoryNames();
                    int fixedCount = 0;
                    for (int id = 0; id < _items.Count; id++)
                    {
                        _token.ThrowIfCancellationRequested();
                        if (!NeedsWork(_items[id])) continue;
                        RvFile node = Open(id);
                        if (node.Parent == null) continue;
                        OpenSiblings(id);
                        Fix.ApplyItem(node, Prepare, ref fixedCount);
                        // Drain all dependent work before releasing any source.
                        if (_ordinals.Count >= 8192)
                        {
                            SaveWindow();
                            worker.Report(new bgwText($"Applying repairs… {id + 1:N0} of {_items.Count:N0}"));
                        }
                    }
                    SaveWindow();
                    foreach (var branch in DB.DirRoot.Directories()) PruneEmptiedChildren(branch);
                }
                finally
                {
                    Report.Set(null);
                }
            }

            private void SaveWindow()
            {
                _changes.Position = _changes.Length;
                foreach (var pair in _open)
                {
                    _token.ThrowIfCancellationRequested();
                    int id = pair.Key;
                    RvFile node = pair.Value;
                    Item item = _items[id];
                    if (node.Parent == null)
                    {
                        item.Deleted = true;
                        item.Folder.Removed++;
                    }
                    else
                    {
                        if (node.Parent != item.Folder.Node || !node.Parent.FindChild(node, out int index))
                            throw new InvalidDataException("A repair moved an entry outside its directory.");
                        int count = item.Archive ? node.ChildCount : 1;
                        int[] map = count == item.Count ? null : new int[count];
                        for (int i = 0; i < count; i++)
                        {
                            RvFile file = item.Archive ? node.Child(i) : node;
                            int ordinal = _ordinals[file];
                            _status[ordinal] = (byte)file.RepStatus;
                            if (map != null) map[i] = ordinal;
                        }
                        if (map != null) _remaining[id] = map;
                        item.Saved = true;
                        item.Offset = _changes.Position;
                        WriteChild(node, _output);
                        item.End = _changes.Position;
                        node.Parent.ChildRemove(index);
                    }
                    _items[id] = item;
                }
                _open.Clear();
                _ordinals.Clear();
            }
        }
    }
}
