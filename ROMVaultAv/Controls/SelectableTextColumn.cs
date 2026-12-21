using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace RomVaultAv.Controls;

public class SelectableTextColumn : DataGridTextColumn
{
    protected override Control GenerateElement(DataGridCell cell, object dataItem)
    {
        var text = new SelectableTextBlock
        {
            Margin = new Thickness(4, 0),
            VerticalAlignment = VerticalAlignment.Center,
            IsTabStop = false,
            SelectionBrush = Brushes.MidnightBlue,
            SelectionForegroundBrush = Brushes.White,
            ContextFlyout = null
        };
        if (Binding != null)
            text.Bind(TextBlock.TextProperty, Binding);

        // Let the grid select the row as usual. Give the text keyboard focus
        // only after a drag so Copy uses the selection instead of the row.
        text.AddHandler(InputElement.PointerPressedEvent, (_, e) => e.Handled = false, handledEventsToo: true);
        text.PointerReleased += (_, e) =>
        {
            if (e.InitialPressMouseButton == MouseButton.Left && text.CanCopy)
                text.Focus();
        };
        return text;
    }
}
