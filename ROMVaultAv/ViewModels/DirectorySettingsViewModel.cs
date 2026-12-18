using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Compress.StructuredZip;
using DATReader.DatClean;
using RomVaultCore;
using RomVaultCore.ReadDat;
using RomVaultCore.RvDB;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace RomVaultAv.ViewModels;

public partial class DirectorySettingsViewModel : ViewModelBase
{
    private const string DefaultTitle = "Set DAT Rules";
    private const string EditTitle = "Edit Existing DATs Rule";

    private static readonly Color CMagenta = Color.FromRgb(255, 214, 255);
    private static readonly Color CGreen = Color.FromRgb(214, 255, 214);
    private static readonly Color CYellow = Color.FromRgb(255, 255, 214);

    private static readonly string[] ZipCompressionOptions = { "Deflate - Trrntzip", "ZSTD" };
    private static readonly string[] SevenZipCompressionOptions = { "LZMA Solid - rv7z", "LZMA Non-Solid", "ZSTD Solid", "ZSTD Non-Solid" };

    private static readonly List<string> DefaultCategoryOrder = new()
    {
        "Preproduction",
        "Educational",
        "Guides",
        "Manuals",
        "Magazines",
        "Documents",
        "Audio",
        "Video",
        "Multimedia",
        "Coverdiscs",
        "Covermount",
        "Bonus Discs",
        "Bonus",
        "Add-Ons",
        "Source Code",
        "Updates",
        "Applications",
        "Demos",
        "Games",
        "Miscellaneous"
    };

    private DatRule _rule = new DatRule { DirKey = "", IgnoreFiles = new List<string>() };

    // Suppresses the "user changed a control" side effects while SetDisplay pushes a rule into the properties.
    private bool _loading;

    /// <summary>True once any rule has been applied, deleted or reset; the caller re-reads the DATs when set.</summary>
    public bool ChangesMade { get; private set; }

    [ObservableProperty]
    public partial string Title { get; set; } = DefaultTitle;

    [ObservableProperty]
    public partial string RulePath { get; set; } = "";

    /// <summary>
    /// True when opened for a single tree directory (WinForms SetDisplayType(true)):
    /// shows the Delete button, hides the existing-rules grid, and Apply closes the window.
    /// </summary>
    [ObservableProperty]
    public partial bool IsSingleRuleMode { get; set; }

    public string[] FileTypes { get; } = { "Uncompressed", "Zip", "SevenZip", "Mixed (Archive as File)" };
    public string[] MergeTypes { get; } = { "Nothing", "Split", "Merge", "NonMerge" };
    public string[] FilterTypes { get; } = { "Roms & CHDs", "Roms Only", "CHDs Only" };
    public string[] DirTypes { get; } =
    {
        "Use subdirs for all sets",
        "Do not use subdirs for sets",
        "Use subdirs for rom name conflicts",
        "Use subdirs for multi-rom sets",
        "Use subdirs for multi-rom sets or set/rom name mismatches"
    };
    public string[] HeaderTypes { get; } = { "Optional", "Headered", "Headerless" };

    [ObservableProperty]
    public partial int FileTypeIndex { get; set; } = -1;

    [ObservableProperty]
    public partial bool FileTypeOverride { get; set; }

    [ObservableProperty]
    public partial bool IsFileTypeOverrideEnabled { get; set; } = true;

    [ObservableProperty]
    public partial string[] CompressionOptions { get; set; } = Array.Empty<string>();

    [ObservableProperty]
    public partial int CompressionIndex { get; set; } = -1;

    [ObservableProperty]
    public partial bool IsCompressionEnabled { get; set; }

    [ObservableProperty]
    public partial bool ConvertWhenFixing { get; set; }

    [ObservableProperty]
    public partial bool IsConvertWhenFixingEnabled { get; set; }

    [ObservableProperty]
    public partial int MergeTypeIndex { get; set; } = -1;

    [ObservableProperty]
    public partial bool MergeTypeOverride { get; set; }

    [ObservableProperty]
    public partial int FilterTypeIndex { get; set; } = -1;

    [ObservableProperty]
    public partial int HeaderTypeIndex { get; set; } = -1;

    [ObservableProperty]
    public partial bool MultiDatDirOverride { get; set; }

    [ObservableProperty]
    public partial bool UseDescription { get; set; }

    [ObservableProperty]
    public partial bool UseIdForName { get; set; }

    /// <summary>Also enables the sub-directory type combo.</summary>
    [ObservableProperty]
    public partial bool SingleArchive { get; set; }

