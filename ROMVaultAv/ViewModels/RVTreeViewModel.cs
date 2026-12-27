using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RomVaultCore;
using RomVaultCore.RvDB;
using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;

namespace RomVaultAv.ViewModels;

/// <summary>
/// View model for the whole tree (<see cref="Views.RVTreeView"/>).
/// Owns the top-level rows, the selection and the RowSelected event.
/// Each node is an <see cref="RVTreeRowViewModel"/>.
/// </summary>
public partial class RVTreeViewModel : ViewModelBase
{
    /// <summary>
    /// Top-level rows (bound to TreeView.ItemsSource).
    /// </summary>
    public ObservableCollection<RVTreeRowViewModel> Children { get; } = new();

    /// <summary>
    /// Currently selected row (bound to TreeView.SelectedItem).
    /// </summary>
    [ObservableProperty]
    public partial RVTreeRowViewModel? SelectedNode { get; set; }

    /// <summary>
    /// False while a long-running job is in progress; disables the row check boxes and the context menu commands.
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ScanCommand))]
    [NotifyCanExecuteChangedFor(nameof(ScanQuickCommand))]
    [NotifyCanExecuteChangedFor(nameof(ScanFullCommand))]
    [NotifyCanExecuteChangedFor(nameof(DirSettingsCommand))]
    [NotifyCanExecuteChangedFor(nameof(DirMappingsCommand))]
    [NotifyCanExecuteChangedFor(nameof(OpenDirectoryCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveFixDatsCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveFullDatCommand))]
    [NotifyCanExecuteChangedFor(nameof(ResetCorruptCommand))]
    [NotifyCanExecuteChangedFor(nameof(ToSortSetPrimaryCommand))]
    [NotifyCanExecuteChangedFor(nameof(ToSortSetCacheCommand))]
    [NotifyCanExecuteChangedFor(nameof(ToSortSetFileOnlyCommand))]
    [NotifyCanExecuteChangedFor(nameof(ToSortClearFileOnlyCommand))]
    [NotifyCanExecuteChangedFor(nameof(ToSortRemoveCommand))]
    [NotifyCanExecuteChangedFor(nameof(ToSortMoveUpCommand))]
    [NotifyCanExecuteChangedFor(nameof(ToSortMoveDownCommand))]
    public partial bool IsIdle { get; set; } = true;

    /// <summary>
    /// Shows a message box (text, caption); supplied by the main window view model.
    /// </summary>
    public Func<string, string, Task>? ShowMessageAsync { get; set; }

    /// <summary>
    /// Raised when a tree row is selected in the view.
    /// </summary>
    public event EventHandler<RVTreeRowViewModel>? RowSelected;

    public void OnRowSelected(RVTreeRowViewModel node)
    {
        RowSelected?.Invoke(this, node);
    }

    /// <summary>
    /// Raised when the user changes the check state of a tree row (once per click, not once per affected child row).
    /// </summary>
    public event EventHandler<RVTreeRowViewModel>? RowChecked;

    public void OnRowChecked(RVTreeRowViewModel node)
    {
        RowChecked?.Invoke(this, node);
    }

    /// <summary>
    /// Raised when "Set Dir Dat Settings" is chosen from a row's context menu.
    /// </summary>
    public event EventHandler<RVTreeRowViewModel>? DirSettingsRequested;

    /// <summary>
    /// Raised when "Set Dir Mappings" is chosen from a row's context menu.
    /// </summary>
    public event EventHandler<RVTreeRowViewModel>? DirMappingsRequested;

    /// <summary>
    /// Raised when one of the Scan items is chosen from a row's context menu.
    /// </summary>
    public event EventHandler<TreeScanRequestedEventArgs>? ScanRequested;

    /// <summary>
    /// Raised when "Open Directory" is chosen from a row's context menu.
    /// </summary>
    public event EventHandler<RVTreeRowViewModel>? OpenDirectoryRequested;

    /// <summary>
    /// Raised when "Save fix DATs" is chosen from a row's context menu.
    /// </summary>
    public event EventHandler<RVTreeRowViewModel>? SaveFixDatsRequested;

    /// <summary>
    /// Raised when "Save full DAT" is chosen from a row's context menu.
    /// </summary>
    public event EventHandler<RVTreeRowViewModel>? SaveFullDatRequested;

    /// <summary>
    /// Raised when "Reset Corrupt for scanning" is chosen from a row's context menu.
    /// </summary>
    public event EventHandler<RVTreeRowViewModel>? ResetCorruptRequested;


    // Row context-menu commands (FrmMain.InitializeTreeMainMenu); the menu passes its row as the command parameter.

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void Scan(RVTreeRowViewModel? node) => RequestScan(node, EScanLevel.Level2);

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void ScanQuick(RVTreeRowViewModel? node) => RequestScan(node, EScanLevel.Level1);

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void ScanFull(RVTreeRowViewModel? node) => RequestScan(node, EScanLevel.Level3);

    private void RequestScan(RVTreeRowViewModel? node, EScanLevel level)
    {
        if (node is not null)
            ScanRequested?.Invoke(this, new TreeScanRequestedEventArgs(node, level));
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void DirSettings(RVTreeRowViewModel? node) => Raise(DirSettingsRequested, node);

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void DirMappings(RVTreeRowViewModel? node) => Raise(DirMappingsRequested, node);

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void OpenDirectory(RVTreeRowViewModel? node) => Raise(OpenDirectoryRequested, node);

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void SaveFixDats(RVTreeRowViewModel? node) => Raise(SaveFixDatsRequested, node);

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void SaveFullDat(RVTreeRowViewModel? node) => Raise(SaveFullDatRequested, node);

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void ResetCorrupt(RVTreeRowViewModel? node) => Raise(ResetCorruptRequested, node);

    private void Raise(EventHandler<RVTreeRowViewModel>? handler, RVTreeRowViewModel? node)
    {
        if (node is not null)
            handler?.Invoke(this, node);
    }


    // ToSort context-menu commands (FrmMain.InitializeTreeToSortMenu). "Open ToSort Directory" uses OpenDirectoryCommand.

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void ToSortSetPrimary(RVTreeRowViewModel? node)
    {
        if (node is null)
            return;
        RvFile clicked = node.dTree;
        UnlockToSort(clicked);

        RvFile t = DB.GetToSortPrimary();
        bool wasCache = t.ToSortStatusIs(RvFile.ToSortDirType.ToSortCache);
        t.ToSortStatusClear(RvFile.ToSortDirType.ToSortPrimary | RvFile.ToSortDirType.ToSortCache);

        clicked.ToSortStatusSet(RvFile.ToSortDirType.ToSortPrimary);
        if (wasCache)
            clicked.ToSortStatusSet(RvFile.ToSortDirType.ToSortCache);

        SaveTree();
        Refresh();
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void ToSortSetCache(RVTreeRowViewModel? node)
    {
        if (node is null)
            return;
        RvFile clicked = node.dTree;
        UnlockToSort(clicked);

        RvFile t = DB.GetToSortCache();
        t.ToSortStatusClear(RvFile.ToSortDirType.ToSortCache);

        clicked.ToSortStatusSet(RvFile.ToSortDirType.ToSortCache);

        SaveTree();
        Refresh();
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task ToSortSetFileOnly(RVTreeRowViewModel? node)
    {
        if (node is null)
            return;
        RvFile clicked = node.dTree;
        UnlockToSort(clicked);

        if (clicked.ToSortStatusIs(RvFile.ToSortDirType.ToSortPrimary))
        {
            await ShowMessage("Primary Directory Cannot be File Only.", "RomVault");
            return;
        }
        if (clicked.ToSortStatusIs(RvFile.ToSortDirType.ToSortCache))
        {
            await ShowMessage("Cache Directory Cannot be File Only.", "RomVault");
            return;
        }

        clicked.ToSortStatusSet(RvFile.ToSortDirType.ToSortFileOnly);

        SaveTree();
        Refresh();
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void ToSortClearFileOnly(RVTreeRowViewModel? node)
    {
        if (node is null)
            return;
        node.dTree.ToSortStatusClear(RvFile.ToSortDirType.ToSortFileOnly);
        Setup(DB.DirRoot, true);
        SaveTree();
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void ToSortRemove(RVTreeRowViewModel? node)
    {
        if (node is null)
            return;

        for (int i = 0; i < DB.DirRoot.ChildCount; i++)
        {
            if (DB.DirRoot.Child(i) != node.dTree)
                continue;

            DB.DirRoot.ChildRemove(i);
            RepairStatus.ReportStatusReset();

            Setup(DB.DirRoot);
            Select(DB.DirRoot.Child(i - 1));
            SaveTree();
            return;
        }
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void ToSortMoveUp(RVTreeRowViewModel? node)
    {
        if (node is null)
            return;
        DB.MoveToSortUp(node.dTree);
        Setup(DB.DirRoot, true);
        SaveTree();
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void ToSortMoveDown(RVTreeRowViewModel? node)
    {
        if (node is null)
            return;
        DB.MoveToSortDown(node.dTree);
        Setup(DB.DirRoot, true);
        SaveTree();
    }

    /// <summary>Primary/cache/file-only ToSort directories must be ticked, so a locked one is ticked first.</summary>
    private static void UnlockToSort(RvFile dir)
    {
        if (dir.Tree.Checked == RvTreeRow.TreeSelect.Locked)
            dir.Tree.SetChecked(RvTreeRow.TreeSelect.Selected, true);
    }

    internal void SaveTree()
    {
        DB.Write();
        Rebind();
    }

    // A validated replacement has fresh file offsets and fresh objects.
    // Follow the selection by name, falling back to the deepest survivor.
    internal void Rebind()
    {
        if (Children.Count > 0 && Children[0].dTree.Parent == DB.DirRoot) return;
        var path = new System.Collections.Generic.Stack<string>();
        for (var row = SelectedNode; row != null; row = row.Parent) path.Push(row.dTree.Name);
        SelectedNode = null;
        Setup(DB.DirRoot);
        if (Children.Count == 0) return;
        var selected = Children[0];
        var rows = Children;
        foreach (var name in path)
        {
            var match = System.Linq.Enumerable.FirstOrDefault(rows, row => row.dTree.Name == name);
            if (match == null) break;
            selected = match;
            rows = match.Children;
        }
        SelectedNode = selected;
        OnRowSelected(selected);
    }

    private Task ShowMessage(string text, string caption) =>
        ShowMessageAsync?.Invoke(text, caption) ?? Task.CompletedTask;

    /// <summary>
    /// Re-reads the text, check state and icon of every row without rebuilding the tree.
    /// </summary>
    public void Refresh()
    {
        foreach (RVTreeRowViewModel row in Children)
            row.Refresh();
    }

    public void RefreshTreeSettings()
    {
        foreach (RVTreeRowViewModel row in Children)
            row.RefreshTreeSettings();
    }

    /// <summary>
    /// Rebuilds the tree from <paramref name="dirTree"/> (normally DB.DirRoot).
    /// </summary>
    public void Setup(RvFile dirTree, bool KeepSelected = false)
    {
        RvFile? previous = KeepSelected ? SelectedNode?.dTree : null;

        Children.Clear();
        for (int i = 0; i < dirTree.ChildCount; i++)
        {
            RVTreeRowViewModel? row = RVTreeRowViewModel.Create(dirTree.Child(i), null, this);
            if (row is not null)
            {
                Children.Add(row);
            }
        }

        if (previous is not null)
        {
            Select(previous);
        }
    }

    /// <summary>
    /// Selects the row for <paramref name="file"/>, expanding its ancestors so it is visible.
    /// Returns false if the file is not in the tree.
    /// </summary>
    public bool Select(RvFile file)
    {
        RVTreeRowViewModel? node = Find(Children, file);
        if (node is null)
        {
            return false;
        }

        for (RVTreeRowViewModel? p = node.Parent; p is not null; p = p.Parent)
        {
            p.IsExpanded = true;
        }

        SelectedNode = node;
        return true;
    }

    private static RVTreeRowViewModel? Find(ObservableCollection<RVTreeRowViewModel> rows, RvFile file)
    {
        foreach (RVTreeRowViewModel row in rows)
        {
            if (ReferenceEquals(row.dTree, file))
            {
                return row;
            }

            RVTreeRowViewModel? found = Find(row.Children, file);
            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }
}

/// <summary>
/// Arguments for <see cref="RVTreeViewModel.ScanRequested"/>: the tree row to scan from and the scan level.
/// </summary>
public class TreeScanRequestedEventArgs : EventArgs
{
    public TreeScanRequestedEventArgs(RVTreeRowViewModel node, EScanLevel level)
    {
        Node = node;
        Level = level;
    }

    public RVTreeRowViewModel Node { get; }

    public EScanLevel Level { get; }
}
