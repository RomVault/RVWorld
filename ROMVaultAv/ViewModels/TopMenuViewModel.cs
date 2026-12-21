using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RomVaultCore;
using System;

namespace RomVaultAv.ViewModels;

public partial class TopMenuViewModel : ViewModelBase
{
    /// <summary>
    /// Set to false while a long running operation is in progress, so the
    /// menu items grey out.
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UpdateNewDATsCommand))]
    [NotifyCanExecuteChangedFor(nameof(RefreshAllDATsCommand))]
    [NotifyCanExecuteChangedFor(nameof(ScanRomsLevel1Command))]
    [NotifyCanExecuteChangedFor(nameof(ScanRomsLevel2Command))]
    [NotifyCanExecuteChangedFor(nameof(ScanRomsLevel3Command))]
    [NotifyCanExecuteChangedFor(nameof(FindFixesCommand))]
    [NotifyCanExecuteChangedFor(nameof(FixRomsCommand))]
    [NotifyCanExecuteChangedFor(nameof(FixDatReportCommand))]
    [NotifyCanExecuteChangedFor(nameof(FullReportCommand))]
    [NotifyCanExecuteChangedFor(nameof(FixReportCommand))]
    [NotifyCanExecuteChangedFor(nameof(RomVaultSettingsCommand))]
    [NotifyCanExecuteChangedFor(nameof(DirectoryDATRulesCommand))]
    [NotifyCanExecuteChangedFor(nameof(DirectoryMappingsCommand))]
    [NotifyCanExecuteChangedFor(nameof(NkdsSnapshotsCommand))]
    [NotifyCanExecuteChangedFor(nameof(AddToSortCommand))]
    public partial bool IsIdle { get; set; } = true;


    public event EventHandler? UpdateNewDATsRequested;
    public event EventHandler? RefreshAllDATsRequested;
    public event EventHandler<EScanLevel>? ScanRomsRequsted;
    public event EventHandler? FindFixesRequested;
    public event EventHandler? FixRomsRequested;
    public event EventHandler? FixDatReportRequested;
    public event EventHandler? FullReportRequested;
    public event EventHandler? FixReportRequested;

    public event EventHandler? ShowDirectorySettingsRequested;
    public event EventHandler? ShowDirectoryMappingsRequested;
    public bool SupportsNkds => RVNkds.Workspace.Supported;
    public event EventHandler? NkdsSnapshotsRequested;
    public event EventHandler? ShowSettingsRequested;
    public event EventHandler? AddToSortRequested;
    public event EventHandler? AboutRequested;
    public event EventHandler? ShowIconKeyRequested;

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void UpdateNewDATs() => UpdateNewDATsRequested?.Invoke(this, EventArgs.Empty);

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void RefreshAllDATs() => RefreshAllDATsRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>
    /// Set by the view to whether Shift was held when Update MIA was activated (forces a full MIA re-apply).
    /// </summary>
    public bool UpdateMIAShiftHeld { get; set; }



    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void ScanRomsLevel1() => ScanRomsRequsted?.Invoke(this, EScanLevel.Level1);
    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void ScanRomsLevel2() => ScanRomsRequsted?.Invoke(this, EScanLevel.Level2);
    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void ScanRomsLevel3() => ScanRomsRequsted?.Invoke(this, EScanLevel.Level3);

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void FindFixes() => FindFixesRequested?.Invoke(this, EventArgs.Empty);

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void FixRoms() => FixRomsRequested?.Invoke(this, EventArgs.Empty);

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void FixDatReport() => FixDatReportRequested?.Invoke(this, EventArgs.Empty);

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void FullReport() => FullReportRequested?.Invoke(this, EventArgs.Empty);

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void FixReport() => FixReportRequested?.Invoke(this, EventArgs.Empty);

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void RomVaultSettings() => ShowSettingsRequested?.Invoke(this, EventArgs.Empty);

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void DirectoryDATRules() => ShowDirectorySettingsRequested?.Invoke(this, EventArgs.Empty);
    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void DirectoryMappings() => ShowDirectoryMappingsRequested?.Invoke(this, EventArgs.Empty);


    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void NkdsSnapshots() => NkdsSnapshotsRequested?.Invoke(this, EventArgs.Empty);

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void AddToSort() => AddToSortRequested?.Invoke(this, EventArgs.Empty);


    [RelayCommand]
    private void About() => AboutRequested?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private void IconKey() => ShowIconKeyRequested?.Invoke(this, EventArgs.Empty);


}
