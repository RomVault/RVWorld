using Avalonia.Controls;
using Avalonia.Input;

namespace RomVaultAv.Views;

/// <summary>
/// A single row in the <see cref="RVTreeView"/>: check box, icon and name.
/// The DataContext is the RVTreeRowViewModel for that node.
/// </summary>
public partial class RVTreeRow : UserControl
{
    public RVTreeRow()
    {
        InitializeComponent();

        // Tunnel so we see the left press before the CheckBox handles it.
        RowCheck.AddHandler(PointerPressedEvent, RowCheck_PreviewPointerPressed, Avalonia.Interactivity.RoutingStrategies.Tunnel);
    }

    /// <summary>
    /// Left click on a locked (null) check box goes straight to true.
    /// Shift+left click toggles only this row, leaving the rows below it unchanged.
    /// Handling the press stops the CheckBox from also toggling on release.
    /// </summary>
    private void RowCheck_PreviewPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!RowCheck.IsEnabled)
            return;

        if (!e.GetCurrentPoint(RowCheck).Properties.IsLeftButtonPressed
            || DataContext is not RomVaultAv.ViewModels.RVTreeRowViewModel row)
            return;

        bool shiftPressed = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        if (row.IsChecked == null || shiftPressed)
        {
            row.SetChecked(row.IsChecked != true, includeChildren: !shiftPressed);
            e.Handled = true;
        }
    }

    /// <summary>
    /// Right mouse button on the check box sets the row to the null (Locked) state,
    /// except for the primary and cache ToSort directories, which can't be locked.
    /// With Shift held only this row is locked, leaving the rows below it unchanged.
    /// Left button is handled by the CheckBox itself (true/false toggle).
    /// </summary>
    private void CheckBox_PointerPressed(object? sender, Avalonia.Input.PointerPressedEventArgs e)
    {
        if (sender is not CheckBox cb || !cb.IsEnabled)
            return;

        if (e.GetCurrentPoint(cb).Properties.IsRightButtonPressed
            && DataContext is RomVaultAv.ViewModels.RVTreeRowViewModel row)
        {
            if (row.CanLock)
                row.SetChecked(null, includeChildren: !e.KeyModifiers.HasFlag(KeyModifiers.Shift));
            e.Handled = true;
        }
    }

    /// <summary>
    /// Stops the row's context menu opening when right-clicking the check box.
    /// </summary>
    private void CheckBox_ContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        e.Handled = true;
    }
}
