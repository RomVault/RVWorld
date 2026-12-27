using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace RomVaultCore.RvDB
{
    // One session owns the read handle and its offsets. Never reuse offsets
    // across a cache rewrite.
    public sealed partial class CacheBrowser : IDisposable
    {
        public const int PageSize = 1024;
        private BinaryReader _reader;
        private readonly Dictionary<long, DirectoryRange> _directories = new Dictionary<long, DirectoryRange>();
        private string _path;
        private readonly DateTime _modified;
        private readonly long _length;
        private readonly object _generation = new object();
        private int _progress;

        private struct DirectoryRange
        {
            public long Parent;
            public long End;
            public long FirstChild;
            public long Tail;
            public long[] MorePages;
            public long Files;
            public long Present;
            public long Missing;
        }

        public CacheEntry Root { get; }
        public IReadOnlyList<CacheEntry> RepairDestinations { get; }
        public int DirectoryCount => _directories.Count;

        public CacheBrowser(string path, CancellationToken cancellation, IProgress<int> progress = null)
        {
            _path = Path.GetFullPath(path);
            _modified = File.GetLastWriteTimeUtc(_path);
            _reader = OpenReader();
            try
            {
                _length = _reader.BaseStream.Length;
                if (_reader.ReadInt32() != 3)
                    throw new InvalidDataException("Browsing requires a version 3 cache.");

                var toSort = new List<CacheEntry>();
                Root = Index(0, -1, cancellation, progress, toSort);
                RepairDestinations = FindDestinations(toSort);
                if (_reader.ReadUInt64() != DB.EndCacheMarker || _reader.BaseStream.Position != _reader.BaseStream.Length)
                    throw new InvalidDataException("Invalid end of cache.");
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        // Mirror DB.UpdateFixToSortStatus and GetToSort* fallbacks. Only
        // destinations have to participate even when the user omitted them.
        private static IReadOnlyList<CacheEntry> FindDestinations(List<CacheEntry> roots)
        {
            const RvFile.ToSortDirType required = RvFile.ToSortDirType.ToSortPrimary | RvFile.ToSortDirType.ToSortCache;
            bool legacy = !roots.Exists(entry => (entry.ToSort & required) == required);
            var result = new List<CacheEntry>();
            RvFile.ToSortDirType found = RvFile.ToSortDirType.None;
            foreach (var entry in roots)
            {
                var roles = legacy ? entry.ToSort | entry.LegacyToSort : entry.ToSort;
                if ((roles & ~found) == 0) continue;
                result.Add(entry);
                found |= roles;
            }
            if ((found & required) != required && roots.Count > 0 && !result.Contains(roots[0]))
                result.Insert(0, roots[0]);
            return result.AsReadOnly();
        }

        private BinaryReader OpenReader()
        {
            return new BinaryReader(new FileStream(_path, FileMode.Open, FileAccess.Read,
                FileShare.Read | FileShare.Delete, 65536));
        }

        private void CheckSnapshot()
        {
            var info = new FileInfo(_path);
            if (!info.Exists || info.Length != _length || info.LastWriteTimeUtc != _modified)
                throw new IOException("The cache changed. Reopen it before continuing.");
        }

        private CacheEntry Index(int depth, long parent, CancellationToken cancellation, IProgress<int> progress,
            List<CacheEntry> toSort = null)
        {
            cancellation.ThrowIfCancellationRequested();
            if (depth > 512)
                throw new InvalidDataException("Cache nesting is too deep.");

            CacheEntry entry = CacheEntry.ReadHeader(_reader, depth == 0);
            if (!entry.IsDirectory)
            {
                entry.ReadTail(_reader);
                return entry;
            }

            var range = new DirectoryRange { Parent = parent, FirstChild = _reader.BaseStream.Position };
            int percent = (int)(100.0 * range.FirstChild / _reader.BaseStream.Length);
            if (percent > _progress)
            {
                _progress = percent;
                progress?.Report(percent);
            }

            List<long> pages = null;
            for (int i = 0; i < entry.Children; i++)
            {
                if (i > 0 && i % PageSize == 0)
                {
                    if (pages == null) pages = new List<long>();
                    pages.Add(_reader.BaseStream.Position);
                }
                CacheEntry child = Index(depth + 1, entry.Offset, cancellation, progress);
                if (i > 0) toSort?.Add(child);
                if (child.IsDirectory)
                {
                    range.Files += child.Files;
                    range.Present += child.Present;
                    range.Missing += child.Missing;
                }
                else
                {
                    range.Files++;
                    if (child.Got == GotStatus.Got) range.Present++;
                    if (child.Got == GotStatus.NotGot && child.Dat == DatStatus.InDatCollect) range.Missing++;
                }
            }

            range.MorePages = pages?.ToArray();
            range.Tail = _reader.BaseStream.Position;
            entry.ReadTail(_reader);
            range.End = _reader.BaseStream.Position;
            _directories.Add(entry.Offset, range);
            AddCounts(ref entry, range);
            return entry;
        }

        private void AddCounts(ref CacheEntry entry, DirectoryRange range)
        {
            entry.Generation = _generation;
            entry.End = range.End;
            entry.Files = range.Files;
            entry.Present = range.Present;
            entry.Missing = range.Missing;
        }

        // Calls on a session must be serialized. Returned pages own no stream.
        public CacheEntry[] ReadPage(CacheEntry directory, int page, CancellationToken cancellation)
        {
            CheckSnapshot();
            if (directory.Generation != _generation || !directory.IsDirectory || !_directories.TryGetValue(directory.Offset, out DirectoryRange range))
                throw new ArgumentException("Expected an indexed directory.", nameof(directory));
            if (page < 0 || page > (range.MorePages?.Length ?? 0))
                throw new ArgumentOutOfRangeException(nameof(page));

            _reader.BaseStream.Position = page == 0 ? range.FirstChild : range.MorePages[page - 1];
            int count = Math.Min(PageSize, directory.Children - page * PageSize);
            var result = new CacheEntry[count];
            for (int i = 0; i < count; i++)
            {
                cancellation.ThrowIfCancellationRequested();
                result[i] = ReadEntry();
            }

            long end = page < (range.MorePages?.Length ?? 0) ? range.MorePages[page] : range.Tail;
            if (_reader.BaseStream.Position != end)
                throw new InvalidDataException("Cache changed during browsing.");
            return result;
        }

        private CacheEntry ReadEntry()
        {
            CacheEntry child = CacheEntry.ReadHeader(_reader, false);
            if (child.IsDirectory)
            {
                DirectoryRange nested = _directories[child.Offset];
                _reader.BaseStream.Position = nested.Tail;
                AddCounts(ref child, nested);
            }
            child.ReadTail(_reader);
            return child;
        }

        public void Dispose() => _reader.Dispose();
    }
}
