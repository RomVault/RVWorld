#:project ../Libraries/RVNkds/RVNkds.csproj
#:property PublishAot=false

using RVNkds;

if (!OperatingSystem.IsLinux())
    return;

var lab = Directory.CreateTempSubdirectory("rv-relink-");
string At(string path) => Path.Join(lab.FullName, path);
string Make(string path) => Directory.CreateDirectory(At(path)).FullName;
try
{
    bool live = args is ["--live"];
    var tool = live ? "nkds" : At("nkds");
    if (!live)
    {
        File.Copy("Tests/NkdsFixture.sh", tool);
        File.SetUnixFileMode(tool, UnixFileMode.UserRead | UnixFileMode.UserExecute);
    }
    using var mount = new MountSession();
    var job = new NkdsJob { Executable = tool, Report = _ => { } };
    var work = new Workspace(Make("store"), Make("view"), Make("source"), tool, Make("scratch"));
    File.WriteAllText(At("source/original"), "original");
    try { work.WithReclamation(true); throw new Exception("Opted in an ordinary ROM root."); }
    catch (IOException) { }
    work = work.SaveRevision(mount, job, "base", _ => { });
    if (new FileInfo(At("source/original")).LinkTarget != null)
        throw new Exception("Relinked an ordinary ROM root.");
    work = work.Restore(work.Active, At("working"), null, true, mount, job).WithReclamation(true)
        with { AutoSaveAfterFix = true };
    Directory.Move(work.Root, At("original checkout"));
    Make("working");
    File.WriteAllText(At("working/unrelated"), "keep");
    try { work.SaveRevision(mount, job, "wrong folder", _ => { }); throw new Exception("Used a replaced root."); }
    catch (IOException ex) when (ex.Message.Contains("root changed")) { }
    if (new FileInfo(At("working/unrelated")).LinkTarget != null || Revision.List(work.Store).Count != 1)
        throw new Exception("Changed an unrelated folder or published its contents.");
    Directory.Move(work.Root, At("other folder"));
    Directory.Move(At("original checkout"), work.Root);
    string folder = Make("working/set");
    string path = At("working/set/fixed.bin");
    File.WriteAllText(path, "fixed");
    var time = Directory.GetLastWriteTimeUtc(folder);
    work.SaveAfterFix(work.Root, mount, saved => work = saved, _ => { }, default);
    if (new FileInfo(path).LinkTarget == null || File.ReadAllText(path) != "fixed" ||
        Directory.GetLastWriteTimeUtc(folder) != time)
        throw new Exception("Reclaim lost file data or changed the set timestamp.");
    if (!work.SaveAfterFix(work.Root, mount, _ => { }, _ => { }, default).Contains("unchanged"))
        throw new Exception("Relinking created a spurious revision.");
    work.Restore(work.Active, At("restored"), null, false, mount, job);
    if (File.ReadAllText(At("restored/set/fixed.bin")) != "fixed" ||
        File.ReadAllText(At("restored/original")) != "original")
        throw new Exception("Cross-revision recovery failed after relinking.");

    File.Delete(path);
    File.WriteAllText(path, "local");
    void SaveAndInterrupt(Action afterPublish)
    {
        work.SaveRevision(mount, job, "changed", saved =>
        {
            work = saved;
            if (saved.Pending == null)
                afterPublish();
        });
    }
    SaveAndInterrupt(() =>
    {
        var stamp = File.GetLastWriteTimeUtc(path);
        File.WriteAllText(path, "later");
        File.SetLastWriteTimeUtc(path, stamp);
    });
    if (new FileInfo(path).LinkTarget != null || File.ReadAllText(path) != "later")
        throw new Exception("Replaced a same-size edit with the old bytes.");
    if (live)
    {
        Console.WriteLine("NKDS live reclamation and restore checks passed.");
        return;
    }
    // The following tests need a writable stand-in for the read-only view.
    try
    {
        SaveAndInterrupt(() =>
        {
            var snapshot = Snapshot.Read(work.Manifest(work.Active));
            File.WriteAllText(snapshot.Entries.Single(e => e.Path == "set/fixed.bin").Blob(work.View), "wrong");
        });
        throw new Exception("Accepted a corrupt object.");
    }
    catch (IOException ex) when (ex.Message.Contains("Relinking stopped")) { }
    if (new FileInfo(path).LinkTarget != null || File.ReadAllText(path) != "later")
        throw new Exception("Corruption lost the local file.");
    try
    {
        SaveAndInterrupt(() =>
        {
            Directory.Move(folder, At("outside"));
            Directory.CreateSymbolicLink(folder, At("outside"));
        });
        throw new Exception("Followed a linked parent.");
    }
    catch (IOException ex) when (ex.Message.Contains("Relinking stopped")) { }
    if (new FileInfo(At("outside/fixed.bin")).LinkTarget != null || File.ReadAllText(path) != "later")
        throw new Exception("Changed files outside the working copy.");
    Console.WriteLine("NKDS reclamation checks passed.");
}
finally { lab.Delete(true); }
