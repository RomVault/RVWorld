using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using RomVaultAv.Helper;
using RomVaultAv.Models;

namespace RomVaultAv.Views;

public partial class GameGridView : UserControl
{
    public GameGridView()
    {
        InitializeComponent();
        GamesGrid.CellPointerPressed += GridCopy.OnCellPointerPressed;

        AddHandler(PointerPressedEvent, OnPointerPressedPreview, RoutingStrategies.Tunnel);
    }

    private void OnPointerPressedPreview(object? sender, PointerPressedEventArgs e)
    {
        if (e.ClickCount != 2)
        {
            return;
        }

        PointerUpdateKind kind = e.GetCurrentPoint(this).Properties.PointerUpdateKind;
        bool isRight;
        if (kind == PointerUpdateKind.LeftButtonPressed)
        {
            isRight = false;
        }
        else if (kind == PointerUpdateKind.RightButtonPressed)
        {
            isRight = true;
        }
        else
        {
            return;
        }

        if (DataContext is not ViewModels.GameGridViewModel vm)
        {
            return;
        }

        // Right double-click goes up a level from anywhere in the grid, including empty space.
        if (isRight)
        {
            vm.OnGridRightDoubleClicked();
            return;
        }

        // Left double-click only counts on rows.
        DataGridRow? row = (e.Source as Visual)?.FindAncestorOfType<DataGridRow>(includeSelf: true);
        if (row?.DataContext is GameNode node)
        {
            vm.OnRowDoubleClicked(node.gFile, false);
        }
    }
}