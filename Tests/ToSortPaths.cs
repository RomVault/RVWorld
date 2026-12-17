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
    const string path = "../mnt/share/ToSort";
    Directory.CreateDirectory(path);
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
    window.AddToSort(Path.GetFullPath(path));
    var row = window.Tree.Children.Last();
    if (row.dTree.Name != path || !row.DirectoryExists)
        throw new Exception("Added ToSort path does not resolve from the working directory.");

    window.Tree.ToSortSetPrimaryCommand.Execute(row);
    var root = DB.GetToSortPrimary();
    root.Name = @"..\mnt\share\ToSort";
    root.FileName = @"..\mnt/share\ToSort";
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

    Directory.Move(path, path + ".offline");
    worker.Start();
    DB.Read(worker);
    root = DB.GetToSortPrimary();
    if (errors.Count != 1 || root.ChildCount != 1 || root.Child(0).Name != @"literal\name.bin")
        throw new Exception("Missing ToSort root should report an error and preserve cached names.");

    Directory.CreateDirectory(path);
    FileScanning.StartAt = root;
    worker.Start();
    if (errors.Count != 1 || root.ChildCount != 0)
        throw new Exception("A reachable empty ToSort root should clear its cached entries.");

    Console.WriteLine("ToSort path checks passed.");
}
finally
{
    Environment.CurrentDirectory = previous;
    temp.Delete(recursive: true);
}
