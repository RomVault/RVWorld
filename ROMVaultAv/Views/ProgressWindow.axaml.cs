using Avalonia.Controls;
using Avalonia.Threading;
using RomVaultAv.Helper;
using RomVaultAv.ViewModels;
using RomVaultCore;
using System;
using System.Collections.Specialized;

namespace RomVaultAv.Views;

public partial class ProgressWindow : Window
{
    private bool _allowClose;
    private bool _scrollPending;

    public ProgressWindow()
    {
        InitializeComponent();
    }

    public ProgressWindow(string titleRoot, WorkerStart function, ProgressWindowViewModel.Finished funcFinished, bool hideCancelButton, bool showTimeLog = false) : this()
    {
        DataContext = new ProgressWindowViewModel(titleRoot, function, funcFinished, hideCancelButton, showTimeLog);

        if (showTimeLog)
        {
            ErrorGrid.Columns[0].Header = "Time";
            ErrorGrid.Columns[1].Header = "Log";
        }
    }

    /// <summary>
    /// True if the user pressed Cancel while the job was running.
    /// </summary>
    public bool Cancelled => (DataContext as ProgressWindowViewModel)?.Cancelled ?? false;

    /// <summary>
    /// Shows the window (non-modal) centred over, and kept on top of, the parent. While this window is
    /// minimized the parent is minimized too; it is restored when this window is restored or closed.
    /// </summary>
    public void ShowCentered(Window? parent) => ProgressWindowHelper.ShowCentered(this, parent);

    /// <summary>
    /// Called by Avalonia once the window has been shown.
    /// </summary>
    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);

        ProgressWindowHelper.DisableCloseButton(this);

        ProgressWindowViewModel? _viewModel = DataContext as ProgressWindowViewModel;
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
        ProgressWindowViewModel? _viewModel = DataContext as ProgressWindowViewModel;
        if (_viewModel is not null)
        {
            _viewModel.CloseRequested -= OnCloseRequested;
            _viewModel.DataGridItems.CollectionChanged -= OnDataGridItemsChanged;
        }

        base.OnClosed(e);
    }

    private void OnDataGridItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action != NotifyCollectionChangedAction.Add || _scrollPending)
            return;

        // Coalesce bursts of additions into a single scroll once the grid has processed them.
        _scrollPending = true;
        Dispatcher.UIThread.Post(ScrollToLastItem, DispatcherPriority.Background);
    }

    private void ScrollToLastItem()
    {
        _scrollPending = false;

        if (DataContext is not ProgressWindowViewModel viewModel)
            return;

        int count = viewModel.DataGridItems.Count;
        if (count > 0)
            ErrorGrid.ScrollIntoView(viewModel.DataGridItems[count - 1], null);
    }

    private void ErrorGrid_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        // The grid is display-only, so never show a selected row.
        if (ErrorGrid.SelectedItem is not null)
            ErrorGrid.SelectedItem = null;
    }

    /// <summary>
    /// Blocks user-initiated closes (e.g. Alt+F4); only the view model's CloseRequested (job finished)
    /// is allowed to close the window. Once the job is done it also closes along with its owner.
    /// While the job is running this also stops the owner (main window) from being closed.
    /// </summary>
    protected override void OnClosing(WindowClosingEventArgs e)
    {
        bool ownerClosingWhenDone = e.CloseReason == WindowCloseReason.OwnerWindowClosing
                                    && DataContext is ProgressWindowViewModel { IsDone: true };

        if (!_allowClose && !e.IsProgrammatic && !ownerClosingWhenDone)
            e.Cancel = true;

        base.OnClosing(e);
    }
}