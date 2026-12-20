using RVNkds;

// Stand in for NKit's adddir process on every OS, including paths with spaces.
// Expose imported objects through an already connected test view.
const string testView = "RV_NKDS_TEST_VIEW";
if (args is ["adddir", "--datastore", var set, var batch] && Environment.GetEnvironmentVariable(testView) is string mount)
{
    string image = Directory.CreateDirectory(Path.Combine(mount, "Directories", Path.GetFileName(batch))).FullName;
    foreach (string file in Directory.GetFiles(batch))
        File.Copy(file, Path.Combine(image, Path.GetFileName(file)));
    using var index = File.Open(set, FileMode.Append);
    index.WriteByte(1);
    return;
}

var lab = Directory.CreateTempSubdirectory("rv portable ");
string At(string path) => Path.GetFullPath(path, lab.FullName);
string Make(string path) => Directory.CreateDirectory(At(path)).FullName;
void Refuse(Action action)
{
    try { action(); }
    catch (IOException) { return; }
    catch (InvalidDataException) { return; }
    throw new Exception("Unsafe path accepted.");
}

try
{
    string view = Make("view"), root = Make("ROM root"), store = Make("store");
    Make("view/Directories");
    Environment.SetEnvironmentVariable(testView, view);
    var job = new NkdsJob { Executable = Environment.ProcessPath, Report = _ => { } };
    var work = new Workspace(store, view, root, job.Executable, Make("scratch"));
    string profile = At("profile/Nkds.json");
    void Save(Workspace updated) => updated.Write(profile);
    using var session = new MountSession();
    Refuse(() => work.Configure(store, view, At("store/child"), job.Executable, null));

    Make("ROM root/Set A/Nested");
    Make("ROM root/Set B/Empty");
    File.WriteAllText(At("ROM root/Set A/Nested/game.bin"), "original");
    File.Copy(At("ROM root/Set A/Nested/game.bin"), At("ROM root/Set B/copy.bin"));
    work = work.SaveRevision(session, job, "first", Save);
    var first = Snapshot.ReadPublished(work.Manifest(work.Active), view);
    var files = first.Entries.Where(e => !e.IsDirectory()).ToArray();
    if (files.Length != 2 || files[0].Blob(view) != files[1].Blob(view) ||
        !files.Any(e => e.Path == "Set A/Nested/game.bin") || first.Entries.Any(e => e.Path.Contains('\\')))
        throw new Exception("Unexpected snapshot layout.");

    string nested = At("ROM root/Set A/Nested");
    if (WorkingTreeStatus.Read(work, profile, default).For(nested) != "Saved")
        throw new Exception("Could not match nested directories.");
    File.WriteAllText(At("ROM root/Set A/Nested/game.bin"), "new revision");
    var status = WorkingTreeStatus.Read(work, profile, default);
    if (status.For(At("ROM root/Set A")) != "Unsaved" || status.For(At("other")) != "Outside root")
        throw new Exception("Incorrect status for nested or separately mapped folders.");
    (work with { AutoSaveAfterFix = true }).SaveAfterFix(root, session, Save, _ => { }, default);
    var updated = Workspace.Load(profile);
    work.Restore(work.Active, At("original"), Path.Join("Set A", "Nested"), false, session, job);
    updated.Restore(updated.Active, At("updated"), null, false, session, job);
    var health = new ArchiveHealth(store, view, profile).Check(job);
    if (!health.Healthy || health.Objects != 2 || updated.Pending != null ||
        File.ReadAllText(At("original/Set A/Nested/game.bin")) != "original" ||
        File.ReadAllText(At("updated/Set A/Nested/game.bin")) != "new revision" ||
        File.ReadAllText(At("updated/Set B/copy.bin")) != "original" || !Directory.Exists(At("updated/Set B/Empty")))
        throw new Exception("Revision recovery failed.");

    if (OperatingSystem.IsWindows())
    {
        Refuse(() => work.Configure(store, view, At("STORE/child"), job.Executable, null));
        Refuse(() => (work with { View = Path.GetPathRoot(root) }).CheckMountFolder());
        string free = "NZYXWVUTSRQPOMLKJIHGFED".Select(c => c + @":\")
            .Except(Environment.GetLogicalDrives(), StringComparer.OrdinalIgnoreCase).First();
        (work with { View = free }).CheckMountFolder();
        foreach (string bad in new[] { "COPY.bin", "CON.txt", "aux", "LPT1.bin", "name.", "name ", "file:stream", "C:/escape" })
        {
            var unsafeTree = first with { Entries = [files[0] with { Path = "copy.bin" }, files[1] with { Path = bad }] };
            Refuse(() => unsafeTree.Restore(view, At("rejected")));
        }
        if (Directory.EnumerateDirectories(lab.FullName, "rejected*").Any())
            throw new Exception("Wrote files before validating Windows names.");
    }
    Console.WriteLine("NKDS portable snapshot checks passed.");
}
finally
{
    Environment.SetEnvironmentVariable(testView, null);
    lab.Delete(true);
}
