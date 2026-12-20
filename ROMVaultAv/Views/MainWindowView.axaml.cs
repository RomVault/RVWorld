using Avalonia.Controls;
using System;

namespace RomVaultAv.Views;

public partial class MainWindowView : Window
{
    public MainWindowView()
    {
        InitializeComponent();
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        if (DataContext is ViewModels.MainWindowViewModel { Nkds.Busy: true })
            e.Cancel = true;
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        (DataContext as ViewModels.MainWindowViewModel)?.Nkds?.Dispose();
        base.OnClosed(e);
        Environment.Exit(0);
    }
}