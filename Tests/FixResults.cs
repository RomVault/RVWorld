#:project ../RomVaultCore/RomVaultCore.csproj
#:property PublishAot=false

using RomVaultCore;
using RomVaultCore.FixFile;
using RomVaultCore.RvDB;

var lab = Directory.CreateTempSubdirectory("rv-fix-result-");
string previous = Environment.CurrentDirectory;
try
{
    Environment.CurrentDirectory = lab.FullName;
    RepairStatus.InitStatusCheck();
    Settings.rvSettings = Settings.SetDefaults(out _);
    var worker = new ThreadWorker(_ => { });
    DB.Read(worker);
    if (Fix.Run(worker) != FixResult.Unchanged)
        throw new Exception("An empty fix run reported changes.");

    // Exercise errors which are reported but do not abort the repair loop.
    foreach (object failure in new object[] { new bgwShowFixError("CRC error"), new bgwShowError("file", "failed") })
    {
        worker.wReport = message =>
        {
            if (message is bgwSetRange)
                Report.ReportProgress(failure);
        };
        if (Fix.Run(worker) != FixResult.Failed)
            throw new Exception("A reported error was treated as successful.");
    }
    worker.wReport = message =>
    {
        if (message is bgwSetRange)
            worker.Cancel();
    };
    if (Fix.Run(worker) != FixResult.Cancelled)
        throw new Exception("Lost cancellation.");
    worker.CancellationPending = false;
    worker.wReport = null;
    Settings.rvSettings.CacheFile = Path.Join(lab.FullName, "missing", "test.cache");
    if (Fix.Run(worker) != FixResult.Failed)
        throw new Exception("Cache failure was treated as successful.");
    Console.WriteLine("Fix result checks passed.");
}
finally
{
    Environment.CurrentDirectory = previous;
    lab.Delete(true);
}