    [ObservableProperty]
    public partial int DirTypeIndex { get; set; } = -1;

    [ObservableProperty]
    public partial bool CompleteOnly { get; set; }

    /// <summary>Also enables the category priority list and its up/down buttons.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(MoveCategoryUpCommand))]
    [NotifyCanExecuteChangedFor(nameof(MoveCategoryDownCommand))]
    public partial bool AddCategorySubDirs { get; set; }

    [ObservableProperty]
    public partial string IgnoreFiles { get; set; } = "";

    public ObservableCollection<string> Categories { get; } = new();

    [ObservableProperty]
    public partial int SelectedCategoryIndex { get; set; } = -1;

    public ObservableCollection<DatRuleItem> Rules { get; } = new();

    public event EventHandler? CloseRequested;

    /// <summary>Supplied by the view: shows a modal message (text, caption).</summary>
    public Func<string, string, Task>? ShowMessageAsync { get; set; }

    public void SetLocation(string dLocation)
    {
        _rule = FindRule(dLocation);
        SetDisplay();
        UpdateGrid();
    }

    public void SetDisplayType(bool singleRuleMode)
    {
        IsSingleRuleMode = singleRuleMode;
    }

    public void EditRule(DatRuleItem item)
    {
        Title = EditTitle;
        _rule = item.Rule;
        UpdateGrid();
        SetDisplay();
    }

    private static DatRule FindRule(string dLocation)
    {
        foreach (DatRule t in Settings.rvSettings.DatRules)
        {
            if (string.Compare(t.DirKey, dLocation, StringComparison.Ordinal) == 0)
                return t;
        }

        return new DatRule { DirKey = dLocation, IgnoreFiles = new List<string>() };
    }

    private static int ToIndex(int value, int count) => value >= 0 && value < count ? value : -1;

    private void SetDisplay()
    {
        _loading = true;
        try
        {
            RulePath = _rule.DirKey ?? "";

            int fileTypeIndex = _rule.Compression == FileType.FileOnly ? 3 : (int)_rule.Compression - 1;
            FileTypeIndex = ToIndex(fileTypeIndex, FileTypes.Length);
            FileTypeOverride = _rule.CompressionOverrideDAT;

            SetCompressionTypeFromArchive();
            ConvertWhenFixing = _rule.ConvertWhileFixing;

            MergeTypeIndex = ToIndex((int)_rule.Merge, MergeTypes.Length);
            MergeTypeOverride = _rule.MergeOverrideDAT;

            FilterTypeIndex = ToIndex((int)_rule.Filter, FilterTypes.Length);

            MultiDatDirOverride = _rule.MultiDATDirOverride;
            UseDescription = _rule.UseDescriptionAsDirName;
            UseIdForName = _rule.UseIdForName;

            SingleArchive = _rule.SingleArchive;
            DirTypeIndex = ToIndex((int)_rule.SubDirType, DirTypes.Length);

            HeaderTypeIndex = ToIndex((int)_rule.HeaderType, HeaderTypes.Length);

            IgnoreFiles = _rule.IgnoreFiles is null
                ? ""
                : string.Concat(_rule.IgnoreFiles.Select(file => file + Environment.NewLine));

            CompleteOnly = _rule.CompleteOnly;

            AddCategorySubDirs = _rule.AddCategorySubDirs;
            if (_rule.AddCategorySubDirs)
                EnsureCategoryOrder();
            SetCategoryList();
        }
        finally
        {
            _loading = false;
        }
    }

    partial void OnFileTypeIndexChanged(int value)
    {
        if (!_loading)
            SetCompressionTypeFromArchive();
    }

    // Like the WinForms version, switching archive type re-selects the rule's stored compression
    // (not the one last picked in the combo).
    private void SetCompressionTypeFromArchive()
    {
        switch (FileTypeIndex)
        {
            case 1:
                IsFileTypeOverrideEnabled = true;
                CompressionOptions = ZipCompressionOptions;
                IsCompressionEnabled = true;
                IsConvertWhenFixingEnabled = true;
                CompressionIndex = _rule.CompressionSub switch
                {
                    ZipStructure.ZipZSTD => 1,
                    _ => 0
                };
                break;
            case 2:
                IsFileTypeOverrideEnabled = true;
                CompressionOptions = SevenZipCompressionOptions;
                IsCompressionEnabled = true;
                IsConvertWhenFixingEnabled = true;
                CompressionIndex = _rule.CompressionSub switch
                {
                    ZipStructure.SevenZipNLZMA => 1,
                    ZipStructure.SevenZipSZSTD => 2,
                    ZipStructure.SevenZipNZSTD => 3,
                    _ => 0
                };
                break;
            case 3:
                IsFileTypeOverrideEnabled = false;
                CompressionOptions = Array.Empty<string>();
                IsCompressionEnabled = false;
                IsConvertWhenFixingEnabled = false;
                CompressionIndex = -1;
                break;
            default:
                IsFileTypeOverrideEnabled = true;
                CompressionOptions = Array.Empty<string>();
                IsCompressionEnabled = false;
                IsConvertWhenFixingEnabled = false;
                CompressionIndex = -1;
                break;
        }
    }

