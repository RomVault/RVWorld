#:project ../ROMVaultAv/RomVaultAv.csproj
#:property PublishAot=false

// dotnet run --file Tests/NkdsManager.cs
using RomVaultAv.ViewModels;
using RVNkds;
using Avalonia.Threading;
using RomVaultCore;

if (!OperatingSystem.IsLinux())
    return;

// Initialize the headless dispatcher on this thread before the worker can post to it.
var dispatcher = Dispatcher.UIThread;
var progress = new ProgressWindowViewModel("Scanning Dirs", worker =>
{
    worker.Report(new bgwShowError("example", "mount disconnected"));
    worker.Cancel();
}, () => { }, false);
progress.OnWindowOpened();
for (int i = 0; i < 200 && !progress.IsDone; i++)
{
    dispatcher.RunJobs();
    Thread.Sleep(10);
}
if (!progress.Cancelled || !progress.IsDone || progress.DataGridItems.Count != 1)
    throw new Exception("Worker abort lost");

var lab = Directory.CreateTempSubdirectory("rv-nkds-ui-");
string At(string path) => Path.Combine(lab.FullName, path);
string Make(string path) => Directory.CreateDirectory(At(path)).FullName;
try
{
    string config = At("profile/nkds.json");
    string tool = At("fake nkds");
    File.Copy("Tests/NkdsFixture.sh", tool);
    File.SetUnixFileMode(tool, UnixFileMode.UserRead | UnixFileMode.UserExecute);
    Settings.rvSettings = new Settings();
    Settings.rvSettings.ResetDirMappings();
    var mapping = Settings.rvSettings.DirMappings.Single(m => m.DirKey == "RomVault");
    mapping.DirPath = Make("source");
    using var vm = new NkdsViewModel(config)
    {
        Store = Make("store") + "/",
        View = Make("mount"),
        Executable = tool,
        Scratch = Make("scratch"),
        Label = "Initial"
    };
    void Check(bool success)
    {
        if (!success || vm.Failed)
            throw new Exception(vm.Status);
    }

    File.WriteAllText(At("source/one.bin"), "one");
    Check(vm.Configuring && !vm.HasProfile);
    vm.View = vm.Store;
    await vm.ApplyFoldersCommand.ExecuteAsync(null);
    if (!vm.Failed || !vm.Configuring || File.Exists(config))
        throw new Exception("Invalid setup replaced the saved profile.");
    vm.View = At("mount");
    await vm.ApplyFoldersCommand.ExecuteAsync(null);
    Check(!vm.Configuring && vm.HasProfile && !vm.HasHistory);
    await vm.MeasureCommand.ExecuteAsync(null);
    Check(vm.SpaceSummary.Contains("staging"));
    vm.EditFoldersCommand.Execute(null);
    vm.Store = At("other");
    vm.CancelFoldersCommand.Execute(null);
    Check(!vm.Configuring && vm.Store == At("store"));
    await vm.ConnectCommand.ExecuteAsync(null);
    if (!vm.Failed || vm.Owned)
        throw new Exception("Mounted an empty datastore");
    File.WriteAllBytes(At("store/existing.nkds"), new byte[2048]);
    await vm.SaveCommand.ExecuteAsync(null);
    Check(vm.Published && vm.Selected?.Title == "Initial" && vm.Owned && vm.Store == At("store"));
    string first = vm.Selected!.FileName;
    var health = new ArchiveHealth(vm.Store, vm.View, config);
    await vm.CheckIfDue(DateTime.UtcNow);
    Check(health.LastReport() == null);
    vm.EditFoldersCommand.Execute(null);
    vm.ScheduleIndex = 2;
    Check(vm.CanReconnect && !vm.ReconnectOnStartup);
    vm.ReconnectOnStartup = true;
    await vm.ApplyFoldersCommand.ExecuteAsync(null);
    Check(Workspace.Load(config).HealthIntervalDays == 7);
    await vm.CheckIfDue(DateTime.UtcNow);
    Check(health.LastReport().Healthy && !vm.HasIssues);
    DateTime completed = health.LastReport().CompletedUtc;
    await vm.CheckIfDue(completed.AddDays(1));
    Check(health.LastReport().CompletedUtc == completed);
    vm.Destination = At("working");
    await vm.CheckoutCommand.ExecuteAsync(null);
    Check(vm.Root == At("source") && Workspace.Load(config).Root == At("source"));
    mapping.DirPath = At("working");
    await vm.RefreshCommand.ExecuteAsync(null);
    Check(vm.Root == At("working") && Workspace.Load(config).Checkout?.Manifest == first);
    Check(vm.LinkedRoot && !vm.ReclaimAfterSave);
    vm.EditFoldersCommand.Execute(null);
    vm.ReclaimAfterSave = true;
    await vm.ApplyFoldersCommand.ExecuteAsync(null);
    File.WriteAllText(At("working/two.bin"), "two");
    File.WriteAllText(At("working/duplicate.bin"), "two");
    vm.Label = "Second";
    await vm.SaveCommand.ExecuteAsync(null);
    Check(vm.Revisions.Count == 2 && vm.Selected?.Title == "Second" && vm.Published);
    Check(vm.BaseRevision.Contains("Second"));
    Check(vm.Status.Contains("Relinked 2") && new FileInfo(At("working/two.bin")).LinkTarget != null &&
        File.ReadAllText(At("working/two.bin")) == "two");
    await vm.CompareCommand.ExecuteAsync(null);
    Check(vm.Changes[0].Contains("Initial") && vm.Changes.Contains("Added · duplicate.bin") &&
        vm.Changes.Contains("Added · two.bin") && !vm.Changes.Any(line => line.Contains("one.bin")));
    Check(vm.HealthSummary.Contains("Snapshot list changed"));
    await vm.InspectCommand.ExecuteAsync(null);
    Check(vm.Paths.SequenceEqual(new string[] { "duplicate.bin", "one.bin", "two.bin" }));
    Check(vm.Summary == "3 files · 9 B logical · 6 B unique" && vm.StoreSize == "Store · 2 KiB");
    string shared = File.ResolveLinkTarget(At("working/one.bin"), false)!.FullName;
    File.WriteAllText(shared, "bad");
    await vm.CheckIfDue(completed.AddDays(8));
    if (!vm.Failed || vm.Issues.Length != 2 || !vm.HasIssues)
        throw new Exception("Scheduled check missed damage to a shared object.");
    File.WriteAllText(shared, "one");
    await vm.StartFreshCommand.ExecuteAsync(null);
    Check(!vm.HasIssues && vm.HealthSummary.Contains("No issues"));
    var background = vm.CheckIfDue(DateTime.UtcNow.AddDays(30));
    await vm.PauseScheduledCheck();
    if (vm.Busy || !background.IsCompleted || !health.LastReport().Healthy ||
        (vm.Failed && !vm.Status.Contains("paused")))
        throw new Exception("A background check failed to drain cleanly on exit.");
    await vm.CheckHealthCommand.ExecuteAsync(null);
    Check(!vm.HasIssues);
    vm.Destination = At("output");
    vm.PartialRestore = true;
    Check(!vm.CanRestore);
    await vm.RestoreCommand.ExecuteAsync(null);
    if (!vm.Failed || Directory.Exists(At("output")))
        throw new Exception("A missing partial restore path restored the whole tree.");
    vm.Entry = "two.bin";
    await vm.RestoreCommand.ExecuteAsync(null);
    Check(File.ReadAllText(At("output/two.bin")) == "two" && !File.Exists(At("output/one.bin")));
    vm.Selected = vm.Revisions.Single(r => r.FileName == first);
    // Deliver the phase notification synchronously so even this tiny fixture
    // can exercise cancellation during verification before it completes.
    bool backgroundSeen = false;
    void OnVerifying(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(vm.CanBackground) && vm.CanBackground)
        {
            backgroundSeen = vm.Busy;
            vm.CancelCommand.Execute(null);
        }
    }
    vm.PropertyChanged += OnVerifying;
    var before = SynchronizationContext.Current;
    SynchronizationContext.SetSynchronizationContext(new InlineContext());
    var verification = vm.VerifyCommand.ExecuteAsync(null);
    SynchronizationContext.SetSynchronizationContext(before);
    await verification;
    vm.PropertyChanged -= OnVerifying;
    if (!backgroundSeen || vm.Busy || vm.CanBackground || !vm.Failed || !vm.Status.Contains("Cancelled"))
        throw new Exception("Verification could not be backgrounded and cancelled.");
    await vm.VerifyCommand.ExecuteAsync(null);
    Check(Workspace.Load(config).Active != first);
    await vm.DisconnectCommand.ExecuteAsync(null);
    Check(!vm.Owned);
    using var reloaded = new NkdsViewModel(config);
    await reloaded.CheckIfDue(DateTime.UtcNow.AddDays(9));
    if (reloaded.Owned || !reloaded.Failed || reloaded.ScheduleIndex != 2)
        throw new Exception("Scheduled check started an offline mount or lost its interval.");
    await reloaded.RefreshCommand.ExecuteAsync(null);
    Check(reloaded.Selected?.Title == "Second" && !Workspace.Load(config).Checkout.Available());
    mapping.DirPath = At("source");
    await reloaded.ReconnectAsync();
    Check(!reloaded.Owned);
    mapping.DirPath = At("working");
    Make("mount/Directories");
    await reloaded.ReconnectAsync();
    Check(reloaded.Failed && !reloaded.Owned && Directory.Exists(At("mount/Directories")));
    Directory.Move(At("mount/Directories"), At("wrong mount"));
    await reloaded.ReconnectAsync();
    Check(reloaded.Owned && !reloaded.Failed && Workspace.Load(config).Checkout.Available());

    // A changed mapping wins over the previous session's saved working path.
    mapping.DirPath = Make("new root");
    File.WriteAllText(At("new root/only.bin"), "fresh");
    await reloaded.SaveCommand.ExecuteAsync(null);
    var current = Workspace.Load(config);
    if (reloaded.Failed || current.ReclaimAfterSave || current.Root != mapping.DirPath ||
        Snapshot.Read(current.Manifest(current.Active)).Entries.Single().Path != "only.bin")
        throw new Exception("Saved the stale ROM root.");

    // Reuse the same path without covering, moving or replacing any original data.
    reloaded.Destination = mapping.DirPath;
    await reloaded.CheckoutCommand.ExecuteAsync(null);
    if (!reloaded.Failed || new FileInfo(At("new root/only.bin")).LinkTarget != null)
        throw new Exception("Covered an occupied ROM root.");
    Directory.Move(mapping.DirPath, At("kept source"));
    reloaded.Selected = reloaded.Revisions.Single(r => r.FileName == first);
    reloaded.Destination = mapping.DirPath;
    await reloaded.CheckoutCommand.ExecuteAsync(null);
    if (reloaded.Failed || Workspace.Load(config).Checkout?.Manifest != first ||
        File.ReadAllText(At("new root/one.bin")) != "one" || File.ReadAllText(At("kept source/only.bin")) != "fresh")
        throw new Exception("Failed to recreate the mapped root.");

    // Saving to an externally mounted store must leave the external session alone.
    string externalProfile = At("profile/external.json");
    mapping.DirPath = At("source");
    using var external = new NkdsViewModel(externalProfile)
    {
        Store = Make("external/store"),
        View = Make("external/view"),
        Executable = tool
    };
    Make("external/view/Directories");
    await external.SaveCommand.ExecuteAsync(null);
    if (external.Failed || external.Owned || external.Selected?.Pending != true || Workspace.Load(externalProfile).Active != null)
        throw new Exception("External mount was changed or the revision was published early.");
    await external.VerifyCommand.ExecuteAsync(null);
    if (!external.Failed || !external.Status.Contains("Verify") || external.Published)
        throw new Exception("A stale mount was accepted.");
    Directory.Move(At("external/view/Directories"), At("stale"));
    using var retry = new NkdsViewModel(externalProfile);
    await retry.RefreshCommand.ExecuteAsync(null);
    await retry.VerifyCommand.ExecuteAsync(null);
    if (!retry.Published || retry.Failed || retry.Revisions.Count != 1 ||
        Workspace.Load(externalProfile).Active != retry.Selected?.FileName)
        throw new Exception("Verify did not resume the pending save.");
    Console.WriteLine("NKDS manager checks passed.");
}
finally
{
    lab.Delete(true);
}

sealed class InlineContext : SynchronizationContext
{
    public override void Post(SendOrPostCallback d, object? state) => d(state);
}
