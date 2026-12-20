using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RomVaultCore;
using System;
using System.Collections.ObjectModel;

namespace RomVaultAv.ViewModels;

public partial class ProgressWindowViewModel : ViewModelBase
{
    public delegate void Finished();


    private const double CollapsedHeight = 170;
    private const double ExpandedHeight = 292;

    [ObservableProperty]
    private double windowHeight = CollapsedHeight;

    [ObservableProperty]
    private double windowMinHeight = CollapsedHeight;

    [ObservableProperty]
    private double windowMaxHeight = CollapsedHeight;


    [ObservableProperty]
    public string title = "";

    [ObservableProperty]
    public string line1 = "Starting operation...";

    [ObservableProperty]
    public string line1Progress = "";

    [ObservableProperty]
    public string line2 = "";

    [ObservableProperty]
    public string line3 = "";

    [ObservableProperty]
    public int progress1Max = 100;

    [ObservableProperty]
    public int progress1Value = 0;

    [ObservableProperty]
    public int progress2Max = 100;

    [ObservableProperty]
    public int progress2Value = 0;

    [ObservableProperty]
    public bool progress2Visible = false;

    [ObservableProperty]
    public string buttonText = "Cancel";

    [ObservableProperty]
    public bool buttonEnabled = true;


    public ObservableCollection<ProgressStatus> DataGridItems { get; } = new ObservableCollection<ProgressStatus>();

    private bool _bDone;
    public bool Cancelled { get; private set; }

    /// <summary>
    /// When set, every bgwText message is logged with timings in the grid (columns become Time / Log).
    /// </summary>
    public bool ShowTimeLog { get; }

    /// <summary>
    /// Raised on the UI thread when the window should close.
    /// </summary>
    public event EventHandler? CloseRequested;

    /// <summary>
    /// True once the job has finished and the window is only waiting for the user to press Close.
    /// </summary>
    public bool IsDone => _bDone;

    [RelayCommand]
    private void Cancel()
    {
        if (_bDone)
        {
            DoClose();
            return;
        }

        Cancelled = true;
        ButtonText = "Cancelling";
        ButtonEnabled = false;
        _thWrk?.Cancel();
    }


    private readonly string? _titleRoot;

    // _errorOpen keeps the window open at the end (errors/log shown); _gridOpen tracks the window having been expanded.
    private bool _errorOpen;
    private bool _gridOpen;

    private readonly ThreadWorker? _thWrk;
    private readonly Finished? _funcFinished;

    private readonly DateTime _dateTime = DateTime.Now;
    private DateTime _dateTimeLast;
    private string _lastMessage = "Initializing";

    public ProgressWindowViewModel()
    {
        _dateTimeLast = _dateTime;
    }

    public ProgressWindowViewModel(string titleRoot, WorkerStart function, Finished funcFinished, bool hideCancelButton, bool showTimeLog = false)
    {
        _titleRoot = titleRoot;
        Title = titleRoot;
        _funcFinished = funcFinished;
        _dateTimeLast = _dateTime;
        ShowTimeLog = showTimeLog;
        _thWrk = new ThreadWorker(function);
        if (hideCancelButton)
            HideCancelButton();
    }

    public void OnWindowOpened()
    {
        if (_thWrk == null)
            return;
        _thWrk.wReport = BgwProgressChanged;
        _thWrk.wFinal = BgwRunWorkerCompleted;
        _thWrk.StartAsync();
    }
    private void HideCancelButton()
    {
        ButtonText = "Close";
        ButtonEnabled = false;
    }

    private void BgwProgressChanged(object obj)
    {
        Dispatcher.UIThread.Post(() => UIProgressChanged(obj));
    }

