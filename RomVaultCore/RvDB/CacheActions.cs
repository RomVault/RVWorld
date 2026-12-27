using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using RomVaultCore.FindFix;
using RomVaultCore.FixFile;
using RomVaultCore.Scanner;

namespace RomVaultCore.RvDB
{
    public sealed partial class CacheBrowser
    {
        private static readonly object WorkerLock = new object();

        public bool IsConfiguredCache => !string.IsNullOrWhiteSpace(Settings.rvSettings?.CacheFile) &&
            string.Equals(Path.GetFullPath(Settings.rvSettings.CacheFile), _path,
                Path.DirectorySeparatorChar == '\\' ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

        // On success use the returned browser. A declined preview returns
        // this instance without touching the cache or running Fix Files.
        public CacheBrowser Scan(IEnumerable<CacheEntry> directories, EScanLevel level,
            CancellationToken cancellation, IProgress<string> progress = null)
        {
            return Execute(directories, level, null, cancellation, progress);
        }

        public CacheBrowser FindAndFix(IEnumerable<CacheEntry> directories, Func<string, bool> approve,
            CancellationToken cancellation, IProgress<string> progress = null)
        {
            if (approve == null) throw new ArgumentNullException(nameof(approve));
            return Execute(directories, EScanLevel.Level2, approve, cancellation, progress);
        }

        private CacheBrowser Execute(IEnumerable<CacheEntry> directories, EScanLevel level,
            Func<string, bool> approve, CancellationToken token, IProgress<string> progress)
        {
            bool repair = approve != null;
            lock (WorkerLock)
            {
                token.ThrowIfCancellationRequested();
                CheckSnapshot();
                if (!IsConfiguredCache)
                    throw new InvalidOperationException("Open the configured cache from the RomVault working directory to scan or repair.");

                if ((File.GetAttributes(_path) & (FileAttributes.ReadOnly | FileAttributes.ReparsePoint)) != 0)
                    throw new IOException("Use a writable cache file directly for scans and repairs.");

                using (new FileStream(_path + ".paged.lock", FileMode.CreateNew, FileAccess.Write,
                    FileShare.None, 4096, FileOptions.DeleteOnClose))
                using (var operation = new CacheOperation(token, progress))
                using (var reader = new BranchReader(this, directories, repair, token))
                {
                    operation.Load(reader);
                    if (reader.Branches.Count != reader.ExpectedCount || DB.DirRoot.ChildCount == 0 ||
                        DB.DirRoot.Child(0).Name != "RomVault" || !string.IsNullOrEmpty(DB.DirRoot.Name))
                        throw new InvalidDataException("Expected a complete selection under the RomVault root.");

                    var restore = new List<RvTreeRow>();
                    foreach (var branch in reader.Branches)
                    {
                        RvFile node = branch.Value;
                        if (node.Tree == null || node.FileType != FileType.Dir)
                            throw new InvalidDataException("Expected a cache tree directory.");

                        // Explicitly opening an unchecked branch is temporary.
                        // Preserve locks and the saved state of descendants.
                        if (node.Tree.Checked == RvTreeRow.TreeSelect.UnSelected && reader.ExplicitSelection.Contains(branch.Key))
                        {
                            restore.Add(node.Tree);
                            node.Tree.SetChecked(RvTreeRow.TreeSelect.Selected, true);
                        }
                        if ((node.IsInToSort || node.GotStatus == GotStatus.Got) && !Directory.Exists(node.FullNameCase))
                            throw new IOException("Directory unavailable: " + node.FullNameCase);
                    }

                    CheckSnapshot();
                    if (repair)
                    {
                        if (DB.DirRoot.ChildCount < 2)
                            throw new InvalidDataException("No ToSort root in the cache.");
                        progress?.Report("Finding fixes…");
                        operation.Run(FindFixes.ScanFiles);
                        if (!RepairStatus.IsRepairStatusSet)
                            throw new InvalidOperationException("Find Fixes did not complete.");

                        ReportStatus status = DB.DirRoot.DirStatus;
                        string summary = $"Fixable files  {status.CountCanBeFixed():N0}\n" +
                            $"Deletions  {status.Get(RepStatus.Delete):N0}\n" +
                            $"Moves to ToSort  {status.Get(RepStatus.MoveToSort):N0}\n" +
                            $"Moves to Corrupt  {status.Get(RepStatus.MoveToCorrupt):N0}\n" +
                            $"Files needed for fixes  {status.Get(RepStatus.NeededForFix):N0}\n" +
                            $"Renames  {status.Get(RepStatus.Rename):N0}\n\n" +
                            string.Join("\n", reader.Branches.Values.Select(node => node.FullNameCase));
                        if (!approve(summary)) return this;
                        CheckSnapshot();
                        progress?.Report("Applying repairs…");
                        operation.Run(Fix.PerformFixes);
                        if (!RepairStatus.IsRepairStatusSet)
                            throw new IOException("Repairs did not complete. Rescan the selected directories.");
                    }
                    else
                    {
                        progress?.Report("Scanning directories…");
                        FileScanning.EScanLevel = level;
                        operation.Run(FileScanning.ScanFiles);
                    }

                    foreach (var tree in restore)
                        tree.SetChecked(RvTreeRow.TreeSelect.UnSelected, true);
                    return Commit(reader, token, progress);
                }
            }
        }
    }
}
