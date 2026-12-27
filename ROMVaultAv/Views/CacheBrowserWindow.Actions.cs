using Avalonia.Threading;
using RomVaultCore;
using RomVaultCore.RvDB;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace RomVaultAv.Views;

public partial class CacheBrowserWindow
{
    private readonly Dictionary<long, (CacheEntry Entry, string Label)> _selected = new();
    private CancellationTokenSource? _action;

    private void SetupActions()
    {
        WholeCollection.Click += (_, _) =>
        {
            if (_browser == null || _busy || _readOnlyReason != null) return;
            try
            {
                _selected.Clear();
                for (int i = 0; i < _browser.Root.Children; i += CacheBrowser.PageSize)
                {
                    foreach (var root in _browser.ReadPage(_browser.Root, i / CacheBrowser.PageSize, _stop.Token))
                    {
                        if (root.Selection == null || (root.Name != "RomVault" &&
                            root.Selection == RvTreeRow.TreeSelect.UnSelected)) continue;
                        _selected.Add(root.Offset, (root, root.Name));
                    }
                }
            }
            catch (Exception ex)
            {
                _selected.Clear();
                OperationStatus.Text = ex.Message;
            }
            ShowSelection();
        };
        ToggleFolder.Click += (_, _) =>
        {
            if (Entries.SelectedItem is not CacheEntry row) return;
            if (!_selected.Remove(row.Offset))
            {
                foreach (var item in _selected.Values.Where(item => row.Contains(item.Entry)).ToArray())
                    _selected.Remove(item.Entry.Offset);
                _selected.Add(row.Offset, (row, $"{Location.Text} / {row.Name}"));
            }
            ShowSelection();
        };
        ClearSelection.Click += (_, _) =>
        {
            _selected.Clear();
            ShowSelection();
        };
        Scan.Click += (_, _) => RunAction(false);
        FindFixes.Click += (_, _) => RunAction(true);
        CancelAction.Click += (_, _) =>
        {
            _action?.Cancel();
            CancelAction.IsEnabled = false;
            OperationStatus.Text = "Cancelling…";
        };
        Closing += (_, e) =>
        {
            if (_action == null) return;
            e.Cancel = true;
            OperationStatus.Text = "Wait for the operation to finish or cancel it before closing.";
        };
    }

    private void UpdateToggle()
    {
        ToggleFolder.IsEnabled = false;
        ToggleFolder.Content = "Add folder";
        if (_readOnlyReason != null || Entries.SelectedItem is not CacheEntry { Type: FileType.Dir, Selection: not null } row)
            return;

        if (_selected.ContainsKey(row.Offset))
            ToggleFolder.Content = "Remove folder";
        else if (_selected.Values.Any(item => item.Entry.Contains(row)))
        {
            ToggleFolder.Content = "Included";
            return;
        }
        ToggleFolder.IsEnabled = true;
    }

    private void ShowSelection()
    {
        UpdateToggle();
        WholeCollection.IsEnabled = _readOnlyReason == null;
        Actions.IsEnabled = _selected.Count > 0;
        if (_readOnlyReason != null)
            SelectionInfo.Text = "Read-only. " + _readOnlyReason;
        else if (_selected.Count == 0)
            SelectionInfo.Text = "Choose Whole collection for RomVault and checked ToSort roots, or select a directory and click Add folder.";
        else if (_browser != null)
        {
            long files = _selected.Values.Sum(x => x.Entry.Files);
            long extra = _browser.RepairDestinations.Where(dir => !_selected.ContainsKey(dir.Offset)).Sum(dir => dir.Files);
            SelectionInfo.Text = $"Selected  {files:N0} files   •   Repairs also check {extra:N0} ToSort files. " +
                "Scan sources first if they have changed.\n" + string.Join("\n", _selected.Values.Select(x => x.Label));
        }
    }

    private async void RunAction(bool repair)
    {
        if (_browser == null || _busy || _selected.Count == 0) return;
        var entries = _selected.Values.Select(x => x.Entry).ToArray();
        var level = (EScanLevel)ScanLevel.SelectedIndex;
        _busy = true;
        Actions.IsEnabled = Entries.IsEnabled = Navigation.IsEnabled = false;
        CancelAction.IsEnabled = true;
        using var action = _action = new CancellationTokenSource();
        var progress = new Progress<string>(message =>
        {
            if (_action == action && !action.IsCancellationRequested) OperationStatus.Text = message;
        });
        bool approved = false;
        bool Approve(string summary) => approved = Dispatcher.UIThread.InvokeAsync(() =>
            new CacheRepairWindow(summary).ShowDialog<bool>(this)).GetAwaiter().GetResult();

        try
        {
            var next = await Task.Run(() => repair
                ? _browser.FindAndFix(entries, Approve, action.Token, progress)
                : _browser.Scan(entries, level, action.Token, progress));
            if (next == _browser)
            {
                OperationStatus.Text = "Repairs declined. No changes were made.";
                return;
            }
            _browser = next;
            var previous = _selected.Values.ToArray();
            _selected.Clear();
            foreach (var item in previous)
                if (next.TryGetSavedDirectory(item.Entry, out var saved))
                    _selected.Add(saved.Offset, (saved, item.Label));
            _parents.Clear();
            OperationStatus.Text = repair ? "Repairs saved. The previous cache was backed up."
                : "Scan saved. The previous cache was backed up.";
        }
        catch (Exception ex)
        {
            OperationStatus.Text = ex is OperationCanceledException ? "Cancelled." : ex.Message;
            if (approved)
                OperationStatus.Text += " Files may have changed. Rescan the selected and ToSort folders.";
            return;
        }
        finally
        {
            _action = null;
            CancelAction.IsEnabled = _busy = false;
            Navigation.IsEnabled = Entries.IsEnabled = true;
            ShowSelection();
        }
        Navigate((_browser.Root, 0));
    }
}
