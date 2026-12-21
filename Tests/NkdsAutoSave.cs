#:project ../ROMVaultAv/RomVaultAv.csproj
#:property PublishAot=false

using Avalonia.Threading;
using RomVaultAv.ViewModels;
using RomVaultCore;
using RVNkds;

if (!OperatingSystem.IsLinux())
    return;

var dispatcher = Dispatcher.UIThread;
void Pump(Func<bool> done)
{
    for (int i = 0; i < 1000 && !done(); i++)
    {
        dispatcher.RunJobs();
        Thread.Sleep(5);
    }
    if (!done())
        throw new Exception("Timed out waiting for the repair window.");
}

// The fix window must not close while the save is running. Stopping a save
// leaves the completed repairs intact and keeps the result visible.
bool closed = false;
var window = new ProgressWindowFixViewModel(_ => { }, () => closed = true, true);
window.AfterFix = async (updates, token) =>
{
    updates.Report("Checking files");
    await Task.Delay(Timeout.Infinite, token);
    return null;
};
window.OnWindowOpened();
Pump(() => window.Saving);
window.CancelCommand.Execute(null);
Pump(() => window.IsDone);
if (closed || window.Saving || !window.Line1.Contains("Repairs remain"))
    throw new Exception("The repair window lost the interrupted save.");

var lab = Directory.CreateTempSubdirectory("rv-after-fix-");
string At(string path) => Path.Join(lab.FullName, path);
string Make(string path) => Directory.CreateDirectory(At(path)).FullName;
try
{
    string config = At("profile/Nkds.json");
    string tool = At("nkds");
    File.Copy("Tests/NkdsFixture.sh", tool);
    File.SetUnixFileMode(tool, UnixFileMode.UserRead | UnixFileMode.UserExecute);
    Settings.rvSettings = new Settings();
    Settings.rvSettings.ResetDirMappings();
    var root = Settings.rvSettings.DirMappings.Single(m => m.DirKey == "RomVault");
    root.DirPath = Make("source");
    File.WriteAllText(At("source/rom.bin"), "original");
    using var vm = new NkdsViewModel(config)
    {
        Store = Make("store"), View = Make("view"), Executable = tool, Scratch = Make("scratch")
    };
    var progress = new Progress<string>();
    Task<string?> Save() => vm.SaveAfterFixAsync(progress, CancellationToken.None);
    async Task ExpectFailure(string reason)
    {
        try { await Save(); throw new Exception("Unexpected automatic snapshot."); }
        catch (IOException ex) when (ex.Message.Contains(reason)) { }
    }

    await vm.ApplyFoldersCommand.ExecuteAsync(null);
    if (await Save() != null || Workspace.Load(config).AutoSaveAfterFix)
        throw new Exception("Automatic saves were enabled without consent.");
    vm.EditFoldersCommand.Execute(null);
    vm.AutoSaveAfterFix = true;
    await vm.ApplyFoldersCommand.ExecuteAsync(null);
    await ExpectFailure("Save and verify");
    await vm.SaveCommand.ExecuteAsync(null);
    string first = Workspace.Load(config).Active;
    if (first == null || !(await Save())!.Contains("unchanged") || Revision.List(vm.Store).Count != 1)
        throw new Exception("Unchanged ROM tree created another snapshot.");

    File.Move(At("source/rom.bin"), At("source/renamed.bin"));
    if (!(await Save())!.Contains("verified"))
        throw new Exception("Missed rename with no new bytes.");
    var second = Workspace.Load(config);
    if (second.Active == first || second.Pending != null || !second.AutoSaveAfterFix ||
        Snapshot.Read(second.Manifest(second.Active)).Entries.Single().Path != "renamed.bin")
        throw new Exception("Lost the new revision or the automatic save setting.");

    root.DirPath = Make("unrelated");
    await ExpectFailure("ROM root changed");
    root.DirPath = At("source");
    await vm.DisconnectCommand.ExecuteAsync(null);
    // Simulate a stale external view. It must stay mounted and the previous
    // verified revision must remain active until the user can refresh the view.
    Directory.Move(Directory.GetDirectories(lab.FullName, "closed-*")
        .Single(d => File.Exists(Path.Join(d, Snapshot.Read(second.Manifest(second.Active)).Id,
            Path.ChangeExtension(second.Active, ".pending")))), At("view/Directories"));
    File.WriteAllText(At("source/extra.bin"), "extra");
    await ExpectFailure("pending");
    var pending = Workspace.Load(config);
    if (pending.Active != second.Active || pending.Pending == null || !MountSession.Available(vm.View))
        throw new Exception("Published against an outdated external view.");
    await ExpectFailure("Verify pending");
    if (Revision.List(vm.Store).Count != 3 || Workspace.Load(config).Pending != pending.Pending)
        throw new Exception("Overwrote an interrupted save.");

    Directory.Move(At("view/Directories"), At("kept"));
    await vm.RefreshCommand.ExecuteAsync(null);
    await vm.VerifyCommand.ExecuteAsync(null);
    if (vm.Failed || Workspace.Load(config).Active != Path.ChangeExtension(pending.Pending, ".json"))
        throw new Exception(vm.Status);
    root.DirPath = At("unrelated");
    await vm.RefreshCommand.ExecuteAsync(null);
    if (Workspace.Load(config).AutoSaveAfterFix)
        throw new Exception("Automatic saves followed an unrelated mapping.");
    Console.WriteLine("NKDS automatic save checks passed.");
}
finally { lab.Delete(true); }
