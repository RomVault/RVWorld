using RomVaultCore.FindFix;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RomVaultCore.RvDB
{
    public sealed partial class CacheBrowser
    {
        internal sealed partial class RepairPages
        {
            private byte[] _status;
            private int[] _next;

            private sealed class Member : RvFile
            {
                internal readonly int Id;
                internal readonly int Ordinal;

                internal Member(BinaryReader reader, int id, int ordinal, List<RvDat> dats, RvFile parent)
                    : base(reader, dats, parent)
                {
                    Id = id;
                    Ordinal = ordinal;
                }
            }

            internal ReportStatus Find(string path, IProgress<string> progress)
            {
                _reader.DeferChild = null;
                _status = new byte[_files];
                _next = new int[_files];
                int count = 1 + _files / 65536;
                bool completeOnly = Settings.rvSettings.DatRules.Any(rule => rule.CompleteOnly);
                if (_routing.NeedsSecondaryPass)
                {
                    progress?.Report("Connecting secondary hashes…");
                    VisitMembers((_, __, entry) => _routing.Connect(entry));
                }

                using (var buckets = new RepairBuckets(path + "." + Guid.NewGuid().ToString("N") + ".index", count))
                {
                    progress?.Report("Partitioning selected files…");
                    using (var source = new BinaryReader(new FileStream(path, FileMode.Open, FileAccess.Read,
                        FileShare.Read | FileShare.Delete, 65536)))
                    {
                        VisitMembers((id, ordinal, entry) =>
                        {
                            if (entry.Got == GotStatus.FileLocked) return;
                            if (!completeOnly && _routing.IsolatedCorrect(entry, _items[id].Folder.Node.IsInToSort))
                            {
                                _status[ordinal] = (byte)RepStatus.Correct;
                                return;
                            }
                            int partition = _routing.Partition(entry, count);
                            if (source.BaseStream.Position != entry.Offset) source.BaseStream.Position = entry.Offset;
                            int length = checked((int)(_reader.BaseStream.Position - entry.Offset));
                            buckets.Add(partition, id, ordinal, source, length);
                        });
                    }

                    var totals = new ReportStatus();
                    for (int i = 0; i < count; i++)
                    {
                        _token.ThrowIfCancellationRequested();
                        progress?.Report($"Finding fixes… {i + 1:N0} of {count:N0}");
                        Match(buckets, i, totals);
                    }
                    if (completeOnly)
                        CheckSets(DB.DirRoot.Child(0));
                    if (_incomplete.Count != 0)
                    {
                        totals = new ReportStatus();
                        for (int i = 0; i < count; i++)
                        {
                            _token.ThrowIfCancellationRequested();
                            progress?.Report($"Checking incomplete sets… {i + 1:N0} of {count:N0}");
                            Match(buckets, i, totals);
                        }
                    }
                    CheckZeros(totals);
                    return totals;
                }
            }

            private void Match(RepairBuckets buckets, int index, ReportStatus totals)
            {
                var got = new List<RvFile>();
                var missing = new List<RvFile>();
                RvFile parent = null;
                int last = -1;
                buckets.Read(index, input =>
                {
                    _token.ThrowIfCancellationRequested();
                    int id = input.ReadInt32();
                    int ordinal = input.ReadInt32();
                    Item item = _items[id];
                    if (id != last)
                    {
                        parent = item.Folder.Node;
                        if (item.Archive)
                            parent = new RvFile(FileType.Zip) { DatStatus = parent.DatStatus, Parent = parent };
                        last = id;
                    }
                    var member = new Member(input, id, ordinal, item.Folder.Dats, parent);
                    (member.GotStatus == GotStatus.NotGot ? missing : got).Add(member);
                });

                var groups = RepairPartition.Match(got, missing);
                foreach (var group in groups)
                {
                    if (_incomplete.Count != 0) Recheck(group);
                    // Link in matching order. A negative last link encodes
                    // the head so any member can reconstruct its own family.
                    Member first = null, previous = null;
                    foreach (var file in group.Files)
                    {
                        if (!(file is Member m)) continue; // synthetic zero
                        if (first == null) first = m;
                        if (previous != null) _next[previous.Ordinal] = m.Ordinal + 1;
                        previous = m;
                    }
                    if (previous != null) _next[previous.Ordinal] = ~first.Ordinal;
                }
                foreach (Member member in got.Concat(missing))
                {
                    if (_incomplete.Count == 0 && member.IsInToSort && member.Size == 0 && _items[member.Id].Archive)
                    {
                        if (!_zeroEntries.TryGetValue(member.Id, out var zeros))
                            _zeroEntries[member.Id] = zeros = new List<int>();
                        zeros.Add(member.Ordinal);
                    }
                    _status[member.Ordinal] = (byte)member.RepStatus;
                    totals.RepStatusAddRemove(member.RepStatus, 1, member.MIAStatus);
                    member.Parent.DetachStatus(member);
                }
            }
        }
    }
}
