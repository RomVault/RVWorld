using Avalonia.Controls;
using System;

namespace RomVaultAv.Views;

public partial class MainWindowView : Window
{
    public MainWindowView()
    {
        InitializeComponent();

        // X11 falls back to 300x200 when no monitor covers (0, 0). Use Avalonia's
        // usual startup proportions on the primary screen in that case.
        if (OperatingSystem.IsLinux() && ClientSize is { Width: 300, Height: 200 } && Screens.Primary is { } screen)
        {
            var workArea = screen.WorkingArea.Size.ToSize(screen.Scaling);
            Width = workArea.Width * 0.75;
            Height = workArea.Height * 0.70;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        if (!Design.IsDesignMode)
            Environment.Exit(0);
    }
}