using System;
using System.Collections.Generic;
using RomVaultCore.RvDB;
using RVUtils;
using Key = RomVaultCore.FindFix.DiskHashIndex.Key;
using Location = RomVaultCore.FindFix.DiskHashIndex.Location;

namespace RomVaultCore.FindFix
{
    internal sealed partial class DiskFindFixes
    {
        private readonly ThreadWorker _worker;
        private readonly DiskHashIndex _index;
        private readonly List<RvFile> _parents = new List<RvFile>();
        private readonly RvFile _zero = RvFile.MakeFileZero();

        public int Count { get; private set; }
        public FileGroup ZeroGroup => _zero.FileGroup;

        public DiskFindFixes(ThreadWorker worker, DiskHashIndex index)
        {
            _worker = worker;
            _index = index;
        }

        private void CheckCancel()
        {
            if (_worker.CancellationPending)
                throw new OperationCanceledException();
        }

        private RvFile Resolve(Location location) => location.Directory < 0
            ? _zero : _parents[location.Directory].Child(location.Child);

        private FileGroup Match(RvFile file, Key key, byte[] digest)
        {
            if (digest == null)
                return null;

            // Chains run newest first. The in-memory indexes are stable in
            // CRC order, so prefer the lowest CRC and the oldest equal group.
            FileGroup match = null;
            foreach (Location candidate in _index.Candidates(key, digest))
            {
                CheckCancel();
                FileGroup group = Resolve(candidate).FileGroup;
                if (ByteUtils.ByteArrCompare(digest, Digest(group, key)) != 0)
                    continue;
                if (key >= Key.AltCRC ? !FileGroup.FindAltExactMatch(group, file) : !group.FindExactMatch(file))
                    continue;
                if (match == null || ByteUtils.ByteArrCompare(group.CRC, match.CRC) <= 0)
                    match = group;
            }
            return match;
        }

        private static byte[] Digest(FileGroup group, Key key)
        {
            switch (key)
            {
                case Key.CRC: return group.CRC;
                case Key.SHA1: return group.SHA1;
                case Key.MD5: return group.MD5;
                case Key.AltCRC: return group.AltCRC;
                case Key.AltSHA1: return group.AltSHA1;
                case Key.AltMD5: return group.AltMD5;
                default: throw new ArgumentOutOfRangeException(nameof(key));
            }
        }

        // Tree coordinates are valid only during Find Fixes, before repairs
        // can insert, remove or reorder children. Revisit missing files in place.
        private void Visit(RvFile directory, bool selected, bool grouping, Action<RvFile> missing)
        {
            if (directory.Tree != null)
                selected = directory.Tree.Checked != RvTreeRow.TreeSelect.UnSelected;

            int parent = -1;
            for (int i = 0; i < directory.ChildCount; i++)
            {
                CheckCancel();
                RvFile file = directory.Child(i);
                if (file.IsDirectory)
                {
                    Visit(file, selected, grouping, missing);
                    continue;
                }
                if (!selected || !file.IsFile) continue;
                if (file.GotStatus == GotStatus.NotGot)
                {
                    missing(file);
                    continue;
                }
                if (!grouping || (file.GotStatus != GotStatus.Got && file.GotStatus != GotStatus.Corrupt) || file.CRC == null)
                    continue;

                FileGroup group = Match(file, Key.CRC, file.CRC);
                if (group != null)
                {
                    group.MergeFileIntoGroup(file);
                    continue;
                }
                if (parent < 0)
                {
                    parent = _parents.Count;
                    _parents.Add(directory);
                }
                file.MarkSingleton();
                _index.Add(Key.CRC, file.CRC, new Location(parent, i));
                Count++;
            }
        }
    }
}
