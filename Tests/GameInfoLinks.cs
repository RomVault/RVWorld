#:project ../ROMVaultAv/RomVaultAv.csproj
#:property PublishAot=false

// dotnet run --file Tests/GameInfoLinks.cs
using DATReader.DatStore;
using RomVaultAv.ViewModels;
using RomVaultCore;
using RomVaultCore.RvDB;
using RomVaultCore.Storage.Dat;

Settings.rvSettings = Settings.SetDefaults(out _);
RepairStatus.InitStatusCheck();
var info = new GameInfoViewModel();
var game = new DatGame
{
    Id = "1234", Serial = "SLUS-00001", Category = ["Games"], Version = "1.02", Description = "¤"
};

void Show(string homepage)
{
    info.Set(new RvFile(FileType.Zip)
    {
        Name = "Example.zip",
        Dat = new RvDat(new DatImportDat { datHeader = new DatHeader { Homepage = homepage, Id = "23" } }),
        Game = new RvGame(game)
    });
}

Show("redump.info");
if (info.SerialGameId != game.Serial || info.Version != "1.02" || info.Category != "Games" ||
    info.Description != "Example" || info.NameLink?.Target.AbsoluteUri != "https://redump.info/disc/1234")
    throw new Exception("Redump serial or disc link is missing.");

game.Serial = null;
game.GameId = "ABC";
game.CloneOfId = "12";
Show("No-Intro");
if (info.SerialGameId != "ABC" ||
    info.NameLink?.Target.AbsoluteUri != "https://datomatic.no-intro.org/index.php?page=show_record&s=23&n=1234" ||
    info.CloneLink?.Target.AbsoluteUri != "https://datomatic.no-intro.org/index.php?page=show_record&s=23&n=12")
    throw new Exception("Incorrect No-Intro metadata.");

Show("Other");
if (info.Name != "Example.zip (ID: 1234)" || info.NameLink != null || info.CloneLink != null)
    throw new Exception("Unexpected external link.");

game.Id = null;
Show("redump.org");
if (info.NameLink?.Target.AbsoluteUri != "https://www.romvault.com/redump.html")
    throw new Exception("Missing legacy Redump notice.");

info.Set(new RvFile(FileType.Dir) { Name = "Directory" });
if (info.NameLink != null || info.SerialGameId != "" || info.Category != "" || info.Version != "")
    throw new Exception("Stale metadata on directory.");
Console.WriteLine("Game metadata and links passed.");
