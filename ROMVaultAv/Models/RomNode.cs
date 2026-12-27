using Avalonia.Media;
using Avalonia.Media.Imaging;
using Compress;
using RomVaultAv.Helper;
using RomVaultCore;
using RomVaultCore.RvDB;
using RVUtils;

namespace RomVaultAv.Models;

/// <summary>
/// A single ROM row in the RomGrid.
/// </summary>
public class RomNode
{
    private readonly RvFile _parent;
    private readonly int _index;
    private readonly string _prefix;

    // DataGrid virtualizes the cells. Keep a location for off-screen rows
    // so the grid itself never pins every member of a large archive.
    public RomNode(RvFile parent, int index, string prefix)
    {
        _parent = parent;
        _index = index;
        _prefix = prefix;
    }

    public RvFile tFile => _parent.Child(_index);

    public Bitmap? rGot { get; set; }

    public string rName
    {
        get
        {
            string fname = _prefix + tFile.Name;
            if (!string.IsNullOrEmpty(tFile.FileName))
                fname += " (Found: " + tFile.FileName + ")";

            if (tFile.CHDVersion != null)
                fname += " (V" + tFile.CHDVersion + ")";

            string D = tFile.FileStatusIs(FileStatus.HeaderFileTypeFromDAT) ? "D" : "";
            string F = tFile.FileStatusIs(FileStatus.HeaderFileTypeFromHeader) ? "F" : "";
            if (tFile.HeaderFileType != HeaderFileType.Nothing || !string.IsNullOrWhiteSpace(D) || !string.IsNullOrWhiteSpace(F))
            {
                string req = tFile.HeaderFileTypeRequired ? ",Required" : "";
                fname += $" ({tFile.HeaderFileType}{req} {D}{F})";
            }

            return fname;
        }
    }

    public string rMerge => tFile.Merge;

    public string rSize => SetCell(tFile.Size == null ? "" : ((ulong)tFile.Size).ToRvString(), tFile, FileStatus.SizeFromDAT, FileStatus.SizeFromHeader, FileStatus.SizeVerified);

    public string rCRC32 => SetCell(tFile.CRC.ToHexString(), tFile, FileStatus.CRCFromDAT, FileStatus.CRCFromHeader, FileStatus.CRCVerified);

    public string rSHA1 => SetCell(tFile.SHA1.ToHexString(), tFile, FileStatus.SHA1FromDAT, FileStatus.SHA1FromHeader, FileStatus.SHA1Verified);

    public string rMD5 => SetCell(tFile.MD5.ToHexString(), tFile, FileStatus.MD5FromDAT, FileStatus.MD5FromHeader, FileStatus.MD5Verified);

    public string rAltSize => SetCell(tFile.AltSize == null ? "" : ((ulong)tFile.AltSize).ToString("N0"), tFile, FileStatus.AltSizeFromDAT, FileStatus.AltSizeFromHeader, FileStatus.AltSizeVerified);

    public string rAltCRC32 => SetCell(tFile.AltCRC.ToHexString(), tFile, FileStatus.AltCRCFromDAT, FileStatus.AltCRCFromHeader, FileStatus.AltCRCVerified);

    public string rAltSHA1 => SetCell(tFile.AltSHA1.ToHexString(), tFile, FileStatus.AltSHA1FromDAT, FileStatus.AltSHA1FromHeader, FileStatus.AltSHA1Verified);

    public string rAltMD5 => SetCell(tFile.AltMD5.ToHexString(), tFile, FileStatus.AltMD5FromDAT, FileStatus.AltMD5FromHeader, FileStatus.AltMD5Verified);

    public string rStatus => tFile.Status;

    public string rFileModDate =>
               (tFile.FileModTimeStamp != 0 && tFile.FileModTimeStamp != long.MinValue)
               ?
                    SetCell(
                       (tFile.FileModTimeStamp == Compress.StructuredZip.StructuredZip.TrrntzipDateTime ||
                        tFile.FileModTimeStamp == Compress.StructuredZip.StructuredZip.TrrntzipDosDateTime)
                    ? "Trrntziped"
                    : CompressUtils.zipDateTimeToString(tFile.FileModTimeStamp)
                    , tFile, FileStatus.DateFromDAT, 0, 0)
               : "";

    public int? rZipIndex => tFile.FileType == FileType.FileZip && tFile.ZipFileIndex != -1 ? tFile.ZipFileIndex : null;

    public int? rInstanceCount => tFile.FileGroup?.Files.Count;

    public Color bgColor => UIDisplayColors.IsDark(UIDisplayColors.DisplayColor(ReportStatus.UIStatus(tFile.MIAStatus, tFile.RepStatus)));

    public Color fgColor => UIDisplayColors.FontColor(tFile.RepStatus);

    public IBrush BgBrush => new SolidColorBrush(bgColor);
    public IBrush FgBrush => new SolidColorBrush(fgColor);

    private static string SetCell(string txt, RvFile tRomTable, FileStatus dat, FileStatus file, FileStatus verified)
    {
        string flags = "";
        if (dat != 0 && tRomTable.FileStatusIs(dat)) flags += "D";
        if (file != 0 && tRomTable.FileStatusIs(file)) flags += "F";
        if (verified != 0 && tRomTable.FileStatusIs(verified)) flags += "V";

        if (!string.IsNullOrEmpty(flags)) flags = " (" + flags + ")";
        return txt + flags;
    }
}
