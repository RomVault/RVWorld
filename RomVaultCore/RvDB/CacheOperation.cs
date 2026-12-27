using System;
using System.IO;
using System.Threading;
using RomVaultCore.FindFix;
using RomVaultCore.Scanner;

namespace RomVaultCore.RvDB
{
    // RomVault workers share process-wide state. A browser operation owns it
    // only while running, and never swaps out a live editable database.
    internal sealed class CacheOperation : IDisposable
    {
        private readonly ReportError.MessageDialog _dialog = ReportError.Dialog;
        private readonly ReportError.ShowError _errorForm = ReportError.ErrorForm;
        private readonly EScanLevel _level = FileScanning.EScanLevel;
        private readonly bool _timer = Settings.rvSettings.CacheSaveTimerEnabled;
        private readonly CancellationToken _token;
        private readonly IProgress<string> _progress;
        private string _error;
        private readonly RvFile _previous = DB.DirRoot;
        private readonly ThreadWorker _owner;

        internal CacheOperation(CancellationToken token, IProgress<string> progress) : this(token, progress, null) { }

        internal CacheOperation(CancellationToken token, IProgress<string> progress, ThreadWorker owner)
        {
            if ((_previous != null && (owner == null || !(_previous is CachedDirectory))) || DB.ThWrk != null || FileScanning.StartAt != null)
                throw new InvalidOperationException("Another database is already active.");

            _owner = owner;
            _token = token;
            _progress = progress;
            RepairStatus.InitStatusCheck();
            DBVersion.VersionNow = DBVersion.Version;
            Settings.rvSettings.CacheSaveTimerEnabled = false;
            ReportError.Dialog = (message, _) => Fail(message);
            ReportError.ErrorForm = Fail;
        }

        private void Fail(string message)
        {
            Interlocked.CompareExchange(ref _error, message, null);
        }

        internal void Load(CacheBrowser.BranchReader reader)
        {
            _progress?.Report("Loading selected directories…");
            DB.DivideProgress = Math.Max(1, reader.BaseStream.Length / 1000);
            DB.ThWrk = new ThreadWorker(null);
            DB.DirRoot = new CacheBrowser.BranchRoot(reader);
            DB.ThWrk = null;
            if (reader.ReadUInt64() != DB.EndCacheMarker || reader.BaseStream.Position != reader.BaseStream.Length)
                throw new InvalidDataException("Invalid end of cache.");

            DB.NormalizeToSortRoots();
            DB.UpdateFixToSortStatus(DB.DirRoot);
            CheckResult();
        }

        internal void Run(WorkerStart action)
        {
            CheckResult();
            var worker = new ThreadWorker(action);
            var timer = System.Diagnostics.Stopwatch.StartNew();
            worker.wReport = message =>
            {
                if (message is bgwShowFix || message is bgwShowFixError || message is bgwProgress)
                    _owner?.Report(message);
                if (message is bgwShowError error)
                    Fail(error.filename + " " + error.error);
                if (message is bgwTextError textError)
                    Fail(textError.Text);
                if (message is bgwText text && timer.ElapsedMilliseconds >= 200)
                {
                    _progress?.Report(text.Text);
                    timer.Restart();
                }
            };
            try
            {
                using (_token.Register(worker.Cancel))
                    action(worker);
                CheckResult();
            }
            finally
            {
                worker.wReport = null;
            }
        }

        internal void CheckResult()
        {
            _token.ThrowIfCancellationRequested();
            if (_error != null) throw new IOException(_error);
        }

        public void Dispose()
        {
            DB.DirRoot = _previous;
            FileScanning.StartAt = null;
            DB.ThWrk = null;
            ClearPartial.checkGroups.Clear();
            FileScanning.EScanLevel = _level;
            Settings.rvSettings.CacheSaveTimerEnabled = _timer;
            ReportError.Dialog = _dialog;
            ReportError.ErrorForm = _errorForm;
        }
    }
}
