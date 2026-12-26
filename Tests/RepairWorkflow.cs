#:project ../RomVaultCore/RomVaultCore.csproj
#:property PublishAot=false

// dotnet run --file Tests/RepairWorkflow.cs -c Release
using RomVaultCore;
using RomVaultCore.FindFix;
using RomVaultCore.FixFile;
using RomVaultCore.RvDB;
using RomVaultCore.Scanner;

string previous = Environment.CurrentDirectory;
var temp = Directory.CreateTempSubdirectory();
try
{
    Environment.CurrentDirectory = temp.FullName;
    Settings.rvSettings = Settings.SetDefaults(out _);
    RepairStatus.InitStatusCheck();
    var warnings = new List<string>();
    ReportError.Dialog = (message, _) => warnings.Add(message);
    var scan = new ThreadWorker(FileScanning.ScanFiles);
    DB.Read(scan);
    FileScanning.EScanLevel = EScanLevel.Level2;
    var inbox = DB.GetToSortPrimary();
    Directory.CreateDirectory(inbox.FullName);
    string source = Path.Combine(inbox.FullName, "source.bin");
    File.WriteAllText(source, "repair test");
    scan.Start();
    var scanned = inbox.Child(0);
    var target = new RvFile(FileType.File) { Name = "target.bin", Size = scanned.Size, CRC = scanned.CRC };
    target.FileStatusSet(FileStatus.SizeFromDAT | FileStatus.CRCFromDAT);
    target.SetDatGotStatus(DatStatus.InDatCollect, GotStatus.NotGot);
    DB.DirRoot.Child(0).ChildAdd(target);

    var find = new ThreadWorker(FindFixes.ScanFiles);
    var messages = new List<bgwText>();
    var fix = new ThreadWorker(Fix.PerformFixes)
    {
        wReport = item => { if (item is bgwText text) messages.Add(text); }
    };
    find.Start();
    if (target.RepStatus != RepStatus.CanBeFixed)
        throw new Exception("Test source did not match.");

    File.Move(source, "displaced.bin");
    fix.Start();
    if (messages.Last() is not bgwFixStopped || messages.Any(m => m.Text == "Complete") ||
        !warnings.Any(m => m.Contains("source.bin")) || File.Exists(target.FullName))
        throw new Exception("Missing source should stop the repair and report the path.");

    File.Move("displaced.bin", source);
    warnings.Clear();
    messages.Clear();
    scan.Start();
    find.Start();
    fix.Start();
    if (messages.Last().Text != "Complete" || warnings.Count != 0 || File.ReadAllText(target.FullName) != "repair test")
        throw new Exception("Repair did not recover after rescanning. " + string.Join(", ", warnings));
    Console.WriteLine("Missing source and recovery checks passed.");
}
finally
{
    Environment.CurrentDirectory = previous;
    temp.Delete(recursive: true);
}