    private ZipStructure ReadCompression()
    {
        switch (FileTypeIndex)
        {
            case 1:
                return CompressionIndex switch
                {
                    0 => ZipStructure.ZipTrrnt,
                    1 => ZipStructure.ZipZSTD,
                    _ => ZipStructure.None
                };
            case 2:
                return CompressionIndex switch
                {
                    0 => ZipStructure.SevenZipSLZMA,
                    1 => ZipStructure.SevenZipNLZMA,
                    2 => ZipStructure.SevenZipSZSTD,
                    3 => ZipStructure.SevenZipNZSTD,
                    _ => ZipStructure.None
                };
            default:
                return ZipStructure.None;
        }
    }

    partial void OnAddCategorySubDirsChanged(bool value)
    {
        if (_loading || !value)
            return;

        EnsureCategoryOrder();
        SetCategoryList();
    }

    // As in the WinForms version, the category order is edited on the rule directly (it is saved with the next config write).
    private void EnsureCategoryOrder()
    {
        if (_rule.CategoryOrder == null || _rule.CategoryOrder.Count == 0)
            _rule.CategoryOrder = new List<string>(DefaultCategoryOrder);
    }

    private void SetCategoryList()
    {
        Categories.Clear();
        if (_rule.CategoryOrder is null)
            return;

        foreach (string s in _rule.CategoryOrder)
            Categories.Add(s);
    }

    private void UpdateGrid()
    {
        Rules.Clear();
        foreach (DatRule t in Settings.rvSettings.DatRules)
        {
            Color? rowColor = null;
            if (t.DirPath == "ToSort")
            {
                rowColor = Dim(CMagenta);
            }
            else if (t == _rule)
            {
                rowColor = Dim(CGreen);
            }
            else if (t.DirKey.Length > _rule.DirKey.Length && t.DirKey.StartsWith(_rule.DirKey + System.IO.Path.DirectorySeparatorChar, StringComparison.Ordinal))
            {
                rowColor = Dim(CYellow);
            }

            Rules.Add(new DatRuleItem(t, rowColor));
        }
    }

    private static Color Dim(Color c)
    {
        if (!Settings.rvSettings.Darkness)
            return c;
        return Color.FromRgb((byte)(c.R * 0.8), (byte)(c.G * 0.8), (byte)(c.B * 0.8));
    }

    private Task ShowMessage(string text, string caption)
    {
        return ShowMessageAsync?.Invoke(text, caption) ?? Task.CompletedTask;
    }

    [RelayCommand(CanExecute = nameof(AddCategorySubDirs))]
    private void MoveCategoryUp() => SwapCategory(-1);

    [RelayCommand(CanExecute = nameof(AddCategorySubDirs))]
    private void MoveCategoryDown() => SwapCategory(1);

    private void SwapCategory(int direction)
    {
        List<string>? order = _rule.CategoryOrder;
        int idx = SelectedCategoryIndex;
        if (order is null || idx < 0 || idx >= order.Count)
            return;

        int target = idx + direction;
        if (target < 0 || target >= order.Count)
            return;

        (order[idx], order[target]) = (order[target], order[idx]);
        Categories.Move(idx, target);
        SelectedCategoryIndex = target;
    }

