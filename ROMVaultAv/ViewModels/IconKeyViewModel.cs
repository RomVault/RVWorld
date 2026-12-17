using Avalonia.Media.Imaging;
using RomVaultAv.Helper;
using RomVaultCore;
using System.Collections.Generic;

namespace RomVaultAv.ViewModels;

public class IconKeyViewModel : ViewModelBase
{
    public IconKeyViewModel()
    {
        Sections = new List<IconKeySection>
        {
            new("Basic Statuses", new[]
            {
                RepStatus.Correct,
                RepStatus.CorrectMIA,
                RepStatus.Missing,
                RepStatus.MissingNew,
                RepStatus.MissingMIA,
                RepStatus.Unknown,
                RepStatus.UnNeeded,
                RepStatus.NotCollected,
                RepStatus.InToSort,
                RepStatus.Ignore,
            }),
            new("Fix Statuses", new[]
            {
                RepStatus.CanBeFixed,
                RepStatus.CanBeFixedMIA,
                RepStatus.NeededForFix,
                RepStatus.Rename,
                RepStatus.MoveToSort,
                RepStatus.Incomplete,
                RepStatus.Delete,
            }),
            new("Problem Statuses", new[]
            {
                RepStatus.Corrupt,
                RepStatus.UnScanned,
            }),
        };
    }

    public IReadOnlyList<IconKeySection> Sections { get; }

    public static string GetDescription(RepStatus status) => status switch
    {
        RepStatus.Missing => "This ROM is missing.",
        RepStatus.MissingNew => "This ROM is new and has not been reported found yet. (DatVault members only feature.)",
        RepStatus.MissingMIA => "This ROM is known to be private or missing in action (MIA).",
        RepStatus.Correct => "This ROM is Correct.",
        RepStatus.CorrectMIA => "The ROM was known to be MIA (Missing In Action), but you found it. (Good Job!)",
        RepStatus.NotCollected => "The ROM is not collected here because it belongs in the parent or primary deduped set.",
        RepStatus.UnNeeded => "The ROM is not needed here because it belongs in the parent or primary deduped set.",
        RepStatus.Unknown => "The ROM is not needed here. Use 'Find Fixes' to see what should be done with the ROM.",
        RepStatus.InToSort => "The ROM is in a ToSort directory.",
        RepStatus.Corrupt => "This file is corrupt.",
        RepStatus.UnScanned => "The file could not be scanned. The file could be locked or have incompatible permissions.",
        RepStatus.Ignore => "The file matches an ignore rule.",
        RepStatus.CanBeFixed => "The ROM is missing here, but it's available elsewhere. The ROM will be fixed.",
        RepStatus.CanBeFixedMIA => "The MIA ROM is missing here, but it's available elsewhere. The ROM will be fixed.",
        RepStatus.MoveToSort => "The ROM is not needed here, but a copy isn't located elsewhere. The ROM will be moved to the Primary ToSort.",
        RepStatus.Delete => "The ROM is not needed here, but a copy is located elsewhere. The ROM will be deleted.",
        RepStatus.NeededForFix => "The ROM is not needed here, but it's needed elsewhere. The ROM will be moved.",
        RepStatus.Rename => "The ROM is needed here, but has the incorrect name. The ROM will be renamed.",
        RepStatus.Incomplete => "This is a ROM that could be fixed, but will not be because it is part of an incomplete set.",
        _ => ""
    };
}

public class IconKeySection
{
    public IconKeySection(string header, IEnumerable<RepStatus> statuses)
    {
        Header = header;
        List<IconKeyItem> items = new();
        foreach (RepStatus status in statuses)
            items.Add(new IconKeyItem(status));
        Items = items;
    }

    public string Header { get; }
    public IReadOnlyList<IconKeyItem> Items { get; }
}

public class IconKeyItem
{
    public IconKeyItem(RepStatus status)
    {
        Status = status;
        Icon = AssetsHelper.GetBitmap("G_" + status);
        Description = IconKeyViewModel.GetDescription(status);
    }

    public RepStatus Status { get; }
    public Bitmap? Icon { get; }
    public string Description { get; }
}
