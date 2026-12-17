using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RomVaultCore;
using System;

namespace RomVaultAv.ViewModels;

/// <summary>
/// Port of RomVault's UIFilterOptions: the game grid show/hide checkboxes and the name filter.
/// </summary>
public partial class FilterViewModel : ViewModelBase
 {
    /// <summary>A show/hide checkbox changed (and was saved to the settings).</summary>
    public event EventHandler? CheckedChanged;

    /// <summary>The name filter text changed.</summary>
    public event EventHandler<string>? FilterTextChanged;

    private bool _loading;
    [ObservableProperty]
    public partial bool bShowComplete { get; set; } = true;
    [ObservableProperty]
    public partial bool bShowPartial { get; set; } = true;

    [ObservableProperty]
    public partial bool bShowEmpty { get; set; } = true;

    [ObservableProperty]
    public partial bool bShowFixes { get; set; } = true;

    [ObservableProperty]
    public partial bool bShowMIA { get; set; } = true;

    [ObservableProperty]
    public partial bool bShowMerged { get; set; } = true;

    [ObservableProperty]
    public partial string FilterText { get; set; } = "";

    [RelayCommand]
    private void ResetFilter()
    {
        FilterText = "";
    }

    /// <summary>
    /// Sets the checkboxes from Settings.rvSettings. Call once the settings have been loaded.
    /// </summary>
    public void LoadFromSettings()
    {
        if (Settings.rvSettings is not Settings s)
            return;

        _loading = true;
        try
        {
            bShowComplete = s.chkBoxShowComplete;
            bShowPartial = s.chkBoxShowPartial;
            bShowEmpty = s.chkBoxShowEmpty;
            bShowFixes = s.chkBoxShowFixes;
            bShowMIA = s.chkBoxShowMIA;
            bShowMerged = s.chkBoxShowMerged;
        }
        finally
        {
            _loading = false;
        }
    }

    partial void OnbShowCompleteChanged(bool value) => ApplySetting(value, s => s.chkBoxShowComplete, (s, v) => s.chkBoxShowComplete = v);
    partial void OnbShowPartialChanged(bool value) => ApplySetting(value, s => s.chkBoxShowPartial, (s, v) => s.chkBoxShowPartial = v);
    partial void OnbShowEmptyChanged(bool value) => ApplySetting(value, s => s.chkBoxShowEmpty, (s, v) => s.chkBoxShowEmpty = v);
    partial void OnbShowFixesChanged(bool value) => ApplySetting(value, s => s.chkBoxShowFixes, (s, v) => s.chkBoxShowFixes = v);
    partial void OnbShowMIAChanged(bool value) => ApplySetting(value, s => s.chkBoxShowMIA, (s, v) => s.chkBoxShowMIA = v);
    partial void OnbShowMergedChanged(bool value) => ApplySetting(value, s => s.chkBoxShowMerged, (s, v) => s.chkBoxShowMerged = v);

    partial void OnFilterTextChanged(string value) => FilterTextChanged?.Invoke(this, value ?? "");

    // Same as UIFilterOptions.chkBoxShow*_CheckedChanged: save the setting, then notify.
    private void ApplySetting(bool value, Func<Settings, bool> get, Action<Settings, bool> set)
    {
        if (_loading || Settings.rvSettings is not Settings s || get(s) == value)
            return;

        set(s, value);
        Settings.WriteConfig();
        CheckedChanged?.Invoke(this, EventArgs.Empty);
    }
}
