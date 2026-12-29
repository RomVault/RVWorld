using Compress.StructuredZip;
using RomVaultCore.RvDB;

namespace RomVaultAv.Helper;

internal static class GameTypeIcons
{
    public static (string? Dat, string? Actual) GetNames(RvFile file)
    {
        string? dat = file.DatStatus != DatStatus.NotInDat && file.DatStatus != DatStatus.InToSort
            ? GetBitmapFromType(file.FileType, file.ZipDatStruct)
            : null;
        string? actual = file.GotStatus != GotStatus.NotGot
            ? GetBitmapFromType(file.FileType, file.ZipStruct)
            : null;
        return (dat, actual);
    }

    private static string? GetBitmapFromType(FileType ft, ZipStructure zs)
    {
        switch (ft)
        {
            case FileType.Zip:
                if (zs == ZipStructure.None) { return "Zip"; }
                if (zs == ZipStructure.ZipTrrnt) { return "ZipTrrnt"; }
                if (zs == ZipStructure.ZipTDC) { return "ZipTDC"; }
                if (zs == ZipStructure.ZipZSTD) { return "ZipZSTD"; }
                if (zs == ZipStructure.ZipDTD) { return "ZipDTD"; }
                if (zs == ZipStructure.ZipDTZ) { return "ZipDTZ"; }
                return null;
            case FileType.SevenZip:
                if (zs == ZipStructure.None) { return "SevenZip"; }
                if (zs == ZipStructure.SevenZipTrrnt) { return "SevenZipTrrnt"; }
                if (zs == ZipStructure.SevenZipSLZMA) { return "SevenZipSLZMA"; }
                if (zs == ZipStructure.SevenZipNLZMA) { return "SevenZipNLZMA"; }
                if (zs == ZipStructure.SevenZipSZSTD) { return "SevenZipSZSTD"; }
                if (zs == ZipStructure.SevenZipNZSTD) { return "SevenZipNZSTD"; }
                return null;
            case FileType.Dir:
                return "Dir";
        }
        return null;
    }
}
