using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace RVNkds;

// History is a directory listing, never proof of integrity. Re-read and
// validate the complete manifest before using any of its paths or hashes.
public sealed record Revision(string FileName, DateTime Modified, string Label)
{
    public bool Pending => FileName.EndsWith(".pending", StringComparison.Ordinal);
    public string Key => FileName[..12];
    public string Title => string.IsNullOrWhiteSpace(Label) ? Key : Label;
    public string State => Pending ? "Needs verification" : "Saved";
    public string Date => Modified.ToString("yyyy-MM-dd HH:mm");

    public static bool IsManifest(string name) =>
        name != null && name == Path.GetFileName(name) &&
        Path.GetExtension(name) is ".pending" or ".json" &&
        Path.GetFileNameWithoutExtension(name).Length == 64 &&
        name.Take(64).All(char.IsAsciiHexDigitUpper);

    public static List<Revision> List(string store) => List(store, out _);

    public static List<Revision> List(string store, out long storeBytes)
    {
        storeBytes = 0;
        var revisions = new List<Revision>();
        foreach (var file in new DirectoryInfo(store).EnumerateFiles())
        {
            if (file.Attributes.HasFlag(FileAttributes.ReparsePoint))
                continue;
            if (file.Extension == ".nkds")
                storeBytes += file.Length;
            else if (IsManifest(file.Name))
                revisions.Add(new Revision(file.Name, file.LastWriteTime, ReadLabel(file)));
        }
        return revisions.OrderByDescending(r => r.Modified).ToList();
    }

    private static string ReadLabel(FileInfo file)
    {
        try
        {
            using var stream = file.OpenRead();
            Span<byte> header = stackalloc byte[1024];
            int length = stream.Read(header);
            var reader = new Utf8JsonReader(header[..length], isFinalBlock: false, state: default);
            if (reader.Read() && reader.TokenType == JsonTokenType.StartObject &&
                reader.Read() && reader.TokenType == JsonTokenType.PropertyName && reader.ValueTextEquals("Label") &&
                reader.Read() && reader.TokenType == JsonTokenType.String)
                return reader.GetString();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return "Unreadable manifest";
        }
        return null;
    }
}
