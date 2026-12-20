using RVNkds;
using System;
using System.IO;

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
}
