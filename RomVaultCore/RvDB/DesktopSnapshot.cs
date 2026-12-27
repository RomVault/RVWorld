using System;
using System.IO;

namespace RomVaultCore.RvDB
{
    internal sealed partial class DesktopCache
    {
        private string _path;
        private long _length;
        private DateTime _modified;
        private BinaryReader _input;
        internal static DesktopCache Active => (DB.DirRoot as CachedDirectory)?.Cache;

        internal static CachedDirectory Load(string path, ThreadWorker worker)
        {
            using (var cache = new DesktopCache(path))
            {
                if (cache.ReadInt32() != DBVersion.Version) return null;
                cache._path = Path.GetFullPath(path);
                cache._length = cache.BaseStream.Length;
                cache.AcceptTreeEdits();
                DB.ThWrk = worker;
                DB.DivideProgress = Math.Max(1, cache._length / 1000);
                DBVersion.VersionNow = DBVersion.Version;
                try
                {
                    worker.Report(new bgwSetRange(1000));
                    var root = new CachedDirectory(cache);
                    if (cache.ReadUInt64() != DB.EndCacheMarker || cache.BaseStream.Position != cache._length ||
                        root.ChildCount == 0 || root.Child(0).Name != "RomVault")
                        throw new InvalidDataException("Invalid RomVault cache. Check the backup.");
                    cache.CheckSnapshot();
                    return root;
                }
                finally
                {
                    DB.ThWrk = null;
                }
            }
        }

        internal void CheckSnapshot()
        {
            var info = new FileInfo(_path);
            if (!info.Exists || info.Length != _length || info.LastWriteTimeUtc != _modified)
                throw new IOException("The cache changed. Reopen RomVault before continuing.");
        }

        internal void AcceptTreeEdits() => _modified = File.GetLastWriteTimeUtc(_path);

        private BinaryReader Input
        {
            get
            {
                if (_input == null)
                    _input = new BinaryReader(new FileStream(_path, FileMode.Open, FileAccess.Read,
                        FileShare.ReadWrite | FileShare.Delete, 65536));
                return _input;
            }
        }

        internal void Close()
        {
            DiscardPlan();
            ClosePages();
        }

        internal void ClosePages()
        {
            lock (_page)
            {
                _current = null;
                _input?.Dispose();
                _input = null;
                Array.Clear(_page, 0, _page.Length);
            }
        }
    }
}
