#:project ../ROMVaultAv/RomVaultAv.csproj
#:package Avalonia.Headless@12.2.2
#:property PublishAot=false

// dotnet run --file Tests/GridCopy.cs
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RomVaultAv.ViewModels;
using RomVaultAv.Views;
using RomVaultCore;
using RomVaultCore.RvDB;

AppBuilder.Configure<RomVaultAv.App>().UseSkia().UseHarfBuzz()
    .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }).SetupWithoutStarting();
Settings.rvSettings = Settings.SetDefaults(out _);
RepairStatus.InitStatusCheck();
var root = new RvFile(FileType.Dir) { Name = "RomVault" };
var game = new RvFile(FileType.Zip) { Name = "Example.zip", Game = new RvGame("Example") };
root.ChildAdd(game);
var file = new RvFile(FileType.FileZip)
{
    Name = "Example.rom", Size = 123, CRC = [0x12, 0x34, 0xab, 0xcd], AltCRC = [1, 2, 3, 4]
};
file.SetDatGotStatus(DatStatus.InToSort, GotStatus.Got);
file.FileStatusSet(FileStatus.CRCFromDAT | FileStatus.AltCRCVerified | FileStatus.SizeVerified);
game.ChildAdd(file);
var games = new GameGridViewModel();
games.Set(root);
var window = new Window { Width = 1300, Height = 160, Content = new GameGridView { DataContext = games } };
window.Show();

string? ClipboardText() => window.Clipboard!.TryGetTextAsync().GetAwaiter().GetResult();

void CheckCopy(string header, string expected, RawInputModifiers modifiers = RawInputModifiers.None)
{
    Dispatcher.UIThread.RunJobs();
    var grid = window.GetVisualDescendants().OfType<DataGrid>().Single();
    var row = grid.GetVisualDescendants().OfType<DataGridRow>().First();
    var content = grid.Columns.Single(c => c.Header?.ToString() == header).GetCellContent(row)!;
    var cell = content.FindAncestorOfType<DataGridCell>()!;
    Point point = cell.TranslatePoint(new Point(8, cell.Bounds.Height / 2), window)!.Value;
    window.MouseMove(point);
    window.MouseDown(point, MouseButton.Right, modifiers);
    window.MouseUp(point, MouseButton.Right, modifiers);
    Dispatcher.UIThread.RunJobs();
    if (ClipboardText() != expected)
        throw new Exception($"Unexpected clipboard text for {header}: {ClipboardText()}");
}

void CheckSelection(string value)
{
    Dispatcher.UIThread.RunJobs();
    var text = window.GetVisualDescendants().OfType<SelectableTextBlock>().Single(t => t.Text == value);
    Point start = text.TranslatePoint(new Point(1, text.Bounds.Height / 2), window)!.Value;
    Point end = start.WithX(start.X + 28);
    window.MouseMove(start);
    window.MouseDown(start, MouseButton.Left);
    window.MouseMove(end, RawInputModifiers.LeftMouseButton);
    window.MouseUp(end, MouseButton.Left);
    window.KeyPressQwerty(PhysicalKey.C, RawInputModifiers.Control);
    window.KeyReleaseQwerty(PhysicalKey.C, RawInputModifiers.Control);
    if (!text.CanCopy || text.SelectedText == value || ClipboardText() != text.SelectedText)
        throw new Exception("Copy did not use the selected text.");
}

CheckSelection("Example.zip");
if (games.SelectedGame?.gFile != game)
    throw new Exception("Dragging in a cell did not select the game.");
CheckCopy("Game (Directory /Zip)", "Example.zip");
CheckCopy("Status", "Name : Example.zip\nDesc : Example\n");
var roms = new RomGridViewModel();
roms.Set(game);
window.Content = new RomGridView { DataContext = roms };
CheckSelection("Example.rom");
CheckCopy("CRC32", "1234abcd");
CheckCopy("AltCRC32", "01020304");
CheckCopy("Got", "Name : Example.rom\nSize : 123\nCRC32: 1234abcd\n");
CheckCopy("ROM (File)", "Example.rom");
CheckCopy("Size", "Example.rom", RawInputModifiers.Shift);

window.Content = new GameInfoView { DataContext = new GameInfoViewModel { Name = "Example.zip" } };
CheckSelection("Example.zip");
window.Content = new DatInfoView { DataContext = new DatInfoViewModel { Name = "Example.dat" } };
CheckSelection("Example.dat");
window.Close();
Console.WriteLine("Grid and selection clipboard checks passed.");
