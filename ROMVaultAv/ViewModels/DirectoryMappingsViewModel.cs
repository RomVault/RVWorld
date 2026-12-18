using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RomVaultCore;
using RomVaultCore.ReadDat;
using RomVaultCore.RvDB;
using RomVaultCore.Utils;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace RomVaultAv.ViewModels;

public partial class DirectoryMappingsViewModel : ViewModelBase
{
    private const string DefaultTitle = "Set Directory Mapping";
    private const string EditTitle = "Edit Existing Directory / DATs Mapping";

    private static readonly Color CMagenta = Color.FromRgb(255, 214, 255);
    private static readonly Color CGreen = Color.FromRgb(214, 255, 214);
    private static readonly Color CYellow = Color.FromRgb(255, 255, 214);
    private static readonly Color CRed = Color.FromRgb(255, 214, 214);

    private DirMapping _rule = new DirMapping { DirKey = "" };

    [ObservableProperty]
    public partial string Title { get; set; } = DefaultTitle;

    [ObservableProperty]
    public partial string RulePath { get; set; } = "";

    [ObservableProperty]
    public partial string DirLocation { get; set; } = "";

    /// <summary>
    /// True when opened for a single tree directory (WinForms SetDisplayType(true)):
    /// shows the Delete button, hides the existing-mappings grid, and Apply closes the window.
    /// </summary>
    [ObservableProperty]
    public partial bool IsSingleRuleMode { get; set; }

    public ObservableCollection<DirMappingItem> Mappings { get; } = new();

    public event EventHandler? CloseRequested;

    /// <summary>Supplied by the view: shows a modal message (text, caption).</summary>
    public Func<string, string, Task>? ShowMessageAsync { get; set; }

    /// <summary>Supplied by the view: shows a folder picker starting at the given location; returns the full path or null.</summary>
    public Func<string?, Task<string?>>? PickFolderAsync { get; set; }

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

    public void EditMapping(DirMappingItem item)
    {
        Title = EditTitle;
        _rule = item.Mapping;
        UpdateGrid();
        SetDisplay();
    }

    private static DirMapping FindRule(string dLocation)
    {
        foreach (DirMapping t in Settings.rvSettings.DirMappings)
        {
            if (string.Compare(t.DirKey, dLocation, StringComparison.Ordinal) == 0)
                return t;
        }

        return new DirMapping { DirKey = dLocation };
    }

    private void SetDisplay()
    {
        RulePath = _rule.DirKey ?? "";
        DirLocation = _rule.DirPath ?? "";
    }

    private void UpdateGrid()
    {
        string ruleKey = _rule.DirKey ?? "";

        Mappings.Clear();
        foreach (DirMapping t in Settings.rvSettings.DirMappings)
        {
            string key = t.DirKey ?? "";

            Color? rowColor = null;
            if (t.DirPath == "ToSort")
            {
                rowColor = Dim(CMagenta);
            }
            else if (t == _rule)
            {
                rowColor = Dim(CGreen);
            }
            else if (key.Length > ruleKey.Length && key.StartsWith(ruleKey + System.IO.Path.DirectorySeparatorChar, StringComparison.Ordinal))
            {
                rowColor = Dim(CYellow);
            }

            // A missing directory only marks the location cell, as in the original.
            Color? locationColor = string.IsNullOrEmpty(t.DirPath) || !RVIO.Directory.Exists(t.DirPath) ? CRed : rowColor;

            Mappings.Add(new DirMappingItem(t, rowColor, locationColor));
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

    [RelayCommand]
    private void ClearDirLocation()
    {
        DirLocation = _rule.DirKey switch
        {
            "RomVault" => "RomRoot",
            "ToSort" => "ToSort",
            _ => ""
        };
    }

    [RelayCommand]
    private async Task BrowseDirLocation()
    {
        if (PickFolderAsync is null)
            return;

        string? selectedPath = await PickFolderAsync(DirLocation);
        if (string.IsNullOrEmpty(selectedPath))
            return;

        DirLocation = RelativePath.MakeRelative(AppDomain.CurrentDomain.BaseDirectory, selectedPath);
    }

    [RelayCommand]
    private async Task Apply()
    {
        string newDir = DirLocation;
        if (string.IsNullOrWhiteSpace(newDir))
        {
            await ShowMessage("You must select a directory.", "No Directory Selected");
            return;
        }
        if (!RVIO.Directory.Exists(newDir))
        {
            await ShowMessage("The directory you have selected does not exist.", "Directory does not exist");
            return;
        }

        _rule.DirPath = newDir;

        List<DirMapping> dirMappings = Settings.rvSettings.DirMappings;
        bool updatingRule = false;
        int i;
        for (i = 0; i < dirMappings.Count; i++)
        {
            if (dirMappings[i] == _rule)
            {
                updatingRule = true;
                break;
            }

            if (string.Compare(dirMappings[i].DirKey, _rule.DirKey, StringComparison.Ordinal) > 0)
            {
                break;
            }
        }

        if (!updatingRule)
            dirMappings.Insert(i, _rule);

        UpdateGrid();
        Settings.WriteConfig();

        if (IsSingleRuleMode)
            CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private async Task Delete()
    {
        string datLocation = _rule.DirKey;

        if (datLocation == "RomVault")
        {
            await ShowMessage("You cannot delete the base RomVault directory mapping", "RomVault Rom Location");
            return;
        }

        DatUpdate.InvalidateAllDATs(DB.DirRoot.Child(0), datLocation);
        Settings.rvSettings.DirMappings.RemoveAll(m => m.DirKey == datLocation);
        Settings.WriteConfig();

        UpdateGrid();
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private async Task DeleteSelected(IList? selectedItems)
    {
        if (selectedItems is null || selectedItems.Count == 0)
            return;

        // Copy first: the selection collection changes when the grid is rebuilt.
        List<string> datLocations = selectedItems.OfType<DirMappingItem>().Select(item => item.RulePath).ToList();

        foreach (string datLocation in datLocations)
        {
            if (datLocation == "RomVault")
            {
                await ShowMessage("You cannot delete the " + datLocation + " Directory Settings", "RomVault Rom Location");
                continue;
            }

            DatUpdate.InvalidateAllDATs(DB.DirRoot.Child(0), datLocation);
            Settings.rvSettings.DirMappings.RemoveAll(m => m.DirKey == datLocation);
        }
        Settings.WriteConfig();

        UpdateGrid();
    }

    [RelayCommand]
    private void ResetAll()
    {
        Settings.rvSettings.ResetDirMappings();
        Settings.WriteConfig();
        _rule = Settings.rvSettings.DirMappings[0];
        UpdateGrid();
        SetDisplay();
    }

    [RelayCommand]
    private void Done() => CloseRequested?.Invoke(this, EventArgs.Empty);
}

public class DirMappingItem
{
    public DirMappingItem(DirMapping mapping, Color? rowColor, Color? locationColor)
    {
        Mapping = mapping;
        RulePath = mapping.DirKey ?? "";
        DirLocation = mapping.DirPath ?? "";
        PathBackground = rowColor is Color pc ? new SolidColorBrush(pc) : null;
        LocationBackground = locationColor is Color lc ? new SolidColorBrush(lc) : null;
    }

    public DirMapping Mapping { get; }
    public string RulePath { get; }
    public string DirLocation { get; }

    public IBrush? PathBackground { get; }
    public bool HasPathBackground => PathBackground is not null;

    public IBrush? LocationBackground { get; }
    public bool HasLocationBackground => LocationBackground is not null;
}
