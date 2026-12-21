#:project ../Libraries/RVNkds/RVNkds.csproj
#:property PublishAot=false

// dotnet run --file Tests/NkdsWorkspace.cs
using RVNkds;

if (!OperatingSystem.IsLinux())
    return;

var lab = Directory.CreateTempSubdirectory("rv-workspace-");
string At(string path) => Path.Combine(lab.FullName, path);
string Make(string path) => Directory.CreateDirectory(At(path)).FullName;
try
{
    string config = At("profile/nkds.json");
    string tool = At("fake nkds");
    File.Copy("Tests/NkdsFixture.sh", tool);
    File.SetUnixFileMode(tool, UnixFileMode.UserRead | UnixFileMode.UserExecute);

    using var session = new MountSession();
    var work = new Workspace(Make("store 1"), Make("view"), Make("sources"), tool, Make("staging"));
    File.WriteAllText(At("sources/one.bin"), "one");
    var job = new NkdsJob { Executable = tool, ScratchDirectory = work.Scratch };
    work = work.PackRevision(session, job, "First DAT");
    work.Write(config);
    var first = Revision.List(work.Store).Single();
    if (Workspace.Load(config).Pending != work.Pending || work.Active != null || first.Label != "First DAT" || !first.Pending)
        throw new Exception("Lost the pending state.");
    work = work.Verify(first.FileName, session, job);
    string original = work.Active;
    if (original == null || work.Pending != null || !session.Owned)
        throw new Exception("Missing published revision or mount.");

    work = work.Restore(original, At("working"), null, true, session, job);
    File.Move(At("working/one.bin"), At("working/renamed.bin"));
    File.WriteAllText(At("working/two.bin"), "two");
    work = work.PackRevision(session, job, "Next DAT");
    work.Write(config);
    session.Disconnect();
    work = Workspace.Load(config);
    var second = Revision.List(work.Store).Single(x => x.Pending);
    using var stop = new CancellationTokenSource();
    stop.Cancel();
    try
    {
        work.Verify(second.FileName, session, new NkdsJob { Cancellation = stop.Token });
        throw new Exception("Cancelled verification succeeded.");
    }
    catch (OperationCanceledException) { }
    if (!File.Exists(work.Manifest(second.FileName)) || work.Active != original)
        throw new Exception("Interrupted save replaced the base.");

    work = work.Verify(second.FileName, session, job);
    if (work.Active == original || work.Verify(original, session, job).Active != work.Active)
        throw new Exception("Verifying history switched the current revision.");
    work.CheckMappings([work.Root]);
    var other = work.Configure(work.Store, work.View, At("sources"), tool, work.Scratch);
    if (other.Configure(work.Store, work.View, work.Root, tool, work.Scratch).Active != work.Active)
        throw new Exception("Switching working folders lost the verified revision.");
    work.Restore(work.Active, At("restored"), null, false, session, job);
    work.Restore(original, At("old"), "one.bin", false, session, job);
    if (File.ReadAllText(At("restored/renamed.bin")) != "one" ||
        File.ReadAllText(At("restored/two.bin")) != "two" || File.ReadAllText(At("old/one.bin")) != "one")
        throw new Exception("Recovery returned the wrong revision.");
    session.Disconnect();

    // Simulate recovery on another machine with only the NKDS sets and
    // the saved checksum. Neither the RV profile nor either sidecar is used.
    string recoveredStore = Make("recovered store");
    foreach (string set in Directory.GetDirectories(work.Store, "*.nkds"))
        Directory.Move(set, Path.Join(recoveredStore, Path.GetFileName(set)));
    string recoveredView = Make("recovered view");
    session.Connect(recoveredStore, recoveredView, job);
    string embedded = Directory.EnumerateFiles(recoveredView, second.FileName, SearchOption.AllDirectories).Single();
    string pending = Path.Join(recoveredStore, second.FileName);
    File.Copy(embedded, pending);
    string published = Snapshot.Read(pending).Verify(pending, recoveredView, job);
    Snapshot.ReadPublished(published, recoveredView).Restore(recoveredView, At("recovered"));
    if (File.ReadAllText(At("recovered/renamed.bin")) != "one" || File.ReadAllText(At("recovered/two.bin")) != "two")
        throw new Exception("Recovery from the embedded manifest lost a revision dependency.");
    session.Disconnect();

    Make("view/Directories");
    other.CheckMappings([At("working-other")]);
    foreach (string mapping in new[] { work.Root, Path.Join(work.Root, "Games"), lab.FullName })
    {
        try
        {
            other.CheckMappings([mapping]);
            throw new Exception("Allowed a mapped checkout on the wrong mount.");
        }
        catch (IOException) { }
    }
    session.Connect(work.Store, work.View, job);
    session.Disconnect();
    if (!Directory.Exists(At("view/Directories")))
        throw new Exception("Released an external mount.");
    Console.WriteLine("NKDS workspace checks passed.");
}
finally
{
    lab.Delete(true);
}
