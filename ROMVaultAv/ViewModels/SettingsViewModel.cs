using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RomVaultCore;
using RomVaultCore.Utils;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace RomVaultAv.ViewModels;

/// <summary>
/// View model for <see cref="Views.SettingsView"/> (port of the WinForms FrmSettings).
/// Values are copied from <see cref="Settings.rvSettings"/> on <see cref="Load"/> and only
/// written back (and saved) by the OK command.
/// </summary>
public partial class SettingsViewModel : ViewModelBase
{
    public IReadOnlyList<string> FixLevels { get; } = new[]
    {
        "Level 1 - Fast copy Match on CRC",
        "Level 2 - Fast copy if SHA1 scanned",
        "Level 3 - Uncompress/Hash/Compress"
    };

    public IReadOnlyList<string> ZstdWorkerOptions { get; } =
        new[] { "Auto" }.Concat(Enumerable.Range(1, 64).Select(i => i.ToString())).ToArray();

    public IReadOnlyList<string> SevenZipStructures { get; } = new[]
    {
        "LZMA Solid - rv7z",
        "LZMA Non-Solid",
        "ZSTD Solid",
        "ZSTD Non-Solid"
    };

    // Core Settings
    [ObservableProperty]
    public partial string DatRoot { get; set; } = "";

    [ObservableProperty]
    public partial int FixLevelIndex { get; set; }

    [ObservableProperty]
    public partial string IgnoreFiles { get; set; } = "";

    [ObservableProperty]
    public partial decimal? FindFixIndexMiB { get; set; }

    [ObservableProperty]
    public partial bool DoubleCheckDelete { get; set; }

    [ObservableProperty]
    public partial bool CacheSaveTimerEnabled { get; set; }

    [ObservableProperty]
    public partial decimal? CacheSaveTimePeriod { get; set; } = 10;
        

    // DatVault
    [ObservableProperty]
    public partial string DatVaultKey { get; set; } = "";

    [ObservableProperty]
    public partial bool ShowDatVaultKey { get; set; }

    [ObservableProperty]
    public partial bool DeleteOldCueFiles { get; set; }

    // MIA
    [ObservableProperty]
    public partial decimal? MIADays { get; set; } = 14;

    [ObservableProperty]
    public partial bool ShowNewMIA { get; set; }

    [ObservableProperty]
    public partial bool SendFoundMIA { get; set; }

    [ObservableProperty]
    public partial bool SendFoundMIAAnon { get; set; }

    // Compression
    [ObservableProperty]
    public partial int ZstdWorkersIndex { get; set; }

    [ObservableProperty]
    public partial int SevenZipStructureIndex { get; set; }

    // Logging
    [ObservableProperty]
    public partial bool DetailedFixReporting { get; set; }

    [ObservableProperty]
    public partial bool DebugLogsEnabled { get; set; }

    [ObservableProperty]
    public partial bool DoNotReportFeedback { get; set; }

    private int _previousMIADays;

    /// <summary>ShowNewMIA as it was when the dialog was opened.</summary>
    public bool PreviousShowNewMIA { get; private set; }

    /// <summary>True after OK if the MIA days value was changed.</summary>
    public bool MIADaysChanged { get; private set; }

    public event EventHandler? CloseRequested;

    /// <summary>Supplied by the view: shows a modal message (text, caption).</summary>
    public Func<string, string, Task>? ShowMessageAsync { get; set; }

    /// <summary>Supplied by the view: shows a folder picker starting at the given location, returns the chosen full path or null.</summary>
    public Func<string?, Task<string?>>? PickFolderAsync { get; set; }

    /// <summary>
    /// Online DATVault key check. The WinForms build gets this from the Windows-only Extensions
    /// add-in (ExtHelper.ValidateKey), so it is supplied by the host here; null means unavailable.
    /// </summary>
    public static Func<string, bool>? KeyValidator { get; set; }

