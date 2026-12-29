using Avalonia.Controls;

namespace RomVaultAv.Views;

public partial class RomGridView : UserControl
{
    public RomGridView()
    {
        InitializeComponent();
    }

    private void RomsGrid_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (RomsGrid.SelectedItem is not null)
            RomsGrid.SelectedItem = null;
    }
}
