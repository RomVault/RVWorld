#:project ../Libraries/RVNkds/RVNkds.csproj
#:property PublishAot=false

// Build RomVaultCmd in Release, then dotnet run --file Tests/NkdsSnapshots.cs
using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using RVNkds;

if (!OperatingSystem.IsLinux())
    return;

string cli = Path.GetFullPath("RomVaultCmd/bin/Release/net10.0/RomVaultCmd.dll");
string previous = Environment.CurrentDirectory;
var temp = Directory.CreateTempSubdirectory();
try
{
    Environment.CurrentDirectory = temp.FullName;
    foreach (string dir in new[] { "DatRoot", "ToSort", "RomRoot", "store", "mount/Directories" })
        Directory.CreateDirectory(dir);

    // Stand in for adddir and a mounted folder view without needing FUSE.
    File.WriteAllText("nkds", """
        #!/bin/sh
        set -eu
        test "$1" = adddir
        test "$2" = --datastore
        cp -R "$4" mount/Directories/
        """);
    File.SetUnixFileMode("nkds", UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

    void Run(bool success, params string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet") { UseShellExecute = false, ArgumentList = { cli } };
        start.Environment["PATH"] = temp.FullName + ":" + start.Environment["PATH"];
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        process.WaitForExit();
        if ((process.ExitCode == 0) != success)
            throw new Exception($"Unexpected exit code {process.ExitCode} for {string.Join(" ", arguments)}");
    }

    void UpdateDat(int version)
    {
        string roms = "";
        for (int i = 1; i <= version; i++)
        {
            byte[] data = Enumerable.Repeat((byte)i, 4500).ToArray();
            if (i == version)
                File.WriteAllBytes($"ToSort/game{i}.bin", data);
            roms += $"<rom name=\"game{i}.bin\" size=\"4500\" sha1=\"{Convert.ToHexString(SHA1.HashData(data))}\" " +
                    $"md5=\"{Convert.ToHexString(MD5.HashData(data))}\" />";
        }
        File.WriteAllText("DatRoot/Demo.dat", $"""
            <?xml version="1.0"?>
            <datafile>
            <header><name>Test</name><description>Test</description><version>{version}</version><author>RV</author></header>
            <game name="Example"><description>Example</description>{roms}</game>
            </datafile>
            """);
        Run(true, "-all");
        using var zip = ZipFile.OpenRead("RomRoot/Example.zip");
        if (zip.Entries.Count != version)
            throw new Exception("RV did not rebuild the expected ZIP.");
    }

    string Pending() => Directory.GetFiles("store", "*.pending").Single();
    UpdateDat(1);
    Directory.Move("RomRoot", "original");
    Run(true, "nkds", "pack", "original", "store");
    string first = Path.ChangeExtension(Pending(), ".json");
    Run(false, "nkds", "checkout", Pending(), "mount", "unverified");
    Run(true, "nkds", "verify", Pending(), "mount");
    Run(true, "nkds", "checkout", first, "mount", "RomRoot");

    Directory.Move("mount", "disconnected");
    Run(false, "-scanfix");
    // A cached fix can bypass the scanner entirely. Register the linked root
    // as the desktop manager would, then check both CLI entry points.
    string root = Path.GetFullPath("RomRoot");
    string store = Path.GetFullPath("store");
    string view = Path.GetFullPath("mount");
    var profile = new Workspace(store, view, root, "nkds", null, Path.GetFileName(first))
    {
        Copies = [new(root, store, view, Path.GetFileName(first), Snapshot.Read(first).Id)]
    };
    profile.Write(Workspace.ProfilePath);
    Run(false, "-fix");
    Run(false, "-all");
    Directory.Move("disconnected", "mount");
    (profile with { AutoSaveAfterFix = true }).WithReclamation(true).Write(Workspace.ProfilePath);
    UpdateDat(2);
    Run(true, "nkds", "verify", first, "mount");
    var updated = Workspace.Load(Workspace.ProfilePath);
    string second = updated.Manifest(updated.Active);
    var history = Snapshot.Read(second);
    if (history.Parent != Path.GetFileName(first) || history.Dats?.Single().Value != "2" ||
        !history.Dats.Single().Key.EndsWith("Demo.dat"))
        throw new Exception("Snapshot did not record its actual base and loaded DAT version.");
    if (updated.Pending != null || updated.Active == profile.Active ||
        !Snapshot.Read(second).Label.StartsWith("After Fix ROMs"))
        throw new Exception("DAT repair did not publish the updated ROM root.");
    if (new FileInfo("RomRoot/Example.zip").LinkTarget != history.Entries.Single().Blob(view))
        throw new Exception("The verified ZIP was not relinked after Fix ROMs.");
    Run(true, "nkds", "diff", first, second);
    var earlier = Snapshot.Read(first) with { Dats = new() { [history.Dats.Single().Key] = "1" } };
    var changes = RevisionChanges.Compare(earlier, history).ToArray();
    if (!changes.Contains("Changed · Example.zip") || !changes.Any(line => line.EndsWith("1 → 2")))
        throw new Exception("Snapshot comparison lost the updated DAT or ZIP.");
    Run(true, "-all");
    if (Revision.List(store).Count != 2 || Workspace.Load(Workspace.ProfilePath).Active != updated.Active)
        throw new Exception("A no-op repair created a revision.");
    Run(true, "nkds", "restore", first, "mount", "v1");
    Run(true, "nkds", "restore", second, "mount", "v2");
    Run(false, "nkds", "restore", second, "mount", "v1");
    foreach (var (source, restored) in new[] { ("original", "v1"), ("RomRoot", "v2") })
        if (!File.ReadAllBytes(source + "/Example.zip").SequenceEqual(File.ReadAllBytes(restored + "/Example.zip")))
            throw new Exception("ZIP did not round-trip.");

    Directory.CreateDirectory("sets/A/empty");
    Directory.CreateDirectory("sets/B");
    File.WriteAllText("sets/A/one.bin", "data");
    File.WriteAllText("sets/B/温 泉.bin", "data");
    File.WriteAllBytes("sets/B/zero", []);
    Directory.CreateDirectory("sets/independent");
    File.WriteAllText("sets/independent/only.bin", "intact");
    Run(true, "nkds", "pack", "sets", "store");
    string manifest = Path.ChangeExtension(Pending(), ".json");
    Run(true, "nkds", "verify", Pending(), "mount");
    Run(true, "nkds", "checkout", manifest, "mount", "work");
    string target = File.ResolveLinkTarget("work/A/one.bin", false)!.FullName;
    if (target != File.ResolveLinkTarget("work/B/温 泉.bin", false)!.FullName ||
        !Directory.Exists("work/A/empty") || File.ReadAllBytes("work/B/zero").Length != 0)
        throw new Exception("Cross-set deduplication or empty entry failed.");

    File.Move("work/A/one.bin", "work/A/two.bin");
    File.Delete("work/B/zero");
    Directory.CreateDirectory("other");
    Run(false, "nkds", "pack", "work", "other", manifest, "mount");
    string alias = Path.Combine("other", Path.GetFileName(manifest));
    File.CreateSymbolicLink(alias, Path.GetFullPath(manifest));
    Run(false, "nkds", "pack", "work", "other", alias, "mount");
    if (Directory.GetFileSystemEntries("other").Single() != alias)
        throw new Exception("Wrote a revision into an unrelated datastore.");
    Run(true, "nkds", "pack", "work", "store/", manifest, "mount");
    using var revision = JsonDocument.Parse(File.ReadAllText(Pending()));
    var renamed = RevisionChanges.Compare(Snapshot.Read(manifest), Snapshot.Read(Pending())).ToArray();
    if (!renamed.Contains("Removed · A/one.bin") || !renamed.Contains("Added · A/two.bin") ||
        !renamed.Contains("Removed · B/zero"))
        throw new Exception("Snapshot comparison lost a rename or removal.");
    var entries = revision.RootElement.GetProperty("Entries").EnumerateArray();
    if (!entries.Any(e => e.GetProperty("Path").GetString() == "A/two.bin") ||
        entries.Any(e => e.GetProperty("Path").GetString() == "B/zero") ||
        Directory.GetFiles("mount", Path.GetFileName(target), SearchOption.AllDirectories).Length != 1)
        throw new Exception("Rename or deletion lost the shared reference.");

    File.WriteAllText(target, "oops");
    Run(false, "nkds", "verify", Pending(), "mount");
    Run(false, "nkds", "restore", manifest, "mount", "broken");
    if (Directory.Exists("broken") || !File.Exists(Pending()))
        throw new Exception("Published a corrupt snapshot.");
    Run(true, "nkds", "restore", manifest, "mount", "subset", "independent");
    if (File.ReadAllText("subset/independent/only.bin") != "intact" || Directory.Exists("subset/A"))
        throw new Exception("Could not recover an independent set.");
    Run(false, "nkds", "restore", manifest, "mount", "unknown", "missing");

    File.WriteAllText(Pending(), "{}");
    Run(false, "nkds", "verify", Pending(), "mount");
    string AlteredManifest(string content)
    {
        string path = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(content))) + ".json";
        File.WriteAllText(path, content);
        return path;
    }

    string json = File.ReadAllText(manifest);
    string invalid = AlteredManifest(json.Replace("A/one.bin", "../escape"));
    Run(false, "nkds", "restore", invalid, "mount", "escaped");
    if (File.Exists("escape"))
        throw new Exception("Accepted a path outside the restore directory.");

    string padded = AlteredManifest(json.Replace("\"Image\":\"", "\"Image\":\" "));
    Run(false, "nkds", "restore", padded, "mount", "padded", "A/empty");
    string large = AlteredManifest(json + new string(' ', 128 * 1024));
    Run(true, "nkds", "restore", large, "mount", "good", "independent");
    File.AppendAllText(large, " ");
    Run(false, "nkds", "restore", large, "mount", "mismatch", "independent");

    // Simulate damage between the metadata import and sidecar copy.
    File.WriteAllText("nkds", """
        #!/bin/sh
        set -eu
        for manifest in "$4"/*.pending; do
            if test -f "$manifest"; then printf damage >> "$manifest"; fi
        done
        """);
    string before = Pending();
    Run(false, "nkds", "pack", "sets", "store");
    if (Pending() != before)
        throw new Exception("Exposed a damaged pending manifest.");

    File.WriteAllText("nkds", "#!/bin/sh\nexit 1\n");
    Run(false, "nkds", "pack", "sets", "store");
    Run(true, "nkds", "verify", first, "mount");
    Console.WriteLine("NKDS snapshot checks passed.");
}
finally
{
    Environment.CurrentDirectory = previous;
    temp.Delete(true);
}
