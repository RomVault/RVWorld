using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.VisualTree;
using RomVaultAv.ViewModels;
using System.ComponentModel;

namespace RomVaultAv.Views;

public partial class RVTreeView : UserControl
{
    public RVTreeView()
    {
        InitializeComponent();

        // Tunnel so the expander's right-click is seen before the row selects or opens its context menu.
        AddHandler(PointerPressedEvent, Tree_PreviewPointerPressed, RoutingStrategies.Tunnel);
        AddHandler(ContextRequestedEvent, Tree_PreviewContextRequested, RoutingStrategies.Tunnel);
    }

    /// <summary>
    /// Right-click on a row's expander expands or collapses all of its child rows (UiTree.SetExpanded).
    /// </summary>
    private void Tree_PreviewPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsRightButtonPressed)
            return;

        if (ExpanderRow(e.Source) is not { } row)
            return;

        row.ToggleChildrenExpanded();
        e.Handled = true;
    }

    /// <summary>
    /// Stops the row's context menu opening when right-clicking its expander.
    /// </summary>
    private void Tree_PreviewContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (ExpanderRow(e.Source) is not null)
            e.Handled = true;
    }

    /// <summary>
    /// The row whose expander (the Fluent TreeViewItem's PART_ExpandCollapseChevron) contains <paramref name="source"/>, if any.
    /// </summary>
    private static RVTreeRowViewModel? ExpanderRow(object? source)
    {
        if (source is not Visual visual)
            return null;

        ToggleButton? chevron = visual.FindAncestorOfType<ToggleButton>(includeSelf: true);
        if (chevron is not { Name: "PART_ExpandCollapseChevron" })
            return null;

        return (chevron.TemplatedParent as TreeViewItem)?.DataContext as RVTreeRowViewModel;
    }

    private void TreeView_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (e.AddedItems.Count == 0)
        {
            return;
        }

        if (e.AddedItems[0] is not RVTreeRowViewModel selected)
        {
            return;
        }

        // The root view model (the DataContext) owns the RowSelected event.
        if (DataContext is RVTreeViewModel root)
        {
            root.OnRowSelected(selected);
        }
    }

    private void RowMenu_Opening(object? sender, CancelEventArgs e)
    {
        // The menu keeps its DataContext between openings, so re-query state that can change on disk.
        if (sender is ContextMenu { DataContext: RVTreeRowViewModel row })
            row.RefreshMenuState();
    }
}
