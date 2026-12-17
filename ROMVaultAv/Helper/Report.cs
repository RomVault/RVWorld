using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using RomVaultCore;
using RomVaultCore.RvDB;
using RVUtils;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace RomVaultAv.Helper
{
    /// <summary>
    /// Port of RomVault's Report.cs: writes the Full Report and Fix Report text files.
    /// </summary>
    public static class Report
    {
        private static readonly RepStatus[] Partial =
        {
            RepStatus.UnScanned,
            RepStatus.Missing,
            RepStatus.Corrupt,
            RepStatus.CanBeFixed,
            RepStatus.CorruptCanBeFixed
        };

        private static readonly RepStatus[] Fixing =
        {
            RepStatus.CanBeFixed,
            RepStatus.MoveToSort,
            RepStatus.Delete,
            RepStatus.NeededForFix,
            RepStatus.Rename,
            RepStatus.CorruptCanBeFixed,
            RepStatus.MoveToCorrupt
        };

        private enum ReportType
        {
            Complete,
            CompletelyMissing,
            PartialMissing,
            Fixing
        }

        private static string CleanTime() => " (" + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss") + ")";

        public static async Task GenerateReportAsync(Visual owner)
        {
            string? fileName = await PickReportFileAsync(owner, "Generate Full Report", "RVFullReport", "Rom Vault Report");
            if (fileName is null)
                return;

            using StreamWriter ts = new StreamWriter(fileName);
            WriteFullReport(ts, DB.DirRoot.Child(0));
        }

        public static async Task GenerateFixReportAsync(Visual owner)
        {
            string? fileName = await PickReportFileAsync(owner, "Generate Fix Report", "RVFixReport", "Rom Vault Fixing Report");
            if (fileName is null)
                return;

            using StreamWriter ts = new StreamWriter(fileName);
            WriteFixReport(ts, DB.DirRoot.Child(0));
        }

        public static void WriteFullReport(TextWriter ts, RvFile root)
        {
            ts.WriteLine("Complete DAT Sets");
            ts.WriteLine("-----------------------------------------");
            FindAllDats(ts, root, ReportType.Complete);
            ts.WriteLine("");
            ts.WriteLine("");
            ts.WriteLine("Empty DAT Sets");
            ts.WriteLine("-----------------------------------------");
            FindAllDats(ts, root, ReportType.CompletelyMissing);
            ts.WriteLine("");
            ts.WriteLine("");
            ts.WriteLine("Partial DAT Sets - (Listing Missing ROMs)");
            ts.WriteLine("-----------------------------------------");
            FindAllDats(ts, root, ReportType.PartialMissing);
        }

        public static void WriteFixReport(TextWriter ts, RvFile root)
        {
            ts.WriteLine("Listing Fixes");
            ts.WriteLine("-----------------------------------------");
            FindAllDats(ts, root, ReportType.Fixing);
        }

        private static async Task<string?> PickReportFileAsync(Visual owner, string title, string baseName, string typeName)
        {
            IStorageProvider? storageProvider = TopLevel.GetTopLevel(owner)?.StorageProvider;
            if (storageProvider is null)
                return null;

            IStorageFile? file = await storageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = title,
                SuggestedFileName = baseName + CleanTime() + ".txt",
                DefaultExtension = "txt",
                FileTypeChoices = new[]
                {
                    new FilePickerFileType(typeName + " (*.txt)") { Patterns = new[] { "*.txt" } },
                    new FilePickerFileType("All Files (*.*)") { Patterns = new[] { "*" } }
                }
            });

            string? fileName = file?.TryGetLocalPath();
            return string.IsNullOrEmpty(fileName) ? null : fileName;
        }

        private static void FindAllDats(TextWriter ts, RvFile d, ReportType rt)
        {
            if (!d.IsDirectory)
                return;

            for (int i = 0; i < d.DirDatCount; i++)
            {
                RvDat dat = d.DirDat(i);

                int correct = 0;
                int missing = 0;
                int fixesNeeded = 0;

                if (d.Dat == dat)
                {
                    correct += d.DirStatus.CountCorrect();
                    missing += d.DirStatus.CountMissing();
                    fixesNeeded += d.DirStatus.CountFixesNeeded();
                }
                else
                {
                    for (int j = 0; j < d.ChildCount; j++)
                    {
                        RvFile c = d.Child(j);
                        if (!c.IsDirectory || c.Dat != dat)
                            continue;

                        correct += c.DirStatus.CountCorrect();
                        missing += c.DirStatus.CountMissing();
                        fixesNeeded += c.DirStatus.CountFixesNeeded();
                    }
                }

                switch (rt)
                {
                    case ReportType.Complete:
                        if (correct > 0 && missing == 0 && fixesNeeded == 0)
                            ts.WriteLine(RemoveBase(dat.GetData(RvDat.DatData.DatRootFullName)));
                        break;
                    case ReportType.CompletelyMissing:
                        if (correct == 0 && missing > 0 && fixesNeeded == 0)
                            ts.WriteLine(RemoveBase(dat.GetData(RvDat.DatData.DatRootFullName)));
                        break;
                    case ReportType.PartialMissing:
                        if (correct > 0 && missing > 0 || fixesNeeded > 0)
                            WriteDatTable(ts, d, dat, rt);
                        break;
                    case ReportType.Fixing:
                        if (fixesNeeded > 0)
                            WriteDatTable(ts, d, dat, rt);
                        break;
                }
            }

            if (d.Dat != null)
                return;

            for (int i = 0; i < d.ChildCount; i++)
                FindAllDats(ts, d.Child(i), rt);
        }

        private static void WriteDatTable(TextWriter ts, RvFile dir, RvDat dat, ReportType rt)
        {
            ts.WriteLine(RemoveBase(dat.GetData(RvDat.DatData.DatRootFullName)));
            ColumnWidths widths = new ColumnWidths();
            ReportMissingFindSizes(dir, dat, rt, widths);
            ReportDrawBars(ts, widths);
            ReportMissing(ts, dir, dat, rt, widths);
            ReportDrawBars(ts, widths);
            ts.WriteLine();
        }

        private static string RemoveBase(string name)
        {
            int p = name.IndexOf("\\", StringComparison.Ordinal);
            return p > 0 ? name.Substring(p + 1) : name;
        }

        private static bool IsReported(RvFile f, ReportType rt) =>
            rt == ReportType.PartialMissing && Partial.Contains(f.RepStatus) ||
            rt == ReportType.Fixing && Fixing.Contains(f.RepStatus);

        private sealed class ColumnWidths
        {
            public int FileName;
            public int FileSize;
            public int RepStatus;
        }

        private static void ReportMissingFindSizes(RvFile dir, RvDat dat, ReportType rt, ColumnWidths widths)
        {
            for (int i = 0; i < dir.ChildCount; i++)
            {
                RvFile f = dir.Child(i);
                if (f.Dat != null && f.Dat != dat)
                    continue;

                if (f.IsFile && IsReported(f, rt))
                {
                    widths.FileName = Math.Max(widths.FileName, f.FileNameInsideGame().Length);
                    widths.FileSize = Math.Max(widths.FileSize, SizeText(f).Length);
                    widths.RepStatus = Math.Max(widths.RepStatus, f.RepStatus.ToString().Length);
                }

                if (f.IsDirectory)
                    ReportMissingFindSizes(f, dat, rt, widths);
            }
        }

        private static string SizeText(RvFile f) => f.Size?.ToString() ?? "";

        private static void ReportDrawBars(TextWriter ts, ColumnWidths widths)
        {
            ts.WriteLine("+" + new string('-', widths.FileName + 2) + "+" + new string('-', widths.FileSize + 2) + "+----------+" + new string('-', widths.RepStatus + 2) + "+");
        }

        private static void ReportMissing(TextWriter ts, RvFile dir, RvDat dat, ReportType rt, ColumnWidths widths)
        {
            for (int i = 0; i < dir.ChildCount; i++)
            {
                RvFile f = dir.Child(i);
                if (f.Dat != null && f.Dat != dat)
                    continue;

                if (f.IsFile && IsReported(f, rt))
                {
                    string filename = f.FileNameInsideGame();
                    string size = SizeText(f);
                    string crc = f.CRC.ToHexString();
                    string status = f.RepStatus.ToString();
                    ts.WriteLine("| " + filename + new string(' ', widths.FileName + 1 - filename.Length) + "| "
                                 + size + new string(' ', widths.FileSize + 1 - size.Length) + "| "
                                 + crc + new string(' ', 9 - crc.Length) + "| "
                                 + status + new string(' ', widths.RepStatus + 1 - status.Length) + "|");
                }

                if (f.IsDirectory)
                    ReportMissing(ts, f, dat, rt, widths);
            }
        }
    }
}
