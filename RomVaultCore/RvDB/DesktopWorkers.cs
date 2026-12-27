using RomVaultCore.Scanner;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace RomVaultCore.RvDB
{
    internal sealed partial class DesktopCache
    {
        private sealed class Progress : IProgress<string>
        {
            private readonly ThreadWorker _worker;
            internal Progress(ThreadWorker worker) { _worker = worker; }
            public void Report(string message) => _worker.Report(new bgwText(message));
        }

        internal void FindFixes(ThreadWorker worker) => Run(worker, Find);
        internal void FixFiles(ThreadWorker worker) => Run(worker, Apply);

        private void Run(ThreadWorker worker, Action<ThreadWorker, CancellationToken, IProgress<string>> action)
        {
            using (var cancellation = new CancellationTokenSource())
            {
                worker.wCancel += cancellation.Cancel;
                try
                {
                    if (worker.CancellationPending) return;
                    using (LockSnapshot())
                        action(worker, cancellation.Token, new Progress(worker));
                    worker.Report(new bgwText("Complete"));
                }
                catch (Exception ex)
                {
                    string message = ex is OperationCanceledException ? "Cancelled." : ex.Message;
                    worker.Report(new bgwTextError(message));
                    worker.Report(new bgwShowError(_path, message));
                    worker.CancellationPending = true;
                }
                finally
                {
                    worker.wCancel -= cancellation.Cancel;
                    worker.Finished = true;
                }
            }
        }

        private void Apply(ThreadWorker worker, CancellationToken token, IProgress<string> progress)
        {
            using (var plan = _plan ?? throw new InvalidOperationException("Run Find Fixes before fixing files."))
            {
                _plan = null;
                ShowResults(null);
                plan.Pages.Resume(token);
                plan.Pages.OpenOutput(_path);
                using (var operation = new CacheOperation(token, progress, worker))
                {
                    DB.DirRoot = plan.Root;
                    CheckRoots(plan.Root);
                    worker.Report(new bgwSetRange(plan.Totals.CountCanBeFixed()));
                    operation.Run(plan.Pages.Apply);
                }
                Publish(plan.Root, plan.Pages, worker, token);
            }
        }

        internal void Scan(ThreadWorker worker)
        {
            string start = FileScanning.StartAt?.TreeFullName;
            FileScanning.StartAt = null;
            Run(worker, (owner, token, progress) =>
            {
                RepairStatus.ReportStatusReset();
                using (var plan = new Plan(_path, token))
                {
                    using (var operation = new CacheOperation(token, progress, owner))
                    {
                        plan.Load(operation);
                        if (start != null)
                            FileScanning.StartAt = Locate(plan.Root, start) ??
                                throw new IOException("The selected directory has changed.");
                        CheckRoots(plan.Root);
                        plan.Pages.OpenOutput(_path);
                        operation.Run(FileScanning.ScanFiles);
                    }
                    Publish(plan.Root, plan.Pages, owner, token);
                }
            });
        }

        private static RvFile Locate(RvFile node, string path)
        {
            if (node.Tree != null && node.TreeFullName == path) return node;
            foreach (RvFile child in node.Directories())
            {
                var found = Locate(child, path);
                if (found != null) return found;
            }
            return null;
        }

        private static void CheckRoots(RvFile root)
        {
            if (FileScanning.StartAt != null)
            {
                CheckAvailable(FileScanning.StartAt);
                return;
            }
            foreach (RvFile node in root.Directories())
                if (node.Tree?.Checked != RvTreeRow.TreeSelect.UnSelected)
                    CheckAvailable(node);
        }

        private static void CheckAvailable(RvFile node)
        {
            if ((node.IsInToSort || node.GotStatus == GotStatus.Got) && !Directory.Exists(node.FullNameCase))
                throw new IOException("Directory unavailable: " + node.FullNameCase);
        }
    }
}
