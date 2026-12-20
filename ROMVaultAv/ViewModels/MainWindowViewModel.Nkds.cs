using RVNkds;
using System;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;

namespace RomVaultAv.ViewModels;

public partial class MainWindowViewModel
{
    private CancellationTokenSource? _statusScan;

    partial void OnNkdsChanged(NkdsViewModel? oldValue, NkdsViewModel? newValue)
    {
        if (oldValue != null)
            oldValue.PropertyChanged -= OnArchiveChanged;
        if (newValue != null)
            newValue.PropertyChanged += OnArchiveChanged;
    }

    private void OnArchiveChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(NkdsViewModel.Busy))
            RefreshSnapshotStatus();
    }

    // Refresh on completed operations and mapping changes, never from a row
    // binding or the two-second UI progress timer. Discard stale SMB reads.
    private async void RefreshSnapshotStatus()
    {
        _statusScan?.Cancel();
        if (Working || Nkds is not { HasProfile: true, Busy: false })
            return;

        using var scan = new CancellationTokenSource();
        _statusScan = scan;
        try
        {
            string root = Nkds.Root;
            var status = await Task.Run(() =>
            {
                var saved = Workspace.Load(Workspace.ProfilePath);
                if (saved == null)
                    return null;
                var state = saved.Configure(saved.Store, saved.View, root, saved.Executable, saved.Scratch);
                return WorkingTreeStatus.Read(state, Workspace.ProfilePath, scan.Token);
            });
            if (!scan.IsCancellationRequested)
                foreach (var row in Tree.Children)
                    Apply(row, status);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (!scan.IsCancellationRequested)
                foreach (var row in Tree.Children)
                    Apply(row, null, ex.Message);
        }
        finally
        {
            if (_statusScan == scan)
                _statusScan = null;
        }
    }

    private static void Apply(RVTreeRowViewModel row, WorkingTreeStatus? status, string? error = null)
    {
        if (row.IsToSort)
            return;
        row.SnapshotStatus = status?.For(row.dTree.FullName) ?? (error == null ? "" : "Check settings");
        row.SnapshotDetail = status?.Detail ?? error ?? "";
        foreach (var child in row.Children)
            Apply(child, status, error);
    }
}