    [RelayCommand]
    private void Apply()
    {
        ChangesMade = true;

        _rule.Compression = FileTypeIndex == 3 ? FileType.FileOnly : (FileType)(FileTypeIndex + 1);
        _rule.CompressionOverrideDAT = FileTypeOverride;
        _rule.CompressionSub = ReadCompression();
        _rule.ConvertWhileFixing = ConvertWhenFixing;
        _rule.Merge = (MergeType)MergeTypeIndex;
        _rule.MergeOverrideDAT = MergeTypeOverride;
        _rule.Filter = (FilterType)FilterTypeIndex;
        _rule.HeaderType = (HeaderType)HeaderTypeIndex;
        _rule.SingleArchive = SingleArchive;
        _rule.SubDirType = (RemoveSubType)DirTypeIndex;
        _rule.MultiDATDirOverride = MultiDatDirOverride;
        _rule.UseDescriptionAsDirName = UseDescription;
        _rule.UseIdForName = UseIdForName;

        _rule.CompleteOnly = CompleteOnly;

        _rule.AddCategorySubDirs = AddCategorySubDirs;

        _rule.IgnoreFiles = (IgnoreFiles ?? "")
            .Replace("\r", "")
            .Split('\n')
            .Select(s => s.Trim())
            .Where(s => s.Length > 0)
            .ToList();

        List<DatRule> datRules = Settings.rvSettings.DatRules;
        bool updatingRule = false;
        int i;
        for (i = 0; i < datRules.Count; i++)
        {
            if (datRules[i] == _rule)
            {
                updatingRule = true;
                break;
            }

            if (string.Compare(datRules[i].DirKey, _rule.DirKey, StringComparison.Ordinal) > 0)
            {
                break;
            }
        }

        if (!updatingRule)
            datRules.Insert(i, _rule);

        Settings.rvSettings.SetRegExRules();

        UpdateGrid();
        Settings.WriteConfig();
        DatUpdate.InvalidateAllDATs(DB.DirRoot.Child(0), _rule.DirKey);

        if (IsSingleRuleMode)
            CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private async Task Delete()
    {
        string datLocation = _rule.DirKey;

        if (datLocation == "RomVault")
        {
            await ShowMessage("You cannot delete the " + datLocation + " Directory Settings", "RomVault Rom Location");
            return;
        }

        ChangesMade = true;

        DatUpdate.InvalidateAllDATs(DB.DirRoot.Child(0), datLocation);
        Settings.rvSettings.DatRules.RemoveAll(r => r.DirKey == datLocation);
        Settings.WriteConfig();

        UpdateGrid();
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private async Task DeleteSelected(IList? selectedItems)
    {
        ChangesMade = true;
        if (selectedItems is null || selectedItems.Count == 0)
            return;

        // Copy first: the selection collection changes when the grid is rebuilt.
        List<string> datLocations = selectedItems.OfType<DatRuleItem>().Select(item => item.RulePath).ToList();

        foreach (string datLocation in datLocations)
        {
            if (datLocation == "RomVault")
            {
                await ShowMessage("You cannot delete the " + datLocation + " Directory Settings", "RomVault Rom Location");
                continue;
            }

            DatUpdate.InvalidateAllDATs(DB.DirRoot.Child(0), datLocation);
            Settings.rvSettings.DatRules.RemoveAll(r => r.DirKey == datLocation);
        }
        Settings.WriteConfig();

        UpdateGrid();
    }

    [RelayCommand]
    private void ResetAll()
    {
        ChangesMade = true;
        foreach (DatRule rule in Settings.rvSettings.DatRules)
        {
            // Only rules that differ from the defaults affect how DATs are read, so only those need re-reading.
            if (rule.Compression != FileType.Zip ||
                rule.CompressionOverrideDAT ||
                rule.Merge != MergeType.Split ||
                rule.HeaderType != HeaderType.Optional ||
                rule.MergeOverrideDAT ||
                rule.SubDirType != RemoveSubType.KeepAllSubDirs ||
                rule.SingleArchive ||
                rule.MultiDATDirOverride ||
                rule.UseDescriptionAsDirName ||
                rule.UseIdForName ||
                rule.CompleteOnly)
                DatUpdate.InvalidateAllDATs(DB.DirRoot.Child(0), rule.DirKey);
        }

        Settings.rvSettings.ResetDatRules();
        Settings.WriteConfig();
        _rule = Settings.rvSettings.DatRules[0];
        UpdateGrid();
        SetDisplay();
    }

    [RelayCommand]
    private void Done() => CloseRequested?.Invoke(this, EventArgs.Empty);
}

public class DatRuleItem
{
    public DatRuleItem(DatRule rule, Color? rowColor)
    {
        Rule = rule;
        RulePath = rule.DirKey ?? "";
        ArchiveType = rule.CompressionSub.ToString();
        MergeType = rule.Merge.ToString();
        SingleArchive = rule.SingleArchive;
        RowBackground = rowColor is Color c ? new SolidColorBrush(c) : null;
    }

    public DatRule Rule { get; }
    public string RulePath { get; }
    public string ArchiveType { get; }
    public string MergeType { get; }
    public bool SingleArchive { get; }

    public IBrush? RowBackground { get; }
    public bool HasRowBackground => RowBackground is not null;
}
