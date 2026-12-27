using RomVaultCore.FindFix;
using System;
using System.Collections.Generic;
using System.IO;

namespace RomVaultCore.RvDB
{
    internal sealed partial class DesktopCache
    {
        internal sealed partial class RepairPages
        {
            private readonly Dictionary<int, RvFile> _open = new Dictionary<int, RvFile>();
            private readonly Dictionary<RvFile, int> _ordinals = new Dictionary<RvFile, int>();
            private readonly Dictionary<int, int[]> _remaining = new Dictionary<int, int[]>();

            private RvFile Open(int id)
            {
                if (_open.TryGetValue(id, out RvFile node)) return node;
                Item item = _items[id];
                if (item.Deleted) return null;
                _token.ThrowIfCancellationRequested();
                BinaryReader input = item.Saved ? _saved : _reader;
                input.BaseStream.Position = item.Offset;
                node = new RvFile(input, item.Folder.Dats, item.Folder.Node);
                if (input.BaseStream.Position != item.End)
                    throw new InvalidDataException("A deferred record changed during repair.");

                item.Folder.Node.AttachReadChild(node);
                _open.Add(id, node);
                _remaining.TryGetValue(id, out var map);
                int count = item.Archive ? node.ChildCount : 1;
                for (int i = 0; i < count; i++)
                {
                    int ordinal = map == null ? item.First + i : map[i];
                    RvFile file = item.Archive ? node.Child(i) : node;
                    _ordinals.Add(file, ordinal);
                    if (_status[ordinal] != 0) file.RepStatus = (RepStatus)_status[ordinal];
                }
                return node;
            }

            private RvFile Resolve(int ordinal, bool load = true)
            {
                int low = 0, high = _items.Count;
                while (low < high)
                {
                    int id = low + (high - low) / 2;
                    Item item = _items[id];
                    if (ordinal < item.First) high = id;
                    else if (ordinal >= item.First + item.Count) low = id + 1;
                    else
                    {
                        if (!load && !_open.ContainsKey(id)) return null;
                        RvFile node = Open(id);
                        if (node == null || !item.Archive) return node;
                        _remaining.TryGetValue(id, out var map);
                        if (node.ChildCount != (map?.Length ?? item.Count))
                        {
                            // Source cleanup already removed members in this
                            // window. The persisted ordinal map is now stale.
                            for (int i = 0; i < node.ChildCount; i++)
                                if (_ordinals[node.Child(i)] == ordinal) return node.Child(i);
                            return null;
                        }
                        int index = map != null ? Array.BinarySearch(map, ordinal) : ordinal - item.First;
                        return index < 0 ? null : node.Child(index);
                    }
                }
                throw new InvalidDataException("Invalid repair reference.");
            }

            // Only expand a family for a file that actually needs a match.
            // A correct archive member does not pull in its other copies.
            private void PrepareFile(RvFile file)
            {
                if (file.FileGroup != null || !_ordinals.TryGetValue(file, out int index)) return;
                if (_next[index] == 0)
                {
                    if (file.RepStatus == RepStatus.Correct && file.CRC != null) _ = new FileGroup(file);
                    return;
                }
                if (DBHelper.IsZeroLengthFile(file))
                {
                    new FileGroup(RvFile.MakeFileZero()).MergeFileIntoGroup(file);
                    return;
                }
                if (file.RepStatus == RepStatus.Correct || file.RepStatus == RepStatus.InToSort)
                {
                    _ = new FileGroup(file);
                    return;
                }

                index = Head(index);
                FileGroup group = null;
                while (true)
                {
                    RvFile match = Resolve(index);
                    if (match != null && match.RepStatus != RepStatus.Deleted)
                    {
                        if (group == null) group = new FileGroup(match);
                        else if (group.FindExactMatch(match)) group.MergeFileIntoGroup(match);
                        else if (FileGroup.FindAltExactMatch(group, match)) group.MergeAltFileIntoGroup(match);
                        else throw new IOException("A repair source changed. Rescan before retrying.");
                    }
                    if (_next[index] < 0) break;
                    index = _next[index] - 1;
                }
                if (file.FileGroup == null)
                {
                    if (group == null) throw new IOException("Repair source unavailable. Rescan before retrying.");
                    if (file.HeaderFileType != HeaderFileType.Nothing && FileGroup.FindAltExactMatch(group, file) &&
                        (group.AltCRC != null || group.AltSHA1 != null || group.AltMD5 != null))
                        group.MergeAltFileIntoGroup(file);
                    else group.MergeFileIntoGroup(file);
                }
            }

            private void OpenSiblings(int id)
            {
                Item item = _items[id];
                if (item.Archive) return;
                List<int> siblings = item.Folder.Items;
                int first = siblings.BinarySearch(id);
                while (first > 0 && _items[siblings[first]].SameName) first--;
                for (int i = first; i < siblings.Count && (i == first || _items[siblings[i]].SameName); i++)
                {
                    if (siblings[i] == id) continue;
                    RvFile other = Open(siblings[i]);
                    if (other != null && other.Parent != null) PrepareFile(other);
                }
            }

            private void Prepare(RvFile node)
            {
                if (node.IsFile) PrepareFile(node);
                else
                    for (int i = 0; i < node.ChildCount; i++) PrepareFile(node.Child(i));
            }
        }
    }
}
