using Avalonia.Controls;
using Avalonia.Platform;
using RomVaultAv.ViewModels;

namespace RomVaultAv.Views;

public partial class IconKeyView : Window
{
    // Room left for the title bar and window frame.
    private const double FrameAllowance = 40;

    public IconKeyView()
    {
        InitializeComponent();
        DataContext = new IconKeyViewModel();

        // The full key is taller than many screens; cap it so it scrolls instead of running off-screen.
        Screen? screen = Screens.Primary;
        if (screen is not null)
        {
            double available = screen.WorkingArea.Height / screen.Scaling - FrameAllowance;
            if (available > 200)
                MaxHeight = available;
        }
    }
}