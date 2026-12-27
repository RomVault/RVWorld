using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace RomVaultCore.RvDB
{
    internal sealed partial class DesktopCache
    {
        // Keep physical directories for paths and DAT tables. One location
        // covers a loose file or an entire archive, including its members.
        internal sealed partial class RepairPages
        {
            private sealed class Folder
            {
                internal RvFile Node;
                internal List<RvDat> Dats;
                internal int Removed;
                internal string LastName;
                internal FileType LastType;
                internal List<int> Items = new List<int>();
            }

            private struct Item
            {
                internal Folder Folder;
                internal long Offset, End;
                internal int First, Count;
                internal bool Inspect, Archive, Game, Saved, Deleted, SameName;
            }

            internal readonly Dictionary<long, bool> Expansion = new Dictionary<long, bool>();
            private readonly Dictionary<RvFile, Folder> _folders = new Dictionary<RvFile, Folder>();
            private readonly List<Item> _items = new List<Item>();
            private readonly BranchReader _reader;
            private CancellationToken _token;
            internal void Resume(CancellationToken token) => _token = token;
            private readonly RepairRouting _routing = new RepairRouting();
            private int _files;

            internal RepairPages(BranchReader reader, CancellationToken token)
            {
                _reader = reader;
                _token = token;
                reader.DeferChild = Defer;
            }

            private bool Defer(RvFile parent, List<RvDat> dats)
            {
                Stream stream = _reader.BaseStream;
                long start = stream.Position;
                var type = (FileType)_reader.ReadByte();
                if (type == FileType.Dir)
                {
                    stream.Position = start;
                    return false;
                }

                if (!_folders.TryGetValue(parent, out Folder folder))
                    _folders[parent] = folder = new Folder { Node = parent, Dats = dats };

                var record = CacheEntry.ReadHeader(_reader, type);
                _reader.Validate(record.FlagsRead);
                int count = record.IsDirectory ? record.Children : 1;
                if (record.IsDirectory)
                    for (int i = 0; i < count; i++)
                        _routing.Observe(ReadMember(), parent.IsInToSort || record.Dat == DatStatus.InToSort);
                record.ReadTail(_reader);
                if (!record.IsDirectory) _routing.Observe(record, parent.IsInToSort);
                folder.Items.Add(_items.Count);
                _items.Add(new Item
                {
                    Folder = folder, Offset = start, End = stream.Position,
                    First = _files, Count = count, Archive = record.IsDirectory,
                    SameName = folder.LastName != null &&
                        RVSorters.CompareName(folder.LastType, folder.LastName, type, record.Name) == 0,
                    Game = (record.FlagsRead & RvFile.FileFlags.HasGame) != 0,
                    Inspect = record.Got == GotStatus.Corrupt || !string.IsNullOrEmpty(record.FileName) ||
                        (record.Got == GotStatus.Got && record.Dat == DatStatus.InDatCollect && record.Repack)
                });
                folder.LastName = record.Name;
                folder.LastType = type;
                _files = checked(_files + count);
                return true;
            }

            private CacheEntry ReadMember()
            {
                var member = CacheEntry.ReadHeader(_reader);
                _reader.Validate(member.FlagsRead);
                if (member.IsDirectory) throw new InvalidDataException("Expected an archive member.");
                member.ReadTail(_reader);
                return member;
            }

            private void VisitMembers(Action<int, int, CacheEntry> visit)
            {
                for (int id = 0; id < _items.Count; id++)
                {
                    _token.ThrowIfCancellationRequested();
                    Item item = _items[id];
                    if (RvFile.treeType(item.Folder.Node) == RvTreeRow.TreeSelect.UnSelected) continue;
                    if (_reader.BaseStream.Position != item.Offset)
                        _reader.BaseStream.Position = item.Offset;
                    var record = CacheEntry.ReadHeader(_reader);
                    if (record.IsDirectory)
                    {
                        for (int i = 0; i < item.Count; i++)
                            visit(id, item.First + i, ReadMember());
                        record.ReadTail(_reader);
                    }
                    else
                    {
                        record.ReadTail(_reader);
                        visit(id, item.First, record);
                    }
                }
            }
        }
    }
}
