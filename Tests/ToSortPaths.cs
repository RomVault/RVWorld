#:project ../ROMVaultAv/RomVaultAv.csproj
#:property PublishAot=false

// Run on Linux with .NET 10: dotnet run --file Tests/ToSortPaths.cs
using RomVaultAv.ViewModels;
using RomVaultCore;
using RomVaultCore.RvDB;
using RomVaultCore.Scanner;

if (OperatingSystem.IsWindows())
    return;

string previous = Environment.CurrentDirectory;
DirectoryInfo temp = Directory.CreateTempSubdirectory();
try
{
    Environment.CurrentDirectory = temp.CreateSubdirectory("app").FullName;
    string path = temp.CreateSubdirectory("app-share/ToSort").FullName;
    File.WriteAllText(path + @"/literal\name.bin", "test");

    Settings.rvSettings = Settings.SetDefaults(out _);
    RepairStatus.InitStatusCheck();
    var errors = new List<bgwShowError>();
    var worker = new ThreadWorker(FileScanning.ScanFiles)
    {
        wReport = obj => { if (obj is bgwShowError error) errors.Add(error); }
    };
    DB.Read(worker);
    var window = new MainWindowViewModel();
    const string local = @"inbox/literal\folder";
    window.AddToSort(Directory.CreateDirectory(local).FullName);
    if (window.Tree.Children.Last().dTree.Name != local)
        throw new Exception("Folders inside the working directory should remain portable.");

    window.AddToSort(path);
    var row = window.Tree.Children.Last();
    if (row.dTree.Name != path || !row.DirectoryExists)
        throw new Exception("A sibling with a shared name prefix should keep its absolute path.");

    window.Tree.ToSortSetPrimaryCommand.Execute(row);
    var root = DB.GetToSortPrimary();
    root.Name = @"..\app-share\ToSort";
    root.FileName = @"..\app-share/ToSort";
    DB.Write();
    DB.Read(worker);
    root = DB.GetToSortPrimary();
    if (root.Name != path || root.FullNameCase != path)
        throw new Exception("Cached ToSort root still has Windows separators.");

    FileScanning.StartAt = root;
    FileScanning.EScanLevel = EScanLevel.Level2;
    worker.Start();
    if (errors.Count != 0 || root.ChildCount != 1)
        throw new Exception("Failed to scan the restored Primary directory.");

    // Reload from a different working directory after the scan saved the repaired path.
    Settings.rvSettings.CacheFile = Path.GetFullPath(Settings.rvSettings.CacheFile);
    Environment.CurrentDirectory = temp.CreateSubdirectory("elsewhere").FullName;
    DB.Read(worker);
    root = DB.GetToSortPrimary();
    if (root.FullName != path || root.FullNameCase != path || root.Child(0).Name != @"literal\name.bin")
        throw new Exception("The external path or a literal filename changed on reload.");
    if (DB.DirRoot.Child(2).Name != local)
        throw new Exception("A literal backslash in a local directory name was replaced.");

    Console.WriteLine("ToSort path checks passed.");
}
finally
{
    Environment.CurrentDirectory = previous;
    temp.Delete(recursive: true);
}
