using CommunityToolkit.Mvvm.ComponentModel;
using RomVaultCore.RvDB;
using RVIO;
using System;

namespace RomVaultAv.ViewModels;

public sealed record GameLink(string Text, Uri Target);

public partial class GameInfoViewModel : ViewModelBase
{
    [ObservableProperty]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    public partial string Description { get; set; } = "";

    [ObservableProperty]
    public partial string Manufacturer { get; set; } = "";

    [ObservableProperty]
    public partial string CloneOf { get; set; } = "";

    [ObservableProperty]
    public partial string RomOf { get; set; } = "";

    [ObservableProperty]
    public partial string Category { get; set; } = "";

    [ObservableProperty]
    public partial string SerialGameId { get; set; } = "";

    [ObservableProperty]
    public partial string Year { get; set; } = "";

    [ObservableProperty]
    public partial string Version { get; set; } = "";

    [ObservableProperty]
    public partial GameLink? NameLink { get; set; }

    [ObservableProperty]
    public partial GameLink? CloneLink { get; set; }

    public void Set(RvFile tGame)
    {
        string Data(RvGame.GameData field) => tGame.Game?.GetData(field) ?? "";

        Name = tGame.Name;
        string desc = Data(RvGame.GameData.Description);
        Description = desc == "¤" ? Path.GetFileNameWithoutExtension(tGame.Name) : desc;
        Manufacturer = Data(RvGame.GameData.Manufacturer);
        CloneOf = Data(RvGame.GameData.CloneOf);
        RomOf = Data(RvGame.GameData.RomOf);
        Category = Data(RvGame.GameData.Category);
        SerialGameId = Data(RvGame.GameData.Serial) + Data(RvGame.GameData.GameId);
        Year = Data(RvGame.GameData.Year);
        Version = Data(RvGame.GameData.Version);

        // The record ID is distinct from the serial / game ID shown above.
        string id = Data(RvGame.GameData.Id);
        string? homepage = tGame.Dat?.GetData(RvDat.DatData.HomePage);
        string datId = tGame.Dat?.GetData(RvDat.DatData.Id) ?? "";
        bool noIntro = homepage == "No-Intro" && !string.IsNullOrWhiteSpace(datId);
        NameLink = null;
        CloneLink = null;
        if (!string.IsNullOrWhiteSpace(id))
        {
            if (homepage == "redump.info")
                NameLink = new GameLink($"ID: {id}", new Uri($"https://redump.info/disc/{Uri.EscapeDataString(id)}"));
            else if (noIntro)
                NameLink = NoIntroLink(datId, id);
            else
                Name += $" (ID: {id})";
        }
        else if (homepage == "redump.org")
            NameLink = new GameLink("Obsolete", new Uri("https://www.romvault.com/redump.html"));

        string cloneId = Data(RvGame.GameData.CloneOfId);
        if (noIntro && !string.IsNullOrWhiteSpace(cloneId))
            CloneLink = NoIntroLink(datId, cloneId);
    }

    private static GameLink NoIntroLink(string datId, string id) =>
        new($"ID: {id}", new Uri(
            $"https://datomatic.no-intro.org/index.php?page=show_record&s={Uri.EscapeDataString(datId)}&n={Uri.EscapeDataString(id)}"));
}
