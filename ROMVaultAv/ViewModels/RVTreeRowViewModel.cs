using Avalonia.Media.Imaging;
using RomVaultAv.Helper;
using RomVaultCore;
using RomVaultCore.RvDB;
using RVUtils;
using System.Collections.ObjectModel;
using System.IO;

namespace RomVaultAv.ViewModels;

public partial class RVTreeRowViewModel : ViewModelBase
{

    public RvFile dTree { get; }

    public RVTreeRowViewModel? Parent { get; }

    /// <summary>
    /// The tree this row belongs to; the row's context menu binds to its commands.
    /// </summary>
    public RVTreeViewModel Owner { get; }

    public ObservableCollection<string> extraInfo { get; } = new();

    public ObservableCollection<RVTreeRowViewModel> Children { get; } = new();

    private RVTreeRowViewModel(RvFile file, RVTreeRowViewModel? parent, RVTreeViewModel owner)
    {
        dTree = file;
        Parent = parent;
        Owner = owner;
        UpdateExtraInfo();
    }

    /// <summary>
    /// An expanded directory holding several DATs lists their titles under its name (UiTree.PaintTree datList).
    /// </summary>
    private void UpdateExtraInfo()
    {
        extraInfo.Clear();

        if (dTree.Dat != null || dTree.DirDatCount <= 1 || !IsExpanded)
            return;

        for (int i = 0; i < dTree.DirDatCount; i++)
        {
            RvDat dat = dTree.DirDat(i);
            if (dat.Flag(DatFlags.AutoAddedDirectory))
                continue;

            string title = dat.GetData(RvDat.DatData.Description);
            if (string.IsNullOrWhiteSpace(title))
                title = dat.GetData(RvDat.DatData.DatName);
            extraInfo.Add(title);
        }
    }


    public static RVTreeRowViewModel? Create(RvFile pTree, RVTreeRowViewModel? parent, RVTreeViewModel owner)
    {
        if (pTree.Tree == null)
            return null;

        var row = new RVTreeRowViewModel(pTree, parent, owner);

        for (int i = 0; i < pTree.ChildCount; i++)
        {
            RVTreeRowViewModel? child = Create(pTree.Child(i), row, owner);
            if (child is not null)
                row.Children.Add(child);
        }

        return row;
    }

    // Context menu state (FrmMain.InitializeTreeMainMenu / InitializeTreeToSortMenu / DirTreeRvSelected).
    // ToSort directories get the ToSort menu; everything else gets the main menu. Both start with the Scan items.

    public bool IsToSort => dTree.IsInToSort;

    public bool ShowMainMenuItems => !IsToSort;

    /// <summary>Checked on disk; <see cref="RefreshMenuState"/> re-raises it each time the menu opens.</summary>
    public bool DirectoryExists => Directory.Exists(dTree.FullName);

    public bool ShowResetCorrupt => ShowMainMenuItems && (Settings.rvSettings.Permissions & 8) == 8;

    // ToSortStatusIs reads the flags from this row's root directory (a child of DB.DirRoot).
    private bool ToSortIs(RvFile.ToSortDirType flag) => IsToSort && dTree.ToSortStatusIs(flag);
    private bool IsPrimary => ToSortIs(RvFile.ToSortDirType.ToSortPrimary);
    private bool IsCache => ToSortIs(RvFile.ToSortDirType.ToSortCache);
    private bool IsFileOnly => ToSortIs(RvFile.ToSortDirType.ToSortFileOnly);

    public bool ShowToSortSetPrimary => IsToSort && !(IsPrimary || IsFileOnly);
    public bool ShowToSortSetCache => IsToSort && !(IsCache || IsFileOnly);
    public bool ShowToSortSetFileOnly => IsToSort && !(IsFileOnly || IsPrimary || IsCache);
    public bool ShowToSortClearFileOnly => IsFileOnly;
    public bool CanEnableMarker => IsToSort && ToSortStorage.Find(dTree.FullName)?.MarkerPath == null;
    public bool HasStorageIdentity => IsToSort && ToSortStorage.Find(dTree.FullName) != null;
    public bool CanToSortRemove => IsToSort && !(IsPrimary || IsCache);

    /// <summary>Position in DB.DirRoot (0 is RomVault, 1+ are ToSort directories), or -1 for rows below the root.</summary>
    private int RootIndex
    {
        get
        {
            for (int i = 0; i < DB.DirRoot.ChildCount; i++)
            {
                if (DB.DirRoot.Child(i) == dTree)
                    return i;
            }
            return -1;
        }
    }

    public bool CanToSortMoveUp => IsToSort && RootIndex >= 2;
    public bool CanToSortMoveDown => IsToSort && RootIndex >= 1 && RootIndex <= DB.DirRoot.ChildCount - 2;

    /// <summary>The primary and cache ToSort directories can't be locked (UiTree.CheckMouseUp).</summary>
    public bool CanLock => !(IsPrimary || IsCache);

