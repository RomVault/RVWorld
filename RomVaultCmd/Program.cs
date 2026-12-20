using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using RomVaultCore;
using RomVaultCore.FindFix;
using RomVaultCore.FixFile;
using RomVaultCore.ReadDat;
using RomVaultCore.RvDB;
using RomVaultCore.Scanner;
using RVNkds;

namespace RomVaultCmd
{
    class Program
    {

        private static ThreadWorker _thWrk;

        private static bool doUpdateDATs = false;
        private static bool doScanROMs = false;
        private static bool doFindFixes = false;
        private static bool doFixROMs = false;

        static void Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "nkds")
            {
                Environment.ExitCode = Nkds.Command.Run(args[1..]);
                return;
            }

            if (args.Length == 0)
            {
                ShowHelp();
                return;
            }

            foreach (string arg in args)
            {
                bool isflag = arg.Substring(0, 1) == "-";
                if (isflag)
                {
                    string flag = arg.Substring(1).ToLower();
                    switch (flag)
                    {
                        case "help":
                        case "h":
                        case "?":
                            ShowHelp();
                            return;
                        case "update":
                        case "u":
                            doUpdateDATs = true;
                            break;
                        case "scan":
                        case "s":
                            doScanROMs = true;
                            break;
                        case "fix":
                        case "f":
                            doFindFixes = true;
                            doFixROMs = true;
                            break;
                        case "all":
                        case "a":
                            doUpdateDATs = true;
                            doScanROMs = true;
                            doFindFixes = true;
                            doFixROMs = true;
                            break;
                        case "scanfix":
                        case "sf":
                            doScanROMs = true;
                            doFindFixes = true;
                            doFixROMs = true;
                            break;
                        default:
                            Console.WriteLine("Unknown arg: " + arg);
                            return;
                    }

                }
                else
                {
                    Console.WriteLine("Unknown arg: " + arg);
                    return;
                }
            }

            if (!doUpdateDATs && !doScanROMs && !doFindFixes && !doFixROMs)
            {
                ShowHelp();
                return;
            }

