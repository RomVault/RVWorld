using Avalonia.Controls;
using RomVaultAv.ViewModels;

namespace RomVaultAv.Views;

public partial class AboutView : Window
{
    public AboutView()
    {
        InitializeComponent();
        DataContext = new AboutViewModel();
    }
}