    /// <summary>Called as the row's context menu opens, like FrmMain re-checking state before showing it.</summary>
    public void RefreshMenuState()
    {
        OnPropertyChanged(nameof(DirectoryExists));
        OnPropertyChanged(nameof(ShowResetCorrupt));
        OnPropertyChanged(nameof(ShowToSortSetPrimary));
        OnPropertyChanged(nameof(ShowToSortSetCache));
        OnPropertyChanged(nameof(ShowToSortSetFileOnly));
        OnPropertyChanged(nameof(ShowToSortClearFileOnly));
        OnPropertyChanged(nameof(CanEnableMarker));
        OnPropertyChanged(nameof(HasStorageIdentity));
        OnPropertyChanged(nameof(CanToSortRemove));
        OnPropertyChanged(nameof(CanToSortMoveUp));
        OnPropertyChanged(nameof(CanToSortMoveDown));
    }

    /// <summary>Re-reads the displayed text, check state and icon for this row and its children (ctrRvTree.Refresh()).</summary>
    public void Refresh()
    {
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(IsChecked));
        OnPropertyChanged(nameof(Icon));
        foreach (RVTreeRowViewModel child in Children)
            child.Refresh();
    }

    public void RefreshTreeSettings()
    {
        OnPropertyChanged(nameof(IsChecked));
        OnPropertyChanged(nameof(IsExpanded));
        UpdateExtraInfo();
        foreach (RVTreeRowViewModel child in Children)
            child.RefreshTreeSettings();
    }


    public string Name { get { return BuildText(); } }

    public bool? IsChecked
    {
        get
        {
            if (dTree?.Tree == null)
                return false;
            if (dTree.Tree.Checked == RvTreeRow.TreeSelect.Locked) return null;
            return dTree.Tree.Checked == RvTreeRow.TreeSelect.Selected;
        }
        set => SetChecked(value, includeChildren: true);
    }

    /// <summary>
    /// Sets the check state of this row and, unless <paramref name="includeChildren"/> is false (shift-click), all rows below it.
    /// </summary>
    public void SetChecked(bool? value, bool includeChildren)
    {
        if (IsChecked == value)
            return;

        RvTreeRow.OpenStream();
        RvTreeRow.TreeSelect nSelection;
        if (value == null) nSelection = RvTreeRow.TreeSelect.Locked;
        else if (value == true) nSelection = RvTreeRow.TreeSelect.Selected;
        else nSelection = RvTreeRow.TreeSelect.UnSelected;

        SetCheckedRecurse(nSelection, includeChildren);
        RvTreeRow.CloseStream();

        Owner.OnRowChecked(this);
    }

    private void SetCheckedRecurse(RvTreeRow.TreeSelect nSelection, bool includeChildren)
    {
        dTree.Tree.SetChecked(nSelection, false);
        OnPropertyChanged(nameof(IsChecked));

        if (!includeChildren)
            return;
        foreach (RVTreeRowViewModel child in Children)
            child.SetCheckedRecurse(nSelection, true);
    }

    public bool IsExpanded
    {
        get => dTree.Tree.TreeExpanded;
        set
        {
            if (IsExpanded == value)
                return;
            dTree.Tree.SetTreeExpanded(value, false);
            OnPropertyChanged();
            UpdateExtraInfo();
        }
    }

    /// <summary>
    /// Right-click on the expander (UiTree.SetExpanded): sets every child row to the opposite of the first child's
    /// expanded state. This row's own expanded state is left unchanged.
    /// </summary>
    public void ToggleChildrenExpanded()
    {
        if (Children.Count == 0)
            return;

        bool expand = !Children[0].IsExpanded;

        RvTreeRow.OpenStream();
        foreach (RVTreeRowViewModel child in Children)
            child.IsExpanded = expand;
        RvTreeRow.CloseStream();
    }

    public Bitmap? Icon
    {
        get { return AssetsHelper.GetBitmap(GetIconName()); }
    }


    private string BuildText()
    {
        int intMIA = dTree.DirStatus.CountMIA();
        int intFoundMIA = dTree.DirStatus.CountFoundMIA();

        string strMIA = intMIA > 0 ? $" \\ MIA: {intMIA.ToRvString()}" : "";
        string strFoundMIA = intFoundMIA > 0 ? $" \\ Found MIA: {intFoundMIA.ToRvString()}" : "";
        string subtxt = $"( Have: {dTree.DirStatus.CountCorrect().ToRvString()}{strFoundMIA} \\ Missing: {dTree.DirStatus.CountMissing().ToRvString()}{strMIA} )";

        string thistxt = dTree.Name;

        // ToSort labels, as UiTree draws them.
        if (IsToSort)
        {
            subtxt = $"(Files: {dTree.DirStatus.CountInToSort().ToRvString()})";

            if (IsPrimary)
                thistxt += " (Primary)";
            else if (IsCache)
                thistxt += " (Cache)";
            else if (IsFileOnly)
                thistxt += " (File Only)";
        }

        return thistxt + " " + subtxt;
    }

    private string? GetIconName()
    {
        int icon = 2;
        if (dTree.DirStatus.HasInToSort())
            icon = 4;
        else if (!dTree.DirStatus.HasCorrect() && dTree.DirStatus.HasMissing())
            icon = 1;
        else if (!dTree.DirStatus.HasMissing() && dTree.DirStatus.HasMIA())
            icon = 5;
        else if (!dTree.DirStatus.HasMissing())
            icon = 3;

        if (dTree.Dat == null && dTree.DirDatCount == 0) // Directory above DAT's in Tree
            return "DirectoryTree" + icon;

        // Directory that contains DAT's, or directories made by a DAT.
        return "Tree" + icon;
    }
}
