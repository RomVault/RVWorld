using Avalonia.Controls;

namespace RomVaultAv.Views;

public partial class CacheRepairWindow : Window
{
    public CacheRepairWindow()
    {
        InitializeComponent();
        Decline.Click += (_, _) => Close(false);
        Apply.Click += (_, _) => Close(true);
    }

    public CacheRepairWindow(string summary) : this()
    {
        Plan.Text = summary;
    }
}
