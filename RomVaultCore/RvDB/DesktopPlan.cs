using System;
using System.IO;
using System.Threading;
using static RomVaultCore.RvDB.CacheBrowser;

namespace RomVaultCore.RvDB
{
    internal sealed partial class DesktopCache
    {
        private Plan _plan;

        // A plan keeps ordinals, source links and folder paths between the
        // normal Find Fixes and Fix Files commands. No index file stays open.
        private sealed class Plan : IDisposable
        {
            private readonly BranchReader _reader;
            internal readonly RepairPages Pages;
            internal RvFile Root;
            internal ReportStatus Totals;

            internal Plan(string path, CancellationToken token)
            {
                _reader = new BranchReader(path, token);
                Pages = _reader.Pages = new RepairPages(_reader, token);
            }

            internal void Load(CacheOperation operation)
            {
                operation.Load(_reader);
                _reader.DeferChild = null;
                Root = DB.DirRoot;
                if (Root.ChildCount < 2 || Root.Child(0).Name != "RomVault" || !string.IsNullOrEmpty(Root.Name))
                    throw new InvalidDataException("Expected a complete RomVault cache with a ToSort root.");
            }

            public void Dispose()
            {
                Pages.Dispose();
                _reader.Dispose();
            }
        }

        private void DiscardPlan()
        {
            _plan?.Dispose();
            _plan = null;
        }

        private void Find(ThreadWorker worker, CancellationToken token, IProgress<string> progress)
        {
            RepairStatus.ReportStatusReset();
            var plan = new Plan(_path, token);
            try
            {
                using (var operation = new CacheOperation(token, progress, worker))
                {
                    plan.Load(operation);
                    plan.Totals = plan.Pages.Find(_path, progress);
                    operation.CheckResult();
                }
                CheckSnapshot();
                ShowResults(plan.Pages.Results);
                _plan = plan;
            }
            catch
            {
                plan.Dispose();
                throw;
            }
        }
    }
}
