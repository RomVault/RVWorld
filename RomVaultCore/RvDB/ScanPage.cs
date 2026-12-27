using System.Collections.Generic;
using System.IO;

namespace RomVaultCore.RvDB
{
    internal sealed partial class DesktopCache
    {
        internal sealed partial class RepairPages
        {
            // The scanner already merges two sorted sequences. Keep the
            // current run of equal names together for case/duplicate checks.
            internal sealed class ScanPage
            {
                private readonly RepairPages _pages;
                private readonly Folder _folder;
                private readonly List<int> _original;
                private int _read, _done;
                private RvFile _pending;

                internal ScanPage(RepairPages pages, RvFile node)
                {
                    _pages = pages;
                    if (!pages._folders.TryGetValue(node, out _folder))
                        pages._folders[node] = _folder = new Folder { Node = node };
                    _original = _folder.Items;
                    _folder.Items = new List<int>(_original.Count);
                }

                internal void Advance(ref int index)
                {
                    var node = _folder.Node;
                    while (_done < index)
                    {
                        var child = node.Child(_done);
                        if (child.FileType == FileType.Dir)
                        {
                            _done++;
                            continue;
                        }
                        Store(child);
                        node.ChildRemove(_done);
                        index--;
                    }

                    if (_pending?.Parent == node || _read == _original.Count) return;
                    do
                    {
                        var item = _pages._items[_original[_read++]];
                        BinaryReader input = item.Saved ? _pages._saved : _pages._reader;
                        if (input.BaseStream.Position != item.Offset) input.BaseStream.Position = item.Offset;
                        _pending = new RvFile(input, _folder.Dats, node);
                        if (input.BaseStream.Position != item.End)
                            throw new InvalidDataException("A deferred scan record changed.");
                        node.AttachReadChild(_pending);
                    }
                    while (_read < _original.Count && _pages._items[_original[_read]].SameName);
                }

                private void Store(RvFile child)
                {
                    var output = _pages._changes;
                    output.Position = output.Length;
                    long start = output.Position;
                    WriteChild(child, _pages._output);
                    var item = new Item { Folder = _folder, Offset = start, End = output.Position, Saved = true };
                    int id;
                    if (_folder.Items.Count < _read)
                    {
                        id = _original[_folder.Items.Count];
                        _pages._items[id] = item;
                    }
                    else
                    {
                        id = _pages._items.Count;
                        _pages._items.Add(item);
                    }
                    _folder.Items.Add(id);
                }
            }

            internal static ScanPage BeginScan(RvFile node)
            {
                if (node.FileType != FileType.Dir || !(DB.DirRoot is BranchRoot root) || root.Pages == null)
                    return null;
                return new ScanPage(root.Pages, node);
            }
        }
    }
}