    private void UIProgressChanged(object obj)
    {

        if (obj is int e)
        {
            if (e >= 0 && e <= Progress1Max)
            {
                Progress1Value = e;
            }
            UpdateStatusText();
            return;
        }

        if (obj is bgwText bgwT)
        {
            Line1 = bgwT.Text;
            if (ShowTimeLog)
                TimeLogShow(bgwT.Text);
            return;
        }
        if (obj is bgwSetRange bgwSr)
        {
            Progress1Max = bgwSr.MaxVal >= 0 ? bgwSr.MaxVal : 0;
            Progress1Value = 0;
            UpdateStatusText();
            return;
        }


        if (obj is bgwText2 bgwT2)
        {
            Line2 = bgwT2.Text;
            return;
        }

        if (obj is bgwValue2 bgwV2)
        {
            if (bgwV2.Value >= 0 && bgwV2.Value <= Progress2Max)
            {
                Progress2Value = bgwV2.Value;
            }
            UpdateStatusText2();
            return;
        }

        if (obj is bgwSetRange2 bgwSr2)
        {
            Progress2Max = bgwSr2.MaxVal >= 0 ? bgwSr2.MaxVal : 0;
            Progress2Value = 0;
            UpdateStatusText2();
            return;
        }
        if (obj is bgwRange2Visible bgwR2V)
        {
            // Also controls Line2 and Line1Progress visibility in the view.
            Progress2Visible = bgwR2V.Visible;
            return;
        }


        if (obj is bgwText3 bgwT3)
        {
            Line3 = bgwT3.Text;
            return;
        }

        if (obj is bgwTextError bgwTW)
        {
            _errorOpen = true;
            Line1 = bgwTW.Text;
            if (ShowTimeLog)
                TimeLogShow(bgwTW.Text);
            return;
        }

        if (obj is bgwShowError bgwSE)
        {
            _errorOpen = true;
            OpenGrid();
            DataGridItems.Add(new ProgressStatus
            {
                Error = bgwSE.error,
                FileName = bgwSE.filename,
                IsError = true
            });
        }
    }

    private void OpenGrid()
    {
        if (_gridOpen)
            return;

        _gridOpen = true;
        // Raise the max first so the new min/height are never clamped below it.
        WindowMaxHeight = double.PositiveInfinity;
        WindowMinHeight = ExpandedHeight;
        WindowHeight = ExpandedHeight;
    }

    private void TimeLogShow(string message)
    {
        _errorOpen = true;
        OpenGrid();

        DateTime dtNow = DateTime.Now;
        string total = Math.Round((dtNow - _dateTime).TotalSeconds, 3).ToString();
        string part = Math.Round((dtNow - _dateTimeLast).TotalSeconds, 3).ToString();
        _dateTimeLast = dtNow;

        DataGridItems.Add(new ProgressStatus
        {
            Error = $"{total} s  ,  ({part} s)",
            FileName = $"Completed: {_lastMessage}"
        });
        _lastMessage = message;
    }


    private void UpdateStatusText()
    {
        int range = Progress1Max;
        int percent = range > 0 ? Progress1Value * 100 / range : 0;

        Title = $"{_titleRoot} - {percent}% complete";
    }

    private void UpdateStatusText2()
    {
        Line1Progress = Progress2Max > 0 ? $"{Progress2Value}/{Progress2Max}" : "";
    }

    private void BgwRunWorkerCompleted()
    {
        // wFinal runs on the worker thread. Posting keeps it behind any queued progress
        // messages, so _errorOpen is up to date and UI properties are set on the UI thread.
        Dispatcher.UIThread.Post(UIRunWorkerCompleted);
    }

    private void UIRunWorkerCompleted()
    {
        // The scanner can cancel the worker itself when a mounted file disappears.
        Cancelled |= _thWrk?.CancellationPending == true;
        if (Cancelled)
            Line1 = "Operation cancelled";

        if (_errorOpen)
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
}

public class ProgressStatus
{
    public string Error { get; set; } = "";
    public string FileName { get; set; } = "";
    public bool IsError { get; set; }
}

