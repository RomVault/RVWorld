using RVNkds;
using System;
using System.IO;
using System.Threading;

namespace RomVaultCmd.Nkds;

internal static class Command
{
    public static int Run(string[] args)
    {
        try
        {
            if (!OperatingSystem.IsLinux())
                throw new PlatformNotSupportedException("NKDS snapshots currently support Linux only.");

            switch (args)
            {
                case ["pack", var root, var store]:
                    Pack.Create(root, store);
                    break;
                case ["pack", var root, var store, var manifest, var mount]:
                    Pack.Create(root, store, manifest, mount);
                    break;
                case ["checkout", var manifest, var mount, var destination]:
                    Snapshot.ReadPublished(manifest, mount).Restore(mount, destination, checkout: true);
                    break;
                case ["mount", var manifest, var target, .. var options] when options is [] or ["--gid", _]:
                    Mount.Run(manifest, target, options.Length == 0 ? null : options[1]);
                    break;
                case ["verify", var manifest, var mount]:
                    Snapshot.Read(manifest).Verify(manifest, mount);
                    break;
                case ["health", var store, var mount, .. var options] when options is [] or ["--fresh"]:
                    return CheckHealth(store, mount, options.Length != 0);
                case ["restore", var manifest, var mount, var destination]:
                    Snapshot.Read(manifest).Restore(mount, destination);
                    break;
                case ["restore", var manifest, var mount, var destination, var entry]:
                    Snapshot.Read(manifest).Select(entry).Restore(mount, destination);
                    break;
                default:
                    Console.WriteLine("RomVaultCmd nkds pack    <tree> <existing-datastore-directory> [<base.json> <mount>]");
                    Console.WriteLine("RomVaultCmd nkds checkout <verified.json> <mount> <new-directory>");
                    Console.WriteLine("RomVaultCmd nkds mount   <verified.json> <empty-directory> [--gid <group-id>]");
                    Console.WriteLine("RomVaultCmd nkds verify  <manifest> <mount>");
                    Console.WriteLine("RomVaultCmd nkds health  <datastore> <mount> [--fresh]");
                    Console.WriteLine("RomVaultCmd nkds restore <manifest> <mount> <new-directory> [<relative-path>]");
                    return args is [] or ["help"] ? 0 : 2;
            }
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"NKDS: {ex.Message}");
            return 1;
        }
    }

    private static int CheckHealth(string store, string mount, bool fresh)
    {
        using var cancel = new CancellationTokenSource();
        void Stop(object sender, ConsoleCancelEventArgs args)
        {
            args.Cancel = true;
            cancel.Cancel();
        }
        Console.CancelKeyPress += Stop;
        try
        {
            var scan = new ArchiveHealth(store, mount, Workspace.ProfilePath);
            var report = scan.Check(new NkdsJob { Cancellation = cancel.Token }, fresh);
            foreach (var issue in report.Issues)
                Console.Error.WriteLine(issue.Summary);
            Console.WriteLine($"{report.Objects:N0} objects · {report.Resumed:N0} resumed · {report.Issues.Length:N0} issues");
            Console.WriteLine(scan.ReportPath);
            return report.Healthy ? 0 : 1;
        }
        catch (OperationCanceledException)
        {
            Console.Error.WriteLine("Check paused. Run the same command to resume.");
            return 130;
        }
        finally { Console.CancelKeyPress -= Stop; }
    }
}
