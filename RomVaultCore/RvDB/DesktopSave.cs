using System;
using System.IO;
using System.Threading;

namespace RomVaultCore.RvDB
{
    internal sealed partial class DesktopCache
    {
        private FileStream LockSnapshot()
        {
            CheckSnapshot();
            if (_path != Path.GetFullPath(Settings.rvSettings.CacheFile) ||
                (File.GetAttributes(_path) & (FileAttributes.ReadOnly | FileAttributes.ReparsePoint)) != 0)
                throw new IOException("The configured cache must be a writable file. Check the path and reopen RomVault.");
            return new FileStream(_path + ".paged.lock", FileMode.CreateNew, FileAccess.Write,
                FileShare.None, 4096, FileOptions.DeleteOnClose);
        }

        internal void Save(RvFile root)
        {
            using (LockSnapshot())
                Publish(root, null, new ThreadWorker(null), CancellationToken.None);
        }

        private void Publish(RvFile root, DesktopCache.RepairPages pages, ThreadWorker worker, CancellationToken token)
        {
            string staging = _path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            CheckSnapshot();
            try
            {
                worker.Report(new bgwText("Saving cache"));
                using (var output = new FileStream(staging, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1048576))
                {
                    using (var writer = new DesktopCache.PageWriter(output, pages))
                    {
                        writer.Write(DBVersion.Version);
                        root.Write(writer);
                        writer.Write(DB.EndCacheMarker);
                    }
                    output.Flush(true);
                }
                token.ThrowIfCancellationRequested();
                worker.Report(new bgwText("Checking the replacement cache"));
                var next = Load(staging, worker);
                if (next == null) throw new InvalidDataException("Invalid replacement cache.");

                token.ThrowIfCancellationRequested();
                CheckSnapshot();
                DiscardPlan();
                pages?.CloseSource();
                lock (_page)
                {
                    // Windows needs the previous backup to be closed. An old
                    // grid row can still paint until the UI processes Finish.
                    ClosePages();
                    string backup = _path + "Backup";
                    File.Replace(staging, _path, backup);
                    next.Cache._path = _path;
                    _path = backup;
                    _retired = true;
                }
                next.Cache.AcceptTreeEdits();
                DB.DirRoot = next;
                DB.NormalizeToSortRoots();
                DB.UpdateFixToSortStatus(next);
            }
            finally
            {
                File.Delete(staging);
            }
        }
    }
}