    public void Load()
    {
        Settings s = Settings.rvSettings;

        DatRoot = s.DatRoot ?? "";
        FixLevelIndex = (int)s.FixLevel;
        IgnoreFiles = string.Concat((s.IgnoreFiles ?? new List<string>()).Select(f => f + Environment.NewLine));
        FindFixIndexMiB = Math.Clamp(s.FindFixIndexMiB, 0, 512);
        DoubleCheckDelete = s.DoubleCheckDelete;
        CacheSaveTimerEnabled = s.CacheSaveTimerEnabled;
        CacheSaveTimePeriod = Math.Clamp(s.CacheSaveTimePeriod, 5, 60);
    
        DatVaultKey = s.DATUpdateKey ?? "";
        DeleteOldCueFiles = s.DeleteOldCueFiles;

        MIADays = Math.Clamp(s.MIADays, 0, 1000);
        ShowNewMIA = s.ShowNewMIA;
        SendFoundMIA = s.MIACallback;
        SendFoundMIAAnon = s.MIAAnon;

        ZstdWorkersIndex = s.zstdCompCount >= ZstdWorkerOptions.Count ? 0 : s.zstdCompCount;
        SevenZipStructureIndex = s.sevenZDefaultStruct;

        DetailedFixReporting = s.DetailedFixReporting;
        DebugLogsEnabled = s.DebugLogsEnabled;
        DoNotReportFeedback = s.DoNotReportFeedback;

        _previousMIADays = s.MIADays;
        PreviousShowNewMIA = s.ShowNewMIA;
    }

    [RelayCommand]
    private async Task BrowseDatRoot()
    {
        if (PickFolderAsync is null)
            return;

        string? selectedPath = await PickFolderAsync(DatRoot);
        if (string.IsNullOrEmpty(selectedPath))
            return;

        DatRoot = RelativePath.MakeRelative(AppDomain.CurrentDomain.BaseDirectory, selectedPath);
    }

    [RelayCommand]
    private async Task ValidateKey()
    {
        const string caption = "DATVault Key Validation";

        if (string.IsNullOrWhiteSpace(DatVaultKey))
        {
            await ShowMessage("Please enter a DATVault key.", caption);
            return;
        }

        if (KeyValidator is null)
        {
            await ShowMessage("DATVault key validation is not available in this build.", caption);
            return;
        }

        string key = DatVaultKey;
        try
        {
            bool res = await Task.Run(() => KeyValidator(key));
            await ShowMessage((res ? "Valid" : "Invalid") + " Key", caption);
        }
        catch (InvalidOperationException ex)
        {
            await ShowMessage(ex.Message, caption);
        }
    }

    [RelayCommand]
    private void Ok()
    {
        Settings s = Settings.rvSettings;

        s.DatRoot = DatRoot;
        s.FixLevel = (EFixLevel)FixLevelIndex;

        s.IgnoreFiles = IgnoreFiles
            .Replace("\r", "")
            .Split('\n')
            .Select(f => f.Trim())
            .Where(f => !string.IsNullOrEmpty(f))
            .ToList();
        s.SetRegExRules();

        s.DetailedFixReporting = DetailedFixReporting;
        s.FindFixIndexMiB = (int)(FindFixIndexMiB ?? 0);
        s.DoubleCheckDelete = DoubleCheckDelete;
        s.DebugLogsEnabled = DebugLogsEnabled;
        s.CacheSaveTimerEnabled = CacheSaveTimerEnabled;
        s.CacheSaveTimePeriod = (int)(CacheSaveTimePeriod ?? 10);

        s.MIACallback = SendFoundMIA;
        s.MIAAnon = SendFoundMIAAnon;
        s.DeleteOldCueFiles = DeleteOldCueFiles;

        s.zstdCompCount = ZstdWorkersIndex;
        s.sevenZDefaultStruct = SevenZipStructureIndex;
 
        s.DoNotReportFeedback = DoNotReportFeedback;

        s.MIADays = (int)(MIADays ?? _previousMIADays);
        s.ShowNewMIA = ShowNewMIA;

        s.DATUpdateKey = DatVaultKey;

        Settings.WriteConfig();

        MIADaysChanged = s.MIADays != _previousMIADays;

        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void Cancel() => CloseRequested?.Invoke(this, EventArgs.Empty);

    private Task ShowMessage(string text, string caption)
    {
        return ShowMessageAsync?.Invoke(text, caption) ?? Task.CompletedTask;
    }
}
