using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using DATReader.DatStore;
using DATReader.DatWriter;
using RomVaultAv.Views;
using RomVaultCore;
using RomVaultCore.FindFix;
using RomVaultCore.FixFile;
using RomVaultCore.ReadDat;
using RomVaultCore.RvDB;
using RomVaultCore.Scanner;
using RomVaultCore.Utils;
using RVNkds;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;


namespace RomVaultAv.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    public TopMenuViewModel TopMenu { get; } = new();
    public LeftButtonsViewModel LeftButtons { get; } = new();

    public DatInfoViewModel TopDat { get; } = new();
    public GameInfoViewModel TopGame { get; } = new();
    public FilterViewModel Filter { get; } = new();

    public RVTreeViewModel Tree { get; } = new();

    public GameGridViewModel GameGrid { get; } = new();
    public RomGridViewModel RomGrid { get; } = new();

    private IconKeyView? _iconKeyView;

    [ObservableProperty]
    public bool working = false;

    /// <summary>
    /// While a job is running, periodically refreshes the tree, game grid and DAT info (FrmMain.timer1).
    /// </summary>
    private readonly DispatcherTimer _workingTimer = new() { Interval = TimeSpan.FromMilliseconds(2000) };

    /// <summary>
    /// Root nodes of the check-box tree.
    /// </summary>


    public MainWindowViewModel()
    {
        _workingTimer.Tick += WorkingTimer_Tick;

        TopMenu.UpdateNewDATsRequested += OnUpdateNewDATsRequested;
        TopMenu.RefreshAllDATsRequested += OnRefreshAllDATsRequested;
        TopMenu.ScanRomsRequsted += OnScanRomsTopMenuClicked;
        TopMenu.FindFixesRequested += (sender, e) => FindFixes();
        TopMenu.FixRomsRequested += (sender, e) => FixFiles();
        TopMenu.FixDatReportRequested += async (sender, e) => await MakeFixDat(DB.DirRoot.Child(0), true);
        TopMenu.FullReportRequested += async (sender, e) => { if (MainWindow is { } w) await Helper.Report.GenerateReportAsync(w); };
        TopMenu.FixReportRequested += async (sender, e) => { if (MainWindow is { } w) await Helper.Report.GenerateFixReportAsync(w); };

        TopMenu.ShowDirectorySettingsRequested += (sender, e) => ShowDirectorySettings("RomVault", false);
        TopMenu.ShowDirectoryMappingsRequested += (sender, e) => ShowDirectoryMappings("RomVault", false);
        TopMenu.ShowIconKeyRequested += (sender, e) => ShowIconKey();
        TopMenu.ShowSettingsRequested += OnShowSettingsRequested;
        TopMenu.NkdsSnapshotsRequested += OnNkdsSnapshotsRequested;
        TopMenu.AddToSortRequested += OnAddToSortRequested;
        TopMenu.AboutRequested += async (sender, e) => { if (MainWindow is { } w) await new Views.AboutView().ShowDialog(w); };

        LeftButtons.UpdateDatsClicked += OnUpdateDatsClicked;
        LeftButtons.ScanRomsClicked += OnScanRomsClicked;
        LeftButtons.FindFixesClicked += OnFindFixesClicked;
        LeftButtons.FixFilesClicked += OnFixFilesClicked;
        LeftButtons.ReportClicked += async (sender, e) => await MakeFixDat(DB.DirRoot.Child(0), !e.IsRightClick);
        LeftButtons.TreePresetClicked += OnTreePresetClicked;

        Tree.RowSelected += OnTreeRowSelected;
        Tree.Rebuilt += RefreshSnapshotStatus;
        Tree.RowChecked += OnTreeRowChecked;
        Tree.DirSettingsRequested += (sender, node) => ShowDirectorySettings(node.dTree.TreeFullName, true);
        Tree.DirMappingsRequested += (sender, node) => ShowDirectoryMappings(node.dTree.TreeFullName, true);
        Tree.ScanRequested += (sender, e) => ScanRoms(e.Level, e.Node.dTree);
        Tree.OpenDirectoryRequested += (sender, node) => OpenDirectory(node.dTree);
        Tree.SaveFixDatsRequested += async (sender, node) => await MakeFixDat(node.dTree, true);
        Tree.SaveFullDatRequested += (sender, node) => SaveFullDat(node.dTree);
        Tree.ResetCorruptRequested += (sender, node) => ResetCorrupt(node.dTree);
        Tree.ShowMessageAsync = (text, caption) => MainWindow is Window owner ? Helper.MessageBox.ShowAsync(owner, text, caption) : Task.CompletedTask;
        GameGrid.RowSelected += OnGameGridSelected;
        GameGrid.RowDoubleClicked += OnGameGridDoubleCheck;

        // FrmMain.ctrFilter_CheckedChanged / ctrFilter_FilterTextChanged
        Filter.CheckedChanged += (sender, e) => GameGrid.Refresh();
        Filter.FilterTextChanged += (sender, text) =>
        {
            GameGrid.FilterText = text;
            GameGrid.Refresh();
        };

    }

    private bool isWorking() => Working;

    private void ShowIconKey()
    {
        if (_iconKeyView == null)
        {
            _iconKeyView = new IconKeyView();
            _iconKeyView.Closed += (s, e) => _iconKeyView = null;
            _iconKeyView.Show();
        }
        else
        {
            _iconKeyView.Activate();
        }
    }

    private ThreadWorker _thWrk;
    /// <summary>
    /// Performs the expensive start-up work while the splash screen is visible.
    /// Runs on a background thread, so do not touch UI objects here.
    /// </summary>
    public async Task LoadAsync(IProgress<string> progress, IProgress<object>? workerProgress = null, CancellationToken cancellationToken = default)
    {
        progress.Report("Loading Settings...");
        await Task.Run(() =>
        {
            Settings.checkdirs();
            Settings.rvSettings = new Settings();
            Settings.rvSettings = Settings.SetDefaults(out string errorReadingSettings);
        }, cancellationToken);

        Filter.LoadFromSettings();

        progress.Report("Loading Cache...");

        await Task.Run(() =>
        {
            _thWrk = new ThreadWorker(StartUpCode)
            {
                wReport = e => { BgwProgressChanged(e); workerProgress?.Report(e); },
                wFinal = BgwRunWorkerCompleted
            };
            StartUpCode(_thWrk);
        }, cancellationToken);

        progress.Report("Ready.");

        Tree.Setup(DB.DirRoot);

        OnGameGridDoubleCheck(null, new RowDoubleClickEventArgs(DB.DirRoot.Child(0), false));

        TopGame.Set(DB.DirRoot.Child(0));
        RomGrid.Set(DB.DirRoot.Child(0));
    }

    private void OnUpdateNewDATsRequested(object? sender, EventArgs e)
    {
        RootDirsCreate.CheckDatRoot();
        UpdateDats();
    }


    private void OnRefreshAllDATsRequested(object? sender, EventArgs e)
    {
        RootDirsCreate.CheckDatRoot();
        DatUpdate.InvalidateAllDATs(DB.DirRoot.Child(0), @"DatRoot\");
        UpdateDats();
    }

    private void OnUpdateDatsClicked(object? sender, ButtonClickInfo e)
    {
        if (e.IsRightClick)
        {
            Extensions.ExtHelper.DatVaultRightClick();
            return;
        }

        RootDirsCreate.CheckDatRoot();
        if (e.IsShift)
        {
            DatUpdate.InvalidateAllDATs(DB.DirRoot.Child(0), @"DatRoot\");
        }
        UpdateDats();
    }

    private void OnTreePresetClicked(object? sender, TreePresetClickInfo e)
    {
        var store = new DatTreeStatusStore();
        if (e.IsRightClick)
        {
            store.write(e.Index);
            return;
        }

        store.read(e.Index);
        Tree.RefreshTreeSettings();
    }

    private void OnScanRomsClicked(object? sender, ButtonClickInfo e)
    {
        ScanRoms(EScanLevel.Level2);
    }

    private void OnScanRomsTopMenuClicked(object? sender, EScanLevel e)
    {
        ScanRoms(e);
    }

    private void OnFindFixesClicked(object? sender, ButtonClickInfo e)
    {
        FindFixes(false);
    }

    private void OnFixFilesClicked(object? sender, ButtonClickInfo e)
    {
        FixFiles();
    }

    private void OnGameGridDoubleCheck(object? sender, RowDoubleClickEventArgs e)
    {
        RvFile target = e.IsLeftButton ? e.File : e.File.Parent;

        if (target == null)
            return;
        if (target.Game != null)
            return;
        // Selecting the tree node raises Tree.RowSelected, which updates TopDat and GameGrid.
        if (!Tree.Select(target))
        {
            TopDat.Set(target);
            GameGrid.Set(target);
        }
    }

    private void OnGameGridSelected(object? sender, RvFile e)
    {
        TopGame.Set(e);
        RomGrid.Set(e);
    }

    private void OnTreeRowSelected(object? sender, RVTreeRowViewModel e)
    {
        TopDat.Set(e.dTree);
        GameGrid.Set(e.dTree);
    }

    private void OnTreeRowChecked(object? sender, RVTreeRowViewModel e)
    {
        RepairStatus.ReportStatusReset(true);
        TopDat.Set(e.dTree);
        GameGrid.Set(e.dTree);
    }


    [ObservableProperty] public partial NkdsViewModel? Nkds { get; set; }

    internal async Task CheckArchiveIfDue(bool startup = false)
    {
        try
        {
            if (Nkds == null && File.Exists(Workspace.ProfilePath))
                Nkds = new NkdsViewModel(Workspace.ProfilePath);
            if (startup && Nkds != null)
            {
                await Nkds.ReconnectAsync();
                if (_statusScan == null)
                    RefreshSnapshotStatus();
            }
            else if (Nkds != null)
                await Nkds.CheckIfDue(DateTime.UtcNow);
        }
        catch (Exception ex)
        {
            // A broken profile is also reported when opening the manager.
            System.Diagnostics.Trace.TraceError(ex.Message);
        }
    }

    // Check on the worker thread. A stale FUSE mount can block on network I/O.
    private WorkerStart CheckWorkingCopies(WorkerStart start) => worker =>
    {
        if (OperatingSystem.IsLinux())
        {
            try
            {
                if (Nkds?.BlocksChanges == true)
                    throw new IOException("Wait for NKDS to finish or open NKDS snapshots to cancel before scanning or fixing ROMs.");
                Workspace.Load(Workspace.ProfilePath)?.CheckMappings(Settings.rvSettings.DirMappings.Select(m => m.DirPath));
            }
            catch (Exception ex)
            {
                worker.Report(new bgwShowError(Workspace.ProfilePath, ex.Message));
                worker.Report(new bgwText(ex.Message));
                worker.Cancel();
                return;
            }
        }
        if (!worker.CancellationPending)
            start(worker);
    };

    private async void OnNkdsSnapshotsRequested(object? sender, EventArgs e)
    {
        if (Working || MainWindow is not { } owner)
            return;

        try
        {
            Nkds ??= new NkdsViewModel(Workspace.ProfilePath);
            Working = true;
            await new NkdsView { DataContext = Nkds }.ShowDialog(owner);
        }
        catch (Exception ex)
        {
            await Helper.MessageBox.ShowAsync(owner, ex.Message, "NKDS snapshots");
        }
        finally
        {
            Working = false;
        }
    }

    private async void OnShowSettingsRequested(object? sender, EventArgs e)
    {
        Window? owner = (Avalonia.Application.Current?.ApplicationLifetime as Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)?.MainWindow;
        if (owner is null)
            return;

        Views.SettingsView view = new Views.SettingsView();
        view.Load();
        await view.ShowDialog(owner);

        SettingsViewModel? result = view.ViewModel;
        if (result is null)
            return;

        if (!result.MIADaysChanged && Settings.rvSettings.ShowNewMIA == result.PreviousShowNewMIA)
            return;

        if (Settings.rvSettings.ShowNewMIA != result.PreviousShowNewMIA)
        {
            // Clear with the old ShowNewMIA value so the old statuses are correctly removed,
            // then put the new value back; the update below applies everything as now required.
            Settings.rvSettings.ShowNewMIA = !Settings.rvSettings.ShowNewMIA;
            Extensions.MIA.ClearOut();
            Settings.rvSettings.ShowNewMIA = !Settings.rvSettings.ShowNewMIA;
        }

        await UpdateMIA(Extensions.MIA.MIAUpdateType.doUpdate);
    }

    /// <summary>
    /// Fetches the MIA list and re-applies the MIA statuses (FrmMain.updateMIACallback).
    /// </summary>
    public void UpdateMIAFromExtension() => _ = UpdateMIA(Extensions.MIA.MIAUpdateType.Regular);

    private async Task UpdateMIA(Extensions.MIA.MIAUpdateType updateType)
    {
        if (Working || MainWindow is not { } owner)
            return;

        Extensions.MIA.updateType = updateType;
        Views.ProgressWindow window = new Views.ProgressWindow("Scanning Dats", Extensions.MIA.UpdateMIA, () => { }, true);
        await window.ShowDialog(owner);

        DatSetSelected(Tree.SelectedNode?.dTree);
    }

    private async void ShowDirectorySettings(string location, bool singleRuleMode)
    {
        Window? owner = (Avalonia.Application.Current?.ApplicationLifetime as Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)?.MainWindow;
        if (owner is null)
            return;

        Views.DirectorySettingsView view = new Views.DirectorySettingsView(location, singleRuleMode);
        await view.ShowDialog(owner);

        // Changed rules alter how DATs are read, so re-read them.
        if (view.ViewModel?.ChangesMade == true)
            UpdateDats();
    }

    private void ShowDirectoryMappings(string location, bool singleRuleMode)
    {
        if (Nkds?.BlocksChanges == true && MainWindow is { } window)
        {
            _ = Helper.MessageBox.ShowAsync(window, "Finish or cancel NKDS verification before changing mappings.", "NKDS snapshots");
            return;
        }
        Views.DirectoryMappingsView view = new Views.DirectoryMappingsView(location, singleRuleMode);
        view.Closed += (_, _) => RefreshSnapshotStatus();
        Window? owner = (Avalonia.Application.Current?.ApplicationLifetime as Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)?.MainWindow;
        if (owner is null)
            view.Show();
        else
            view.ShowDialog(owner);
    }

    private async void OnAddToSortRequested(object? sender, EventArgs e)
    {
        if (Working)
            return;

        Window? owner = MainWindow;
        if (owner is null)
            return;

        string? selectedPath = await Helper.FolderPicker.PickFolderAsync(owner, "Select new ToSort Folder", null);
        if (selectedPath is null || Working)
            return;

        AddToSort(selectedPath);
    }

    /// <summary>
    /// Adds <paramref name="selectedPath"/> as the last ToSort directory and saves the DB.
    /// </summary>
    public void AddToSort(string selectedPath)
    {
        RvFile ts = new RvFile(FileType.Dir)
        {
            Name = RVIO.DirectoryPath.ForStorage(selectedPath),
            DatStatus = DatStatus.InToSort,
            Tree = new RvTreeRow()
        };
        ts.Tree.SetChecked(RvTreeRow.TreeSelect.Locked, false);

        DB.DirRoot.ChildAdd(ts, DB.DirRoot.ChildCount);

        RepairStatus.ReportStatusReset();
        Tree.Setup(DB.DirRoot);

        // Selecting the tree node raises Tree.RowSelected, which updates TopDat and GameGrid.
        if (!Tree.Select(ts))
        {
            TopDat.Set(ts);
            GameGrid.Set(ts);
        }

        DB.Write();
    }

    private static Window? MainWindow =>
        (Avalonia.Application.Current?.ApplicationLifetime as Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)?.MainWindow;

    private static async void OpenDirectory(RvFile dir)
    {
        Window? owner = MainWindow;
        if (owner is null || !Directory.Exists(dir.FullName))
            return;

        try
        {
            await owner.Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(Path.GetFullPath(dir.FullName)));
        }
        catch
        {
            // Matches RVProcess.StartDIR: failing to open a file browser is not an error.
        }
    }

    /// <summary>
    /// Asks for an output folder (remembered in FixDatOutPath) and writes fix DATs for <paramref name="baseDir"/> and below.
    /// </summary>
    public static async Task MakeFixDat(RvFile baseDir, bool redOnly)
    {
        Window? owner = MainWindow;
        if (owner is null)
            return;

        string title = "Please select fixdat files destination. NOTE: " + (redOnly
            ? "reports will include Missing & MIA items only (omitting any Fixable items that may be present)"
            : "reports will include both Missing, MIA and Fixable items");

        string? selectedPath = await Helper.FolderPicker.PickFolderAsync(owner, title, Settings.rvSettings.FixDatOutPath);
        if (selectedPath is null)
            return;

        if (!Directory.Exists(selectedPath))
        {
            await Helper.MessageBox.ShowAsync(owner, "Output Directory Not Found.", "Error");
            return;
        }

        if (selectedPath != Settings.rvSettings.FixDatOutPath)
        {
            Settings.rvSettings.FixDatOutPath = selectedPath;
            Settings.WriteConfig();
        }

        FixDatReport.RecursiveDatTree(Settings.rvSettings.FixDatOutPath, baseDir, redOnly);
    }

    private static async void SaveFullDat(RvFile dir)
    {
        Window? owner = MainWindow;
        if (owner is null)
            return;

        IStorageFile? file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save an Dat File",
            SuggestedFileName = dir.Name,
            DefaultExtension = "dat",
            FileTypeChoices = new[] { new FilePickerFileType("DAT file") { Patterns = new[] { "*.dat" } } }
        });

        string? fileName = file?.TryGetLocalPath();
        if (string.IsNullOrEmpty(fileName))
            return;

        DatHeader dh = new ExternalDatConverterTo().ConvertToExternalDat(dir);
        DatXMLWriter.WriteDat(fileName, dh);
    }

    private void ResetCorrupt(RvFile dir)
    {
        ClearPartial.ResetCorrupt(dir);

        RVTreeRowViewModel? selected = Tree.SelectedNode;
        if (selected is not null)
        {
            TopDat.Set(selected.dTree);
            GameGrid.Set(selected.dTree);
        }
    }

    private static void StartUpCode(ThreadWorker thWrk)
    {
        RepairStatus.InitStatusCheck();
        DB.Read(thWrk);
    }

    private void BgwProgressChanged(object e)
    {
    }

    private void BgwRunWorkerCompleted()
    {
    }

    partial void OnWorkingChanged(bool value)
    {
        TopMenu.IsIdle = !value;
        LeftButtons.IsIdle = !value;
        Tree.IsIdle = !value;
        RefreshSnapshotStatus();
    }


    private void Start()
    {
        Working = true;
        _workingTimer.Start();
    }

    private void Finish()
    {
        Working = false;
        _workingTimer.Stop();
        DatSetSelected(Tree.SelectedNode?.dTree);
    }

    private void WorkingTimer_Tick(object? sender, EventArgs e)
    {
        try
        {
            Tree.Refresh();
            GameGrid.Refresh();
            if (Tree.SelectedNode is { } selected)
                TopDat.Set(selected.dTree);
        }
        catch
        {
            // The worker thread is changing the DB while we read it; the next tick or Finish will catch up.
        }
    }

    /// <summary>
    /// Refreshes the tree and shows <paramref name="cf"/> in the DAT info and game grid (FrmMain.DatSetSelected).
    /// </summary>
    private void DatSetSelected(RvFile? cf)
    {
        Tree.Refresh();

        if (cf is null)
            return;

        TopDat.Set(cf);
        // Refresh keeps the selected game, which in turn refreshes the game info and ROM grid.
        if (ReferenceEquals(GameGrid.CurrentDir, cf))
            GameGrid.Refresh();
        else
            GameGrid.Set(cf);
    }



    List<RvFile> parents = new List<RvFile>();
    RvFile? selected = null;

    public void UpdateDats()
    {
        Window? owner = MainWindow;
        if (owner is null)
            return;

        // incase the selected tree item(DAT) is removed from the tree in the updated we need to build a parent list and traverse up it until we find a parent item still in the tree.
        parents = new List<RvFile>();

        // build a list of the selected item in the Tree view and all the items up the parent list from there back to the root.
        selected = Tree.SelectedNode?.dTree;
        while (selected != null)
        {
            parents.Add(selected);
            selected = selected.Parent;
        }

        // update the dats (modal, so like FrmMain this does not use Start/Finish)
        ProgressWindow window = new ProgressWindow("Scanning Dats", DatUpdate.UpdateDat, UpdateFinished, true);
        window.ShowDialog(owner);

    }

    private void UpdateFinished()
    {
        // rebuild the tree
        Tree.Setup(DB.DirRoot);

        // if the rvFile.Parent is null it have been removed from the tree so remove it from the list.
        // set up until we find a rvFile with a parent.
        while (parents.Count > 1 && parents[0].Parent == null)
            parents.RemoveAt(0);

        // did we find a parent
        selected = parents.Count > 0 ? parents[0] : null;

        // update the selected tree item, and the game grid view.
        if (selected is not null)
            Tree.Select(selected);
        DatSetSelected(selected);
    }

    /// <summary>
    /// The most recent scan window; check Cancelled after it closes (e.g. when chaining scan, find fixes and fix).
    /// </summary>
    public ProgressWindow? ScanRomsWindow { get; private set; }

    public void ScanRoms(EScanLevel sd, RvFile? StartAt = null, EventHandler? onClosed = null)
    {
        FileScanning.StartAt = StartAt;
        FileScanning.EScanLevel = sd;

        ScanRomsWindow = new Views.ProgressWindow("Scanning Dirs", CheckWorkingCopies(FileScanning.ScanFiles), Finish, false);
        if (onClosed is not null)
            ScanRomsWindow.Closed += onClosed;
        Start();
        ScanRomsWindow.ShowCentered(MainWindow);
    }

    /// <summary>
    /// The most recent find fixes window; check Cancelled after it closes.
    /// </summary>
    public ProgressWindow? FindFixesWindow { get; private set; }

    public void FindFixes(bool showLog = false, EventHandler? onClosed = null)
    {
        FindFixesWindow = new ProgressWindow("Finding Fixes", CheckWorkingCopies(RomVaultCore.FindFix.FindFixes.ScanFiles), Finish, false, showLog);
        if (onClosed is not null)
            FindFixesWindow.Closed += onClosed;
        Start();
        FindFixesWindow.ShowCentered(MainWindow);
    }

    /// <summary>
    /// The most recent fix files window.
    /// </summary>
    public ProgressWindowFix? FixFilesWindow { get; private set; }

    public void FixFiles(bool closeOnExit = false, EventHandler? onClosed = null)
    {
        var result = FixResult.Failed;
        FixFilesWindow = new ProgressWindowFix(CheckWorkingCopies(worker => result = Fix.Run(worker)), Finish, closeOnExit);
        if (OperatingSystem.IsLinux() && FixFilesWindow.DataContext is ProgressWindowFixViewModel progress)
        {
            progress.AfterFix = async (updates, cancellation) =>
            {
                if (result != FixResult.Changed || !File.Exists(Workspace.ProfilePath))
                    return null;
                Nkds ??= new NkdsViewModel(Workspace.ProfilePath);
                return await Nkds.SaveAfterFixAsync(updates, cancellation);
            };
        }
        if (onClosed is not null)
            FixFilesWindow.Closed += onClosed;
        Start();
        FixFilesWindow.ShowCentered(MainWindow);
    }
}
