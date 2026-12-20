#:project ../Libraries/RVNkds/RVNkds.csproj
#:property PublishAot=false

using RVNkds;

if (!OperatingSystem.IsLinux())
    return;

var lab = Directory.CreateTempSubdirectory("rv-tree-");
string At(string path) => Path.Join(lab.FullName, path);
string Make(string path) => Directory.CreateDirectory(At(path)).FullName;
try
{
    var tool = At("nkds");
    File.Copy("Tests/NkdsFixture.sh", tool);
    File.SetUnixFileMode(tool, UnixFileMode.UserRead | UnixFileMode.UserExecute);
    using var mount = new MountSession();
    var job = new NkdsJob { Executable = tool, Report = _ => { } };
    var work = new Workspace(Make("store"), Make("view"), Make("source"), tool, Make("scratch"));
    string profile = At("config/Nkds.json");
    WorkingTreeStatus Read() => WorkingTreeStatus.Read(work, profile, default);
    void Expect(WorkingTreeStatus status, string path, string expected)
    {
        if (status.For(At(path)) != expected)
            throw new Exception($"{path} expected {expected}, got {status.For(At(path))} ({status.Detail})");
    }
    Make("source/A/sub");
    Make("source/B");
    File.WriteAllText(At("source/A/sub/game"), "one");
    File.WriteAllText(At("source/B/game"), "two");
    Expect(Read(), "source", "No snapshot");
    work = work.SaveRevision(mount, job, "base", _ => { });
    Expect(Read(), "source/A", "Saved");
    Expect(Read(), "source-other", "Outside root");
    var health = new ArchiveHealth(work.Store, work.View, profile);
    health.Check(job);
    Expect(Read(), "source/A/sub", "Checked");

    work = work.Restore(work.Active, At("linked"), null, true, mount, job);
    Expect(Read(), "linked", "Checked");
    File.Move(At("linked/A/sub/game"), At("linked/A/sub/renamed"));
    var status = Read();
    Expect(status, "linked", "Unsaved");
    Expect(status, "linked/A", "Unsaved");
    Expect(status, "linked/A/sub", "Unsaved");
    Expect(status, "linked/B", "Checked");

    var target = new FileInfo(At("linked/B/game")).LinkTarget!;
    File.WriteAllText(target, "bad");
    health.Check(job, true);
    status = Read();
    Expect(status, "linked/B", "Archive issue");
    Expect(status, "linked", "Archive issue · Unsaved");
    Expect(status, "linked/A", "Unsaved");
    File.WriteAllText(target, "two");
    health.Check(job, true);
    work = work.PackRevision(mount, job, "pending");
    Expect(Read(), "linked", "Unsaved · Pending");
    mount.Disconnect();
    Expect(Read(), "linked/A", "Offline");
    Console.WriteLine("NKDS tree status checks passed.");
}
finally { lab.Delete(true); }
