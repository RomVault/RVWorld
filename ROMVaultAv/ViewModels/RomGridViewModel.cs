using CommunityToolkit.Mvvm.ComponentModel;
using RomVaultAv.Models;
using RomVaultCore;
using RomVaultCore.RvDB;
using System.Collections.Generic;

namespace RomVaultAv.ViewModels;

public partial class RomGridViewModel : ViewModelBase
{

    [ObservableProperty]
    public partial bool HasAltValues { get; set; }

    [ObservableProperty]
    public partial bool HasMergeValues { get; set; }

    [ObservableProperty]
    public partial bool HasStatusValues { get; set; }

    [ObservableProperty]
    public partial bool HasFileModDateValues { get; set; }

    /// <summary>
    /// Rows shown in the DataGrid.
    /// </summary>
    public BulkObservableCollection<RomNode> Roms { get; } = new();

    public RomGridViewModel()
    {
    }


    public void Set(RvFile tGame)
    {
        var loaded = new List<RomNode>();

        AddDir(tGame, "", ref loaded);

        Roms.Reset(loaded);
    }


    bool showAlt = false;
    bool showMerge = false;
    bool showStatus = false;
    bool showFileModDate = false;


    private void AddDir(RvFile tGame, string pathAdd, ref List<RomNode> fileList)
    {
        if (tGame == null)
            return;

        try
        {
            showAlt = false;
            showMerge = false;
            showStatus = false;
            showFileModDate = false;

            for (int l = 0; l < tGame.ChildCount; l++)
            {
                RvFile tBase = tGame.Child(l);

                RvFile tFile = tBase;
                if (tFile.IsFile)
                {
                    AddRom(tFile, pathAdd, ref fileList);
                }

                if (tGame.Dat == null)
                {
                    continue;
                }

                RvFile tDir = tBase;
                if (!tDir.IsDirectory)
                {
                    continue;
                }

                if (tDir.Game == null)
                {
                    AddDir(tDir, pathAdd + tDir.Name + "/", ref fileList);
                }
            }
            HasAltValues = showAlt;
            HasMergeValues = showMerge;
            HasStatusValues = showStatus;
            HasFileModDateValues = showFileModDate;
        }
        catch { }
    }


    private void AddRom(RvFile tFile, string pathAdd, ref List<RomNode> fileList)
    {
        try
        {

            if (tFile.DatStatus != DatStatus.InDatMerged || tFile.RepStatus != RepStatus.NotCollected || Settings.rvSettings.chkBoxShowMerged)
            {
                tFile.UiDisplayName = pathAdd + tFile.Name;
                fileList.Add(new RomNode(tFile));

                if (!showMerge)
                    showMerge = !string.IsNullOrWhiteSpace(tFile.Merge);

                if (!showAlt)
                    showAlt = (tFile.AltSize != null) || (tFile.AltCRC != null) || (tFile.AltSHA1 != null) || (tFile.AltMD5 != null);

                if (!showStatus)
                    showStatus = !string.IsNullOrWhiteSpace(tFile.Status);

                if (!showFileModDate)
                    showFileModDate =
                        (tFile.FileModTimeStamp != 0) &&
                        (tFile.FileModTimeStamp != long.MinValue) &&
                        (tFile.FileModTimeStamp != Compress.StructuredZip.StructuredZip.TrrntzipDateTime) &&
                        (tFile.FileModTimeStamp != Compress.StructuredZip.StructuredZip.TrrntzipDosDateTime);
            }
        }
        catch { }
    }
}
