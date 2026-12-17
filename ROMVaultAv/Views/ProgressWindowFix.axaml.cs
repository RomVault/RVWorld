using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;
using RomVaultAv.Helper;
using RomVaultAv.ViewModels;
using RomVaultCore;
using System;
using System.Collections.Specialized;
using static RomVaultAv.ViewModels.ProgressWindowViewModel;

namespace RomVaultAv.Views;

public partial class ProgressWindowFix : Window
{
    private const double BottomTolerance = 1.0;

    private bool _allowClose;

    private ScrollBar? _verticalScrollBar;
    private bool _autoScroll = true;
    private bool _scrollPending;

    public ProgressWindowFix()
    {
        InitializeComponent();
        FixDataGrid.TemplateApplied += OnDataGridTemplateApplied;
    }

    public ProgressWindowFix(WorkerStart function, Finished funcFinished, bool closeOnExit) : this()
    {
        DataContext = new ProgressWindowFixViewModel(function, funcFinished, closeOnExit);
    }

    /// <summary>
    /// Shows the window (non-modal) centred over, and kept on top of, the parent; minimizing it minimizes the parent.
    /// </summary>
    public void ShowCentered(Window? parent) => ProgressWindowHelper.ShowCentered(this, parent);

    /// <summary>
    /// Called by Avalonia once the window has been shown.
    /// </summary>
    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);

        ProgressWindowHelper.DisableCloseButton(this);

        ProgressWindowFixViewModel? _viewModel = DataContext as ProgressWindowFixViewModel;
        if (_viewModel is not null)
        {
            _viewModel.CloseRequested += OnCloseRequested;
            _viewModel.DataGridItems.CollectionChanged += OnDataGridItemsChanged;
            _viewModel.OnWindowOpened();
        }
    }

    private void OnCloseRequested(object? sender, EventArgs e)
    {
        _allowClose = true;
        Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        ProgressWindowFixViewModel? _viewModel = DataContext as ProgressWindowFixViewModel;

        if (_viewModel is not null)
        {
            _viewModel.CloseRequested -= OnCloseRequested;
            _viewModel.DataGridItems.CollectionChanged -= OnDataGridItemsChanged;
        }

        FixDataGrid.TemplateApplied -= OnDataGridTemplateApplied;
        if (_verticalScrollBar is not null)
            _verticalScrollBar.PropertyChanged -= OnVerticalScrollBarPropertyChanged;

        base.OnClosed(e);
    }

    private void OnDataGridTemplateApplied(object? sender, TemplateAppliedEventArgs e)
    {
        if (_verticalScrollBar is not null)
            _verticalScrollBar.PropertyChanged -= OnVerticalScrollBarPropertyChanged;

        _verticalScrollBar = e.NameScope.Find<ScrollBar>("PART_VerticalScrollbar");

        if (_verticalScrollBar is not null)
            _verticalScrollBar.PropertyChanged += OnVerticalScrollBarPropertyChanged;
    }

    /// <summary>
    /// Tracks whether the grid should keep following the newest row.
    /// Scrolling up (by any means) stops following; reaching the bottom again resumes it.
    /// Only Value changes are considered, so growth of Maximum from added rows does not
    /// count as the user scrolling away from the bottom.
    /// </summary>
    private void OnVerticalScrollBarPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != RangeBase.ValueProperty || _verticalScrollBar is null)
            return;

        double newValue = (double)e.NewValue!;
        double oldValue = (double)e.OldValue!;

        if (newValue >= _verticalScrollBar.Maximum - BottomTolerance)
            _autoScroll = true;
        else if (newValue < oldValue)
            _autoScroll = false;
    }

    private void OnDataGridItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action != NotifyCollectionChangedAction.Add || !_autoScroll || _scrollPending)
            return;

        // Coalesce bursts of additions into a single scroll once the grid has processed them.
        _scrollPending = true;
        Dispatcher.UIThread.Post(ScrollToLastItem, DispatcherPriority.Background);
    }

    private void ScrollToLastItem()
    {
        _scrollPending = false;

        if (!_autoScroll || DataContext is not ProgressWindowFixViewModel viewModel)
            return;

        int count = viewModel.DataGridItems.Count;
        if (count > 0)
            FixDataGrid.ScrollIntoView(viewModel.DataGridItems[count - 1], null);
    }

    private void FixDataGrid_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        // The grid is display-only, so never show a selected row.
        if (FixDataGrid.SelectedItem is not null)
            FixDataGrid.SelectedItem = null;
    }

    /// <summary>
    /// Blocks user-initiated closes (e.g. Alt+F4); only the view model's CloseRequested (job finished)
    /// is allowed to close the window. Once the job is done it also closes along with its owner.
    /// While the job is running this also stops the owner (main window) from being closed.
    /// </summary>
    protected override void OnClosing(WindowClosingEventArgs e)
    {
        bool ownerClosingWhenDone = e.CloseReason == WindowCloseReason.OwnerWindowClosing
                                    && DataContext is ProgressWindowFixViewModel { IsDone: true };

        if (!_allowClose && !e.IsProgrammatic && !ownerClosingWhenDone)
            e.Cancel = true;

        base.OnClosing(e);
    }
}