            DoWork();
        }

        private static void ShowHelp()
        {
            Console.WriteLine($"RomVault v{Assembly.GetEntryAssembly().GetName().Version.ToString(3)} Commandline");
            Console.WriteLine("");
            Console.WriteLine("Copyright (C) 2026 GordonJ");
            Console.WriteLine("Homepage : https://www.romvault.com/");
            Console.WriteLine("");
            Console.WriteLine("Options:");
            Console.WriteLine("");
            Console.WriteLine("nkds help    : NKDS snapshots (experimental, Linux)");
            Console.WriteLine("-help    -?  : Show this help");
            Console.WriteLine("-update  -u  : Update DATs");
            Console.WriteLine("-scan    -s  : Scan ROMs");
            Console.WriteLine("-fix     -f  : FindFixes / FixROMs");
            Console.WriteLine("-all     -a  : All of the above");
            Console.WriteLine("-scanfix -sf : Scan ROMs / FindFixes / FixROMs");
        }

        private static void DoWork()
        {
            Console.CancelKeyPress += new ConsoleCancelEventHandler(DoCleanShutdown);

            Settings.rvSettings = new Settings();

            _thWrk = new ThreadWorker(StartUpCode) { wReport = BgwProgressChanged };
            _thWrk.Start();
            Console.WriteLine("");
            Console.WriteLine("");

            if ((doScanROMs || doFindFixes) && !WorkingCopiesAvailable())
                return;

            if (doUpdateDATs)
            {
                _thWrk = new ThreadWorker(DatUpdate.UpdateDat) { wReport = BgwProgressChanged };
                _thWrk.Start();
                if (WorkerCancelled())
                    return;
                Console.WriteLine("");
                Console.WriteLine("");
            }

            if (doScanROMs)
            {
                FileScanning.StartAt = null;
                FileScanning.EScanLevel = EScanLevel.Level2;
                _thWrk = new ThreadWorker(FileScanning.ScanFiles) { wReport = BgwProgressChanged };
                _thWrk.Start();
                if (WorkerCancelled())
                    return;
                Console.WriteLine("");
                Console.WriteLine("");
            }

            if (doFindFixes)
            {
                _thWrk = new ThreadWorker(FindFixes.ScanFiles) { wReport = BgwProgressChanged };
                _thWrk.Start();
                if (WorkerCancelled())
                    return;
                Console.WriteLine("");
                Console.WriteLine("");
            }

            if (doFixROMs)
            {
                // The mount may have disappeared during a long scan or fix search.
                if (!WorkingCopiesAvailable())
                    return;
                _thWrk = new ThreadWorker(FixAndSave) { wReport = BgwProgressChanged };
                _thWrk.Start();
                Console.WriteLine("");
                Console.WriteLine("");
            }
        }


        private static bool WorkerCancelled()
        {
            if (!_thWrk.CancellationPending)
                return false;
            Environment.ExitCode = 1;
            return true;
        }

        private static void FixAndSave(ThreadWorker worker)
        {
            using var stop = new CancellationTokenSource();
            worker.wCancel = stop.Cancel;
            try
            {
                var result = Fix.Run(worker);
                if (result is FixResult.Failed or FixResult.Cancelled || worker.CancellationPending)
                {
                    Environment.ExitCode = 1;
                    return;
                }
                if (result != FixResult.Changed || !OperatingSystem.IsLinux())
                    return;

                var profile = Workspace.Load(Workspace.ProfilePath);
                if (profile?.AutoSaveAfterFix != true)
                    return;
                using var session = new MountSession();
                Console.WriteLine(profile.SaveAfterFix(RvFile.GetPhysicalPath("RomVault"), session,
                    saved => saved.Write(Workspace.ProfilePath), Console.WriteLine, stop.Token, DatVersions.Loaded));
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Check the repaired files and NKDS snapshot status. {ex.Message}");
                Environment.ExitCode = 1;
            }
            finally
            {
                worker.wCancel = null;
                worker.Finished = true;
            }
        }

        private static bool WorkingCopiesAvailable()
        {
            if (!OperatingSystem.IsLinux())
                return true;
            try
            {
                Workspace.Load(Workspace.ProfilePath)?.CheckMappings(Settings.rvSettings.DirMappings.Select(m => m.DirPath));
                return true;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"{Workspace.ProfilePath}: {ex.Message}");
                Environment.ExitCode = 1;
                return false;
            }
        }

        private static void StartUpCode(ThreadWorker thWrk)
        {
            RepairStatus.InitStatusCheck();
            Settings.rvSettings = Settings.SetDefaults(out _);
            DB.Read(thWrk);
        }



        private static void BgwProgressChanged(object e)
        {
            if (e is bgwShowError error)
            {
                Console.Error.WriteLine($"{error.filename}: {error.error}");
                return;
            }
            if (e is int percent)
            {
                Console.WriteLine($"{e}");
                return;
            }

            if (e is bgwText bgwT)
            {
                Console.WriteLine($"{bgwT.Text}");
                return;
            }
            if (e is bgwText2 bgwT2)
            {
                Console.WriteLine($"{bgwT2.Text}");
                return;
            }
            if (e is bgwText3 bgwt3)
            {
                return;
            }

            if (e is bgwShowFix bgwSF)
            {
                Console.WriteLine($"{bgwSF.Dir} , {bgwSF.FixDir} , {bgwSF.FixZip} , {bgwSF.FixFile} , {bgwSF.Size} , {bgwSF.SourceDir} , {bgwSF.SourceZip} , {bgwSF.SourceFile}");
                return;
            }

            if (e is bgwSetRange2 bgwsr2)
            {
                return;
            }
            if (e is bgwSetRange bgwsr)
            {
                return;
            }
            if (e is bgwRange2Visible bgwr2v)
            {
                return;
            }
            if (e is bgwProgress bgp)
            {
                return;
            }
            if (e is bgwValue2 bgwv2)
            {
                return;
            }
            if (e is string message)
            {
                Console.WriteLine(message);
                return;
            }

            Console.WriteLine($"Unknown report type {e.GetType()}");
        }

        protected static void DoCleanShutdown(object sender, ConsoleCancelEventArgs args)
        {
            Console.WriteLine("\nKeyboard Interrupt Detected. Shudown Started...\nPlease Wait for Worker Theads to Finish\n");
            _thWrk.Cancel();

            var messageLimiter = 0;
            while (!_thWrk.Finished)
            {
                Thread.Sleep(1000);
                if (messageLimiter++ % 10 == 0)
                {
                    Console.WriteLine("Waiting...");
                }
            }
        }

    }
}
