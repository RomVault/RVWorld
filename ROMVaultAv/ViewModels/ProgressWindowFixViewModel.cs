using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RomVaultCore;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using static RomVaultAv.ViewModels.ProgressWindowViewModel;

namespace RomVaultAv.ViewModels;

public partial class ProgressWindowFixViewModel : ViewModelBase
{



    [ObservableProperty]
    public string title = "Fixing Files";

    [ObservableProperty]
    public string line1 = "Starting operation...";


    [ObservableProperty]
    public int progress1Max = 100;

    [ObservableProperty]
    public int progress1Value = 0;


    [ObservableProperty]
    public string buttonText = "Cancel";

    [ObservableProperty]
    public bool buttonEnabled = true;


    public ObservableCollection<ProgressFixStatus> DataGridItems { get; } = new ObservableCollection<ProgressFixStatus>();

    /// <summary>
    /// Raised on the UI thread when the window should close.
    /// </summary>
    public event EventHandler? CloseRequested;

    /// <summary>
    /// True once the job has finished and the window is only waiting for the user to press Close.
    /// </summary>
    public bool IsDone => _bDone;
    public Func<IProgress<string>, CancellationToken, Task<string?>>? AfterFix { get; set; }
    private CancellationTokenSource? _save;

    [ObservableProperty] public partial bool Saving { get; set; }


    [RelayCommand]
    private void Cancel()
    {
        if (_bDone)
        {
            DoClose();
            return;
        }

        ButtonText = "Cancelling";
        ButtonEnabled = false;
        if (_save != null)
            _save.Cancel();
        else
            _thWrk?.Cancel();
    }

    private bool _bDone;
    private readonly bool _closeOnExit;
    private readonly ThreadWorker? _thWrk;
    private readonly Finished? _funcFinished;

    // Fix rows arrive from the worker thread at a high rate, so (like the WinForms virtual grid + timer)
    // they are queued here and added to the grid in batches by _flushTimer.
    private readonly object _pendingLock = new object();
    private List<ProgressFixStatus> _pendingRows = new List<ProgressFixStatus>();
    private ProgressFixStatus? _lastRow;
    private DispatcherTimer? _flushTimer;

    public ProgressWindowFixViewModel()
    { }

    public ProgressWindowFixViewModel(WorkerStart function, Finished funcFinished, bool closeOnExit)
    {
        _funcFinished = funcFinished;
        _thWrk = new ThreadWorker(function);
        _closeOnExit = closeOnExit;
    }

    public void OnWindowOpened()
    {
        if (_thWrk == null)
            return;
        _flushTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(250), DispatcherPriority.Background, (_, _) => FlushPendingRows());
        _flushTimer.Start();
        _thWrk.wReport = BgwProgressChanged;
        _thWrk.wFinal = BgwRunWorkerCompleted;
        _thWrk.StartAsync();
    }

    /// <summary>
    /// Called on the worker thread.
    /// </summary>
    private void BgwProgressChanged(object e)
    {
        if (e is bgwShowFix bgwSf)
        {
            ProgressFixStatus row = new ProgressFixStatus
            {
                FixDir = bgwSf.FixDir,
                FixZip = bgwSf.FixZip,
                FixFile = bgwSf.FixFile,
                FixSize = bgwSf.Size,
                FixStatus = bgwSf.Dir,
                FromDir = bgwSf.SourceDir,
                FromZip = bgwSf.SourceZip,
                FromFile = bgwSf.SourceFile
            };
            lock (_pendingLock)
            {
                _pendingRows.Add(row);
                _lastRow = row;
            }
            return;
        }

        if (e is bgwShowFixError bgwSFE)
        {
            // Capture the row now so the error is applied to the row it belongs to,
            // and update it on the UI thread as it may already be bound to the grid.
            ProgressFixStatus? errorRow;
            lock (_pendingLock)
                errorRow = _lastRow;
            if (errorRow is null)
                return;

            Dispatcher.UIThread.Post(() =>
            {
                errorRow.FixStatus = bgwSFE.FixError;
                errorRow.FromFile = "error";
            });
            return;
        }

        Dispatcher.UIThread.Post(() => UIProgressChanged(e));
    }

    private void FlushPendingRows()
    {
        List<ProgressFixStatus> rows;
        lock (_pendingLock)
        {
            if (_pendingRows.Count == 0)
                return;
            rows = _pendingRows;
            _pendingRows = new List<ProgressFixStatus>();
        }

        foreach (ProgressFixStatus row in rows)
            DataGridItems.Add(row);
    }

    private void UIProgressChanged(object e)
    {
        if (e is bgwProgress bgwProg)
        {
            if (bgwProg.Progress >= 0 && bgwProg.Progress <= Progress1Max)
            {
                Progress1Value = bgwProg.Progress;
            }
            UpdateStatusText();
            return;
        }

        if (e is bgwText bgwT)
        {
            Line1 = bgwT.Text;
            return;
        }

        if (e is bgwSetRange bgwSR)
        {
            Progress1Max = bgwSR.MaxVal >= 0 ? bgwSR.MaxVal : 0;
            Progress1Value = 0;
            UpdateStatusText();
        }
    }

    private void BgwRunWorkerCompleted()
    {
        // wFinal runs on the worker thread; queue behind any pending progress messages.
        Dispatcher.UIThread.Post(UIRunWorkerCompleted);
    }

    private async void UIRunWorkerCompleted()
    {
        _flushTimer?.Stop();
        FlushPendingRows();

        bool review = false;
        if (AfterFix != null && _thWrk?.CancellationPending == false)
        {
            using var cancel = new CancellationTokenSource();
            _save = cancel;
            var updates = new Progress<string>(message =>
            {
                if (_save != cancel || cancel.IsCancellationRequested)
                    return;
                Saving = true;
                Title = "Saving NKDS snapshot";
                Line1 = message;
                ButtonText = "Stop save";
            });
            try
            {
                string? status = await AfterFix(updates, cancel.Token);
                if (status != null)
                {
                    Title = "Fixes complete";
                    Line1 = status;
                }
            }
            catch (Exception ex)
            {
                review = true;
                Title = "Fixes complete · Check NKDS Snapshots";
                Line1 = ex is OperationCanceledException
                    ? "Snapshot stopped. Repairs remain on disk. Check NKDS Snapshots for a pending save."
                    : $"Repairs remain on disk. {ex.Message}";
            }
            finally
            {
                Saving = false;
                _save = null;
            }
        }

        if (!_closeOnExit || review)
        {
            ButtonText = "Close";
            ButtonEnabled = true;
            _bDone = true;
            return;
        }

        DoClose();
    }

    private void DoClose()
    {
        _funcFinished?.Invoke();
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    private void UpdateStatusText()
    {
        int range = Progress1Max;
        int percent = range > 0 ? Progress1Value * 100 / range : 0;

        Title = $"Fixing Files - {percent}% complete";
    }
}

public partial class ProgressFixStatus : ObservableObject
{
    public string? FixDir { get; set; }
    public string? FixZip { get; set; }
    public string? FixFile { get; set; }
    public string? FixSize { get; set; }

    // Updated after the row is shown when a bgwShowFixError arrives.
    [ObservableProperty]
    private string? fixStatus;

    public string? FromDir { get; set; }
    public string? FromZip { get; set; }

    [ObservableProperty]
    private string? fromFile;
}
