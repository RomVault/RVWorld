#:project ../RomVaultCore/RomVaultCore.csproj
#:property PublishAot=false

// Run on Linux with .NET 10: dotnet run --file Tests/ScanErrors.cs
using RomVaultCore;
using RomVaultCore.RvDB;
using RomVaultCore.Scanner;

string previous = Environment.CurrentDirectory;
DirectoryInfo temp = Directory.CreateTempSubdirectory();
try
{
    Environment.CurrentDirectory = temp.FullName;
    Settings.rvSettings = Settings.SetDefaults(out _);
    RepairStatus.InitStatusCheck();
    var worker = new ThreadWorker(FileScanning.ScanFiles);
    DB.Read(worker);
    FileScanning.EScanLevel = EScanLevel.Level2;
    string root = DB.GetToSortPrimary().Name;
    string nested = Path.Combine(root, "nested");
    string offline = root + ".offline";
    Directory.CreateDirectory(nested);
    File.WriteAllText(Path.Combine(nested, "file.bin"), "test");

    void Scan(int expectedFiles, string? failedPath = null, Action<object>? onProgress = null)
    {
        var errors = new List<bgwShowError>();
        worker.wReport = message =>
        {
            if (message is bgwShowError error)
                errors.Add(error);
            onProgress?.Invoke(message);
        };
        FileScanning.StartAt = DB.GetToSortPrimary();
        worker.Start();
        DB.Read(worker);
        if (DB.GetToSortPrimary().DirStatus.CountInToSort() != expectedFiles)
            throw new Exception($"Expected {expectedFiles} cached files after scanning {failedPath ?? root}.");
        if (failedPath == null && errors.Count != 0)
            throw new Exception(errors[0].error);
        if (failedPath != null && (errors.Count != 1 || errors[0].filename != failedPath))
            throw new Exception($"Expected one scan error for {failedPath}.");
    }

    Scan(1);
    // Disconnect after the scan starts, immediately before the directory is read.
    Scan(1, root, message =>
    {
        if (message is bgwText2 text && text.Text == root)
            Directory.Move(root, offline);
    });
    Scan(1, root);
    Directory.Move(offline, root);

    File.WriteAllText(Path.Combine(root, "new.bin"), "new");
    if (OperatingSystem.IsLinux() && Environment.UserName != "root")
    {
        UnixFileMode mode = File.GetUnixFileMode(nested);
        try
        {
            File.SetUnixFileMode(nested, UnixFileMode.None);
            // The readable sibling should still be added during the same scan.
            Scan(2, nested);
        }
        finally
        {
            File.SetUnixFileMode(nested, mode);
        }
    }

    Scan(2);
    Directory.Move(root, offline);
    Directory.CreateDirectory(root);
    Scan(0);
    Console.WriteLine("Scan error checks passed.");
}
finally
{
    Environment.CurrentDirectory = previous;
    temp.Delete(recursive: true);
}
