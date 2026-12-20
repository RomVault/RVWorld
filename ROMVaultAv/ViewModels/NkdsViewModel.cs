using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RVNkds;
using RomVaultCore.RvDB;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace RomVaultAv.ViewModels;

public partial class NkdsViewModel : ViewModelBase, IDisposable
{
    private readonly string _profile;
    private readonly MountSession _session = new();
    private Workspace _saved;
    private CancellationTokenSource? _running;
    private Task _operation = Task.CompletedTask;

    [ObservableProperty] public partial string Store { get; set; }
    [ObservableProperty] public partial string View { get; set; }
    public string MountTitle => OperatingSystem.IsWindows() ? "2. Local mount drive" : "2. Local mount folder";
    public string MountHint => OperatingSystem.IsWindows()
        ? @"Enter an unused drive such as N:\ for NKDS, or browse to an existing read-only view. Keep this path stable."
        : "Choose a separate, empty folder on this computer. RV uses it to read the archive. Keep this path stable.";
    public string MountPlaceholder => OperatingSystem.IsWindows() ? @"N:\" : "Empty local folder or existing read-only NKDS mount";
    public string CheckoutHint => OperatingSystem.IsWindows()
        ? "Use a local folder with symbolic link permission. Choose Restore files for an independent copy without links."
        : "Create a linked copy of the entire snapshot. The copy needs the mount to read unchanged files.";
    // Use the same physical path as the scanner, even after the mapping changes.
    public string Root => Path.TrimEndingDirectorySeparator(Path.GetFullPath(RvFile.GetPhysicalPath("RomVault")));
    [ObservableProperty] public partial string Executable { get; set; }
    [ObservableProperty] public partial string Scratch { get; set; }
    [ObservableProperty] public partial string Label { get; set; } = "";
    [ObservableProperty] public partial bool AutoSaveAfterFix { get; set; }
    [ObservableProperty] public partial bool ReclaimAfterSave { get; set; }
    [ObservableProperty] public partial bool ReconnectOnStartup { get; set; }
    public bool CanReconnect => Owned || _saved.ReconnectOnStartup;
    public bool LinkedRoot => OperatingSystem.IsLinux() && _saved.Checkout != null && NkdsPaths.Same(_saved.Root, Root);
    [ObservableProperty, NotifyPropertyChangedFor(nameof(CanRestore), nameof(HasDestination))]
    public partial string Destination { get; set; } = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(CanRestore))]
    public partial string Entry { get; set; } = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(CanRestore))]
    public partial bool PartialRestore { get; set; }
    [ObservableProperty] public partial bool Busy { get; set; }
    [ObservableProperty] public partial bool CanBackground { get; set; }
    internal bool BlocksChanges => Busy && _scheduled.IsCompleted;
    [ObservableProperty] public partial bool Configuring { get; set; }
    [ObservableProperty] public partial bool Failed { get; set; }
    [ObservableProperty] public partial bool Owned { get; set; }
    [ObservableProperty] public partial string Connection { get; set; } = "Not connected";
    [ObservableProperty] public partial string Status { get; set; } = "Choose your folders to get started. You can change them later.";
    [ObservableProperty] public partial string BaseRevision { get; set; } = "";
    [ObservableProperty] public partial string StoreSize { get; set; } = "";
    [ObservableProperty] public partial IReadOnlyList<Revision> Revisions { get; set; } = [];
    [ObservableProperty] public partial Revision? Selected { get; set; }
    [ObservableProperty] public partial string Summary { get; set; } = "";
    [ObservableProperty] public partial string[] Paths { get; set; } = [];
    [ObservableProperty] public partial string[] Changes { get; set; } = [];

    public bool HasSelection => Selected != null;
    public bool Published => Selected is { Pending: false };
    public bool Pending => Selected is { Pending: true };
    public bool HasProfile => !string.IsNullOrEmpty(_saved.Store);
    public bool HasHistory => Revisions.Count != 0;
    public bool HasDestination => !string.IsNullOrEmpty(Destination) && Path.IsPathFullyQualified(Destination);
    public bool CanRestore => HasDestination && (!PartialRestore || !string.IsNullOrEmpty(Entry));
    private bool _ready;

    public NkdsViewModel(string profile)
    {
        _profile = profile;
        _saved = Workspace.Load(profile) ?? new Workspace("", "", Root, "nkds", null);
        Configuring = !HasProfile;
        LoadFolders();
        if (HasProfile)
            Status = "Open NKDS snapshots to manage this ROM root.";
    }

    private void LoadFolders()
    {
        Store = _saved.Store;
        View = _saved.View;
        Executable = _saved.Executable;
        Scratch = _saved.Scratch ?? "";
        ScheduleIndex = Array.IndexOf(Intervals, _saved.HealthIntervalDays);
        AutoSaveAfterFix = _saved.AutoSaveAfterFix;
        ReclaimAfterSave = _saved.ReclaimAfterSave && LinkedRoot;
        ReconnectOnStartup = _saved.ReconnectOnStartup;
        OnPropertyChanged(nameof(LinkedRoot));
    }

    [RelayCommand]
    private void EditFolders()
    {
        OnPropertyChanged(nameof(CanReconnect));
        Configuring = true;
        Failed = false;
        Status = Owned ? "Disconnect before changing the datastore or mount folder." : "Keep the datastore and mount outside your ROM root.";
    }

    [RelayCommand]
    public void CancelFolders()
    {
        LoadFolders();
        Configuring = !HasProfile;
        Failed = false;
        Status = HasProfile ? RefreshStatus() : "Choose your folders to get started. You can change them later.";
    }

    private void UpdateSource()
    {
        var active = Revisions.FirstOrDefault(r => r.FileName == _saved.Active);
        BaseRevision = _saved.Active == null ? "First snapshot of this folder"
            : $"Based on {active?.Title ?? _saved.Active[..12]}";
        OnPropertyChanged(nameof(HasProfile));
        OnPropertyChanged(nameof(Root));
        OnPropertyChanged(nameof(HasHistory));
    }

    partial void OnSelectedChanged(Revision? value)
    {
        Destination = "";
        PartialRestore = false;
        Entry = "";
        Summary = "";
        Paths = [];
        Changes = [];
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(Published));
        OnPropertyChanged(nameof(Pending));
        OnPropertyChanged(nameof(RevisionGrowth));
    }

    partial void OnEntryChanged(string value)
    {
        if (!string.IsNullOrEmpty(value))
            PartialRestore = true;
    }

    partial void OnPartialRestoreChanged(bool value)
    {
        if (!value)
            Entry = "";
    }

    [RelayCommand] private Task ApplyFolders() => Run(ActionKind.ApplyFolders);
    [RelayCommand] private Task Refresh() => Run(ActionKind.Refresh);
    [RelayCommand] private Task Connect() => Run(ActionKind.Connect);
    [RelayCommand] private Task Disconnect() => Run(ActionKind.Disconnect);
    [RelayCommand] private Task Save() => Run(ActionKind.Save);
    [RelayCommand] private Task Verify() => Run(ActionKind.Verify);
    [RelayCommand] private Task Inspect() => Run(ActionKind.Inspect);
    [RelayCommand] private Task Compare() => Run(ActionKind.Compare);
    [RelayCommand] private Task Restore() => Run(ActionKind.Restore);
    [RelayCommand] private Task Checkout() => Run(ActionKind.Checkout);

    public Task ReconnectAsync()
    {
        if (!_saved.ReconnectOnStartup || _saved.Active == null || !NkdsPaths.Same(_saved.Root, Root))
            return Task.CompletedTask;
        return Run(ActionKind.Connect);
    }

    public async Task<string?> SaveAfterFixAsync(IProgress<string> progress, CancellationToken cancellation)
    {
        var state = Workspace.Load(_profile);
        if (state?.AutoSaveAfterFix != true)
            return null;

        await PauseScheduledCheck();
        if (Busy || (_session.Owned && (!NkdsPaths.Same(_saved.Store, state.Store) || !NkdsPaths.Same(_saved.View, state.View))))
            throw new IOException("Check the active mount in NKDS Snapshots before saving.");

        string root = Root;
        Busy = true;
        Status = "Saving changes after Fix ROMs…";
        IProgress<string> updates = new Progress<string>(message =>
        {
            if (Busy && _running == null)
                Status = message;
        });
        try
        {
            var result = await Task.Run(() => state.SaveAfterFix(root, _session, saved =>
            {
                saved.Write(_profile);
                state = saved;
            }, message =>
            {
                progress.Report(message);
                updates.Report(message);
            }, cancellation, DatVersions.Loaded));
            Failed = false;
            Status = result ?? "";
            return result;
        }
        catch (Exception ex)
        {
            Failed = true;
            Status = ex.Message;
            throw;
        }
        finally
        {
            // Verification may have been interrupted after the pending name was persisted.
            _saved = state;
            Selected = null;
            LoadFolders();
            Busy = false;
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        _running?.Cancel();
        Status = "Stopping after the current I/O operation or NKDS batch finishes…";
    }

    private enum ActionKind
    {
        ApplyFolders, Refresh, Connect, Disconnect, Save, Verify, Inspect, Restore, Checkout,
        Health, FreshHealth, Scheduled, Measure, Compare
    }

    private static string Size(long bytes)
    {
        string[] units = ["B", "KiB", "MiB", "GiB", "TiB", "PiB", "EiB"];
        int i = 0;
        double value = bytes;
        while (value >= 1024 && i < units.Length - 1)
        {
            value /= 1024;
            i++;
        }
        return $"{value:0.##} {units[i]}";
    }

    public Task StopBackgroundWork()
    {
        if (_running != null)
            Cancel();
        return _operation;
    }

    private Task Run(ActionKind action)
    {
        if (Busy)
            return Task.CompletedTask;
        return _operation = Execute(action);
    }

    private async Task Execute(ActionKind action)
    {
        using var cancel = new CancellationTokenSource();
        _running = cancel;
        Busy = true;
        Failed = false;
        Status = "Checking folders…";
        string? selected = Selected?.FileName;
        string store = Store;
        bool reclaim = LinkedRoot && ReclaimAfterSave;
        string label = Label.Trim();
        string entry = Entry;
        bool partial = PartialRestore;
        string destination = Destination;
        var state = _saved;
        string? summary = null;
        string[] paths = [];
        string[]? changes = null;
        string? result = null;
        string? failure = null;
        bool available = false;
        long storeBytes = 0;
        StorageReport? storage = null;
        long? scratchBytes = null;
        HealthReport? report = null;
        bool checking = action is ActionKind.Health or ActionKind.FreshHealth or ActionKind.Scheduled;
        IProgress<bool> verifying = new Progress<bool>(_ =>
        {
            if (_running == cancel && !cancel.IsCancellationRequested)
                CanBackground = true;
        });
        IReadOnlyList<Revision> history = [];
        IProgress<string> progress = new Progress<string>(message =>
        {
            if (_running == cancel && !cancel.IsCancellationRequested)
                Status = message;
        });

        void Remember(Workspace changed)
        {
            changed.Write(_profile);
            state = changed;
        }

        try
        {
            var next = action is ActionKind.Disconnect or ActionKind.Scheduled
                ? state : state.Configure(store, View, Root, Executable, Scratch);
            if (action == ActionKind.ApplyFolders)
                next = next with
                {
                    HealthIntervalDays = Intervals[Math.Max(0, ScheduleIndex)],
                    ReconnectOnStartup = ReconnectOnStartup && (next.ReconnectOnStartup ||
                        (Owned && NkdsPaths.Same(state.Store, next.Store) && NkdsPaths.Same(state.View, next.View) && state.Executable == next.Executable)),
                    AutoSaveAfterFix = AutoSaveAfterFix
                };
            if (action != ActionKind.Disconnect)
                store = next.Store;
            var job = new NkdsJob
            {
                Executable = next.Executable,
                ScratchDirectory = next.Scratch,
                Cancellation = cancel.Token,
                VerificationStarted = () => verifying.Report(true),
                Report = progress.Report, DatVersions = DatVersions.Loaded
            };
            await Task.Run(() =>
            {
                if (action == ActionKind.Disconnect)
                {
                    _session.Disconnect();
                    result = "Disconnected the RV mount. Reconnect before using linked files.";
                    return;
                }
                if (_session.Owned && (!NkdsPaths.Same(state.Store, next.Store) || !NkdsPaths.Same(state.View, next.View)))
                    throw new IOException("Disconnect the current mount before switching stores or mount folders.");
                if (!Directory.Exists(next.Store))
                    throw new IOException("The datastore is unavailable. Check the share and selected folder.");
                if (action == ActionKind.ApplyFolders)
                {
                    if (next.Scratch != null && !Directory.Exists(next.Scratch))
                        throw new IOException("Choose an existing temporary folder or leave it blank.");
                    next.CheckMountFolder();
                    next = next.WithReclamation(reclaim);
                    if (!NkdsPaths.Same(next.Store, state.Store) || !NkdsPaths.Same(next.Root, state.Root))
                        selected = null;
                }
                if (next != state)
                    Remember(next);

                switch (action)
                {
                    case ActionKind.Health:
                    case ActionKind.FreshHealth:
                    case ActionKind.Scheduled:
                        if (action != ActionKind.Scheduled)
                            _session.Connect(state.Store, state.View, job);
                        job.VerificationStarted();
                        report = new ArchiveHealth(state.Store, state.View, _profile)
                            .Check(job, action == ActionKind.FreshHealth);
                        if (!report.Healthy)
                            failure = "Archive issues found. Open Archive health to see the affected snapshots and sets.";
                        else
                            result = $"Checked {report.Objects:N0} distinct objects. No issues found.";
                        break;
                    case ActionKind.Measure:
                        storage = StorageReport.Measure(state.Store, job);
                        if (Directory.Exists(state.Root))
                            scratchBytes = Pack.EstimateScratch(state.Root, job);
                        result = "Space measured. Select a saved snapshot to see how much it added.";
                        break;
                    case ActionKind.Connect:
                        bool alreadyOwned = _session.Owned;
                        _session.Connect(state.Store, state.View, job);
                        try
                        {
                            state.CheckReclaimRoot();
                            if (state.Active != null)
                                Snapshot.ReadPublished(state.Manifest(state.Active), state.View);
                            if (state.Checkout?.Available() == false)
                                throw new IOException("The working copy or its revision is missing. Check the folders and remount the correct datastore.");
                        }
                        catch
                        {
                            if (!alreadyOwned && _session.Owned)
                                _session.Disconnect();
                            throw;
                        }
                        result = "Connected to the read-only folder view.";
                        break;
                    case ActionKind.Save:
                        state.SaveRevision(_session, job, label.Length == 0 ? $"Snapshot {DateTime.Now:yyyy-MM-dd HH:mm}" : label,
                            saved =>
                        {
                            Remember(saved);
                            selected = saved.Pending ?? saved.Active;
                        });
                        result = state.Pending != null
                            ? "Saved as pending. Remount the external view, then choose Verify to publish."
                            : $"Snapshot {state.Active[..12]} saved and verified.{job.ReclaimResult}";
                        break;
                    case ActionKind.Verify:
                        if (selected == null)
                            throw new IOException("Select a revision to verify.");
                        job.Report("Checking the mounted manifest and file hashes…");
                        state.VerifyAndRemember(selected, _session, job, Remember);
                        selected = Path.ChangeExtension(selected, ".json");
                        result = $"Snapshot {selected[..12]} verified. All files passed their SHA-256 checks.{job.ReclaimResult}";
                        break;
                    case ActionKind.Compare:
                        changes = RevisionChanges.History(state, Snapshot.Read(state.Manifest(selected)), cancel.Token);
                        result = "Compared saved manifests. Renames appear as a removal and an addition.";
                        break;
                    case ActionKind.Inspect:
                        var snapshot = Snapshot.Read(state.Manifest(selected));
                        paths = snapshot.Entries.Where(e => !e.Path.Contains('/')).Select(e => e.Path).Order().ToArray();
                        long logical = snapshot.Entries.Sum(e => e.Size);
                        long unique = snapshot.Entries.DistinctBy(e => e.Sha256).Sum(e => e.Size);
                        summary = $"{snapshot.Entries.Count(e => !e.IsDirectory()):N0} files · {Size(logical)} logical · {Size(unique)} unique";
                        result = "Manifest checked. Choose a set or type an exact relative path to restore part of it.";
                        break;
                    case ActionKind.Restore:
                    case ActionKind.Checkout:
                        bool checkout = action == ActionKind.Checkout;
                        if (!checkout && partial && string.IsNullOrEmpty(entry))
                            throw new IOException("Choose a set or type the path of a file to restore.");
                        var restored = state.Restore(selected, destination, entry, checkout, _session, job);
                        if (checkout)
                            Remember(NkdsPaths.Same(restored.Root, state.Root) ? restored : state with { Copies = restored.Copies });
                        result = checkout ? $"Created a linked working copy at {destination}."
                            : $"Restored and verified files in {destination}";
                        break;
                }
            });
        }
        catch (OperationCanceledException)
        {
            if (checking)
                _retryAfter = DateTime.UtcNow.AddDays(state.HealthIntervalDays);
            failure = checking ? "Health check paused. Choose Check or resume to continue."
                : "Cancelled. Any unpublished revision stays pending. Partial output is kept separate.";
        }
        catch (Exception ex)
        {
            failure = state.Pending != null && selected == state.Pending && action is ActionKind.Save or ActionKind.Verify
                ? $"Revision {selected[..12]} is pending. Reconnect and choose Verify to retry. {ex.Message}"
                : ex.Message;
        }

        try
        {
            bool storeChanged = !NkdsPaths.Same(_saved.Store, state.Store);
            _saved = state;
            if (storeChanged || action is ActionKind.Save or ActionKind.Verify or ActionKind.Refresh or ActionKind.Measure)
                ShowStorage(storage, scratchBytes);
            if (storeChanged)
                ShowHealth(null);
            if (action == ActionKind.ApplyFolders && failure != null)
                return;
            if (NkdsPaths.Same(state.Store, store) && action != ActionKind.Disconnect && failure == null)
            {
                LoadFolders();
                Configuring = false;
            }
            await Task.Run(() =>
            {
                available = MountSession.Available(state.View);
                _ready = state.Checkout?.Available() == true;
                if (NkdsPaths.Same(state.Store, store) && !string.IsNullOrEmpty(store))
                {
                    history = Revision.List(state.Store, out storeBytes);
                    report ??= new ArchiveHealth(state.Store, state.View, _profile).LastReport();
                }
            });
            StoreSize = storeBytes > 0 ? $"Store · {Size(storeBytes)}" : "";
            // Replacing an unchanged list clears the ListBox selection and the user's restore choices.
            if (!Revisions.SequenceEqual(history))
                Revisions = history;
            ShowHealth(report);
            Selected = history.FirstOrDefault(r => r.FileName == selected) ??
                       history.FirstOrDefault(r => r.FileName == state.Pending) ??
                       history.FirstOrDefault(r => r.FileName == state.Active) ?? history.FirstOrDefault();
            if (summary != null)
            {
                Summary = summary;
                Paths = paths;
            }
            if (changes != null && Selected?.FileName == selected)
                Changes = changes;
            if (action == ActionKind.Save && failure == null)
                Label = "";
            if (action is ActionKind.Checkout or ActionKind.Restore && failure == null)
                Destination = "";
            UpdateSource();
        }
        catch (Exception ex)
        {
            failure ??= ex.Message;
        }
        finally
        {
            Owned = _session.Owned;
            Connection = available ? Owned ? "Connected by RV" : "External mount" : "Not connected";
            Failed = failure != null;
            Status = failure ?? result ?? RefreshStatus();
            _running = null;
            CanBackground = false;
            Busy = false;
        }
    }

    private string RefreshStatus()
    {
        if (Selected?.Pending == true)
            return "This snapshot needs verification. Reconnect the datastore and choose Verify.";
        if (_saved.Checkout != null && !_ready)
            return "This working copy needs its read-only mount. Choose Connect before scanning or fixing ROMs.";
        return Revisions.Count switch
        {
            0 => "No snapshots yet. Save your ROM root to start the archive.",
            1 => "One snapshot found. Choose Contents to inspect its files.",
            _ => $"Found {Revisions.Count} snapshots. Select one to inspect, verify or restore."
        };
    }

    public void Dispose() => _session.Dispose();
}
