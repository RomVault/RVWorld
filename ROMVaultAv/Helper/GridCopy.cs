using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using RomVaultAv.Models;
using RomVaultCore.RvDB;
using RVUtils;
using System;
using System.Diagnostics;

namespace RomVaultAv.Helper;

internal static class GridCopy
{
    public static async void OnCellPointerPressed(object? sender, DataGridCellPointerPressedEventArgs e)
    {
        var press = e.PointerPressedEventArgs;
        if (press.KeyModifiers != KeyModifiers.None || press.ClickCount != 1 ||
            press.GetCurrentPoint(e.Cell).Properties.PointerUpdateKind != PointerUpdateKind.RightButtonPressed)
            return;

        string? text = (e.Row.DataContext, e.Column.Tag) switch
        {
            (GameNode game, "Paths") => $"{game.gFile.Name}\n{game.gFile.FullName}\n{game.gFile.Dat?.GetData(RvDat.DatData.DatRootFullName)}\n",
            (GameNode game, "Summary") => $"Name : {game.gName}\nDesc : {game.gDescription}\n",
            (RomNode rom, "Summary") => RomSummary(rom),
            (RomNode rom, "Size") => rom.tFile.Size?.ToRvString(),
            (RomNode rom, "CRC32") => rom.tFile.CRC.ToHexString(),
            (RomNode rom, "SHA1") => rom.tFile.SHA1.ToHexString(),
            (RomNode rom, "MD5") => rom.tFile.MD5.ToHexString(),
            (RomNode rom, "AltSize") => rom.tFile.AltSize?.ToRvString(),
            (RomNode rom, "AltCRC32") => rom.tFile.AltCRC.ToHexString(),
            (RomNode rom, "AltSHA1") => rom.tFile.AltSHA1.ToHexString(),
            (RomNode rom, "AltMD5") => rom.tFile.AltMD5.ToHexString(),
            _ => (e.Cell.Content as TextBlock)?.Text
        };
        if (string.IsNullOrEmpty(text) || TopLevel.GetTopLevel(e.Cell)?.Clipboard is not { } clipboard)
            return;

        try
        {
            await clipboard.SetTextAsync(text);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Unable to copy grid cell: {ex.Message}");
        }
    }

    private static string RomSummary(RomNode rom)
    {
        var file = rom.tFile;
        string text = $"Name : {rom.rName}\nSize : {file.Size?.ToRvString()}\nCRC32: {file.CRC.ToHexString()}\n";
        if (file.SHA1 != null)
            text += $"SHA1 : {file.SHA1.ToHexString()}\n";
        if (file.MD5 != null)
            text += $"MD5  : {file.MD5.ToHexString()}\n";
        return text;
    }
}
