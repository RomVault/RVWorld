#:project ../ROMVaultAv/RomVaultAv.csproj
#:property PublishAot=false

// dotnet run --file Tests/StorageIdentity.cs -c Release
using RomVaultAv.ViewModels;
using RomVaultCore;
using RomVaultCore.FixFile;
using RomVaultCore.RvDB;
using RomVaultCore.Scanner;

static void Require(bool condition, string message)
{
    if (!condition)
        throw new Exception(message);
}

string previous = Environment.CurrentDirectory;
DirectoryInfo temp = Directory.CreateTempSubdirectory();
try
{
    Environment.CurrentDirectory = temp.FullName;
    Settings.checkdirs();
    Settings.rvSettings = Settings.SetDefaults(out _);
    RepairStatus.InitStatusCheck();
    var errors = new List<bgwShowError>();
    var worker = new ThreadWorker(FileScanning.ScanFiles);
    DB.Read(worker);
    FileScanning.EScanLevel = EScanLevel.Level2;
    string root = Directory.CreateDirectory("volume/ToSort").FullName;
    string volume = Path.GetDirectoryName(root)!;
    string marker = Path.Combine(volume, ToSortStorage.MarkerName);
    string data = Path.Combine(root, "rom.bin");
    File.WriteAllText(data, "test");
    DB.GetToSortPrimary().Name = root;

    void Scan(int count, bool blocked = false, Action<object>? onProgress = null)
    {
        errors.Clear();
        worker.wReport = message =>
        {
            if (message is bgwShowError error)
                errors.Add(error);
            onProgress?.Invoke(message);
        };
        FileScanning.StartAt = DB.GetToSortPrimary();
        worker.Start();
        DB.Read(worker);
        Require((errors.Count > 0) == blocked, "Unexpected scan result: " + errors.FirstOrDefault()?.error);
        Require(DB.GetToSortPrimary().DirStatus.CountInToSort() == count, "Wrong cached file count.");
    }

    Scan(1);
    Require(!File.Exists(marker) && !File.Exists(Path.Combine(root, ToSortStorage.MarkerName)), "Implicit marker creation.");
    File.WriteAllText(marker, "unrelated");
    try
    {
        ToSortStorage.EnableMarker(root, volume);
        throw new Exception("Invalid marker accepted.");
    }
    catch (IOException) { }
    Require(File.ReadAllText(marker) == "unrelated", "Existing marker overwritten.");
    File.Delete(marker);
    ToSortStorage.EnableMarker(root, volume);
    string original = File.ReadAllText(marker);
    Settings.rvSettings = Settings.SetDefaults(out _);
    Require(ToSortStorage.Find(root)?.MarkerId == original.Trim(), "Identity did not survive config reload.");

    Directory.Move(volume, volume + ".offline");
    Directory.CreateDirectory(root);
    Scan(1, true);
    File.WriteAllText(marker, Guid.NewGuid().ToString());
    Scan(1, true);
    var fix = new ThreadWorker(Fix.PerformFixes) { wReport = worker.wReport };
    errors.Clear();
    fix.Start();
    Require(errors.Count == 1 && DB.GetToSortPrimary().ChildCount == 1, "Fix accepted the wrong volume.");

    Directory.Move(volume, volume + ".wrong");
    Directory.Move(volume + ".offline", volume);
    Scan(1);
    File.Delete(data);
    Scan(1, true, message =>
    {
        if (message is bgwSetRange2)
            File.Delete(marker);
    });
    File.WriteAllText(marker, original);
    Scan(0);

    // Invalidate a previously verified marker immediately before a real fix would delete a file.
    File.WriteAllText(data, "test");
    Scan(1);
    Settings.rvSettings.DoubleCheckDelete = false;
    DB.GetToSortPrimary().Child(0).RepStatus = RepStatus.Delete;
    fix.wReport = message =>
    {
        if (message is bgwShowFix)
            File.Delete(marker);
        if (message is bgwShowError error)
            errors.Add(error);
    };
    fix.Start();
    Require(!File.Exists(marker) && File.Exists(data) && errors.Count > 0, "Fix did not recheck the marker.");
    File.WriteAllText(marker, original);

    var tree = new RVTreeViewModel();
    tree.Setup(DB.DirRoot);
    var row = tree.Children.Last();
    Require(row.HasStorageIdentity && !row.CanEnableMarker, "Unexpected menu state.");
    await tree.ForgetStorageCommand.ExecuteAsync(row);
    Require(!row.HasStorageIdentity && File.ReadAllText(marker) == original, "Forget changed the marker.");
    ToSortStorage.EnableMarker(root, root);
    Scan(1);
    var verify = ToSortStorage.Watch(root);
    File.Delete(Path.Combine(root, ToSortStorage.MarkerName));
    using (new RVIO.WriteGuard(verify))
    {
        try
        {
            RVIO.Directory.CreateDirectory(Path.Combine(root, "blocked"));
            throw new Exception("Directory creation was allowed on the wrong volume.");
        }
        catch (IOException) { }
        try
        {
            RVIO.File.Move(data, data + ".moved");
            throw new Exception("Move was allowed on the wrong volume.");
        }
        catch (IOException) { }
    }
    Require(File.Exists(data) && !Directory.Exists(Path.Combine(root, "blocked")), "Guarded write went through.");
    File.WriteAllText(Path.Combine(root, ToSortStorage.MarkerName), ToSortStorage.Find(root).MarkerId);

    // An SMB share replaced by a readable directory on the local filesystem.
    string[] mounts = {
        "4 2 0:1 / / rw - ext4 /dev/root rw",
        @"42 4 0:2 /sub /mnt/with\040space rw shared:3 - cifs //server/share rw",
        @"43 4 0:2 /sub /mnt/with\040space rw - cifs //server/share rw",
        @"44 4 0:2 /sub /mnt/with\040space rw - smb3 //server/other rw"
    };
    string share = LinuxMount.GetShare(42, mounts);
    Require(share == LinuxMount.GetShare(43, mounts) && share != LinuxMount.GetShare(44, mounts)
        && LinuxMount.GetShare(4, mounts) == null, "Incorrect mount identity.");
    if (OperatingSystem.IsLinux())
        Require(LinuxMount.GetId(root) != 0, "Cannot identify the Linux test mount.");
    ToSortStorage.Find(root).Share = share;
    File.Delete(data);
    Scan(1, true);
    Console.WriteLine("Storage identity checks passed.");
}
finally
{
    Environment.CurrentDirectory = previous;
    temp.Delete(recursive: true);
}
