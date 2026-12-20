#:project ../RomVaultCore/RomVaultCore.csproj
#:property PublishAot=false

// Requires 7z on PATH. Run with dotnet run --file Tests/PasswordProtectedArchives.cs
using System.Diagnostics;
using RomVaultCore;
using RomVaultCore.RvDB;
using RomVaultCore.Scanner;

string previous = Environment.CurrentDirectory;
var temp = Directory.CreateTempSubdirectory();
try
{
    Environment.CurrentDirectory = temp.FullName;
    Directory.CreateDirectory("ToSort");
    File.WriteAllText("file.txt", "test");
    foreach (var (name, options) in new[] { ("hidden.7z", "-mhe=on"), ("visible.7z", "-mhe=off"), ("locked.zip", "") })
    {
        using var process = Process.Start("7z", $"a -bd -bso0 -ptest {options} ToSort/{name} file.txt")!;
        process.WaitForExit();
        if (process.ExitCode != 0) throw new Exception("Could not create test archive.");
    }
    File.WriteAllText(Path.Join("ToSort", "z.txt"), "plain");

    Settings.rvSettings = Settings.SetDefaults(out _);
    RepairStatus.InitStatusCheck();
    var errors = new List<bgwShowError>();
    var worker = new ThreadWorker(FileScanning.ScanFiles)
    {
        wReport = obj => { if (obj is bgwShowError error) errors.Add(error); }
    };

    RvFile Scan(int expectedReports)
    {
        DB.Read(worker);
        errors.Clear();
        FileScanning.StartAt = DB.GetToSortPrimary();
        FileScanning.EScanLevel = EScanLevel.Level3;
        worker.Start();
        if (errors.Count != expectedReports || errors.Any(e => !e.error.Contains("password")))
            throw new Exception("Unexpected scan reports.");
        return FileScanning.StartAt;
    }

    Scan(3);
    var root = Scan(0);
    if (root.ChildCount != 4 || root.Child(3).GotStatus != GotStatus.Got)
        throw new Exception("Scan did not continue after protected archives.");
    for (int i = 0; i < 3; i++)
        if (!root.Child(i).IsPasswordProtected || root.Child(i).RepStatus != RepStatus.UnScanned)
            throw new Exception("Lost password status across cache reload.");

    string hidden = Path.Join("ToSort", "hidden.7z");
    File.SetLastWriteTimeUtc(hidden, File.GetLastWriteTimeUtc(hidden).AddMinutes(-1));
    Scan(1);

    string zip = Path.Join("ToSort", "locked.zip");
    DateTime stamp = File.GetLastWriteTimeUtc(zip);
    File.Delete(zip);
    using (var archive = System.IO.Compression.ZipFile.Open(zip, System.IO.Compression.ZipArchiveMode.Create))
        archive.CreateEntry("empty.txt");
    File.SetLastWriteTimeUtc(zip, stamp);
    var replacement = Scan(0).Child(1);
    if (replacement.IsPasswordProtected || replacement.GotStatus != GotStatus.Got || replacement.ChildCount != 1)
        throw new Exception("Replacement archive was not scanned.");
    Console.WriteLine("Password-protected archive checks passed.");
}
finally
{
    Environment.CurrentDirectory = previous;
    temp.Delete(true);
}
