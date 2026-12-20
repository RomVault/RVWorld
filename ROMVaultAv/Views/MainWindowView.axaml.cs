using Avalonia.Controls;
using Avalonia.Threading;
using System;

namespace RomVaultAv.Views;

public partial class MainWindowView : Window
{
    private readonly DispatcherTimer _healthTimer = new() { Interval = TimeSpan.FromMinutes(1) };
    private bool _stoppingCheck;

    public MainWindowView()
    {
        InitializeComponent();
        if (OperatingSystem.IsLinux())
        {
            _healthTimer.Tick += async (_, _) =>
            {
                if (DataContext is ViewModels.MainWindowViewModel { Working: false } model)
                    await model.CheckArchiveIfDue();
            };
            _healthTimer.Start();
        }
    }

    protected override async void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        if (OperatingSystem.IsLinux() && DataContext is ViewModels.MainWindowViewModel model)
            await model.CheckArchiveIfDue(startup: true);
    }

    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        var model = DataContext as ViewModels.MainWindowViewModel;
        if (model?.Nkds?.Busy == true)
            e.Cancel = true;
        base.OnClosing(e);

        // A scheduled check can be running with no manager window open.
        // Let it flush its checkpoint before releasing the mount on exit.
        if (!_stoppingCheck && model is { Working: false, Nkds.Busy: true })
        {
            _stoppingCheck = true;
            await model.Nkds.PauseScheduledCheck();
            _stoppingCheck = false;
            if (!model.Working && !model.Nkds.Busy)
                Dispatcher.UIThread.Post(Close);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _healthTimer.Stop();
        (DataContext as ViewModels.MainWindowViewModel)?.Nkds?.Dispose();
        base.OnClosed(e);
        Environment.Exit(0);
    }
}
