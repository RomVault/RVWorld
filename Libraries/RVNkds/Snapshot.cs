using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;

namespace RVNkds;

// Images are NKDS Folder names. Paths in the manifest are relative to the RV tree.
public sealed record Entry(string Path, long ModifiedUtcTicks, long Size, string Sha256, string Image)
{
    public bool IsDirectory() => Image == null;

    public string Blob(string mount) => System.IO.Path.Combine(mount, "Directories", Image, Sha256);
}

public sealed record Snapshot(int Version, string Id, List<Entry> Entries)
{
    // Keep the optional display name at the front for bounded history reads.
    [JsonPropertyOrder(-1), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string Label { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string Parent { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, string> Dats { get; init; }

    public static string Hash(string path, CancellationToken cancellation = default)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
            256 * 1024, FileOptions.SequentialScan);
        return Convert.ToHexString(SHA256.HashDataAsync(stream, cancellation).AsTask().GetAwaiter().GetResult());
    }

    public static Snapshot Read(string manifest)
    {
        // Check the exact bytes parsed, without reopening or rewinding an SMB file.
        using var stream = File.OpenRead(manifest);
        using var sha = SHA256.Create();
        using var input = new CryptoStream(stream, sha, CryptoStreamMode.Read);
        var snapshot = JsonSerializer.Deserialize<Snapshot>(input);
        if (input.ReadByte() != -1 || Convert.ToHexString(sha.Hash) != Path.GetFileNameWithoutExtension(manifest))
            throw new InvalidDataException($"Manifest checksum mismatch: {manifest}");

        if (snapshot?.Version != 1 || !IsImageId(snapshot.Id) || snapshot.Entries == null)
            throw new InvalidDataException("Invalid or unsupported NKDS snapshot.");
        if (snapshot.Parent != null && (!Revision.IsManifest(snapshot.Parent) ||
            Path.GetExtension(snapshot.Parent) != ".json"))
            throw new InvalidDataException("Invalid parent snapshot name.");

        // Require a parent-first tree. Reject aliases before creating any files.
        var paths = new Dictionary<string, bool>(StringComparer.Ordinal) { [""] = true };
        foreach (var e in snapshot.Entries)
        {
            if (string.IsNullOrEmpty(e?.Path) || e.Path.Contains('\\') || e.Path.Contains('\0') ||
                e.Path.Split('/').Any(part => part is "" or "." or "..") ||
                !paths.TryGetValue(NkdsPaths.Parent(e.Path), out bool directory) || !directory ||
                !paths.TryAdd(e.Path, e.IsDirectory()))
                throw new InvalidDataException($"Invalid snapshot path: {e?.Path}");

            bool valid = e.IsDirectory()
                ? e.Sha256 == null && e.Size == 0
                : IsImageId(e.Image) && e.Size >= 0 &&
                  e.Sha256?.Length == 64 && e.Sha256.All(char.IsAsciiHexDigitUpper);
            if (!valid || e.ModifiedUtcTicks < 0 || e.ModifiedUtcTicks > DateTime.MaxValue.Ticks)
                throw new InvalidDataException($"Invalid snapshot entry: {e.Path}");
        }
        return snapshot;
    }

    private static bool IsImageId(string value) => value?.Length == 32 && Guid.TryParseExact(value, "N", out _);

    public static Snapshot ReadPublished(string manifest, string mount)
    {
        if (Path.GetExtension(manifest) != ".json")
            throw new InvalidDataException("Verify the pending snapshot before using it as a base.");
        var snapshot = Snapshot.Read(manifest);
        snapshot.CheckMounted(manifest, mount);
        return snapshot;
    }

    public void CheckMounted(string manifest, string mount, CancellationToken cancellation = default)
    {
        string embedded = Path.Combine(mount, "Directories", Id, Path.GetFileNameWithoutExtension(manifest) + ".pending");
        if (Hash(embedded, cancellation) != Path.GetFileNameWithoutExtension(manifest))
            throw new InvalidDataException("Mounted manifest checksum mismatch.");
    }

    public string Verify(string manifest, string mount, NkdsJob job = null)
    {
        job ??= new NkdsJob();
        job.Cancellation.ThrowIfCancellationRequested();
        CheckMounted(manifest, mount, job.Cancellation);
        var verified = new HashSet<(string, string, long)>();
        long bytes = 0;
        foreach (var e in Entries)
        {
            if (e.IsDirectory() || !verified.Add((e.Image, e.Sha256, e.Size)))
                continue;
            job.Progress("Verifying", verified.Count, bytes, e.Path);
            Check(e, e.Blob(mount), job.Cancellation);
            bytes += e.Size;
        }

        job.Cancellation.ThrowIfCancellationRequested();
        if (Path.GetExtension(manifest) == ".pending")
        {
            if (Hash(manifest, job.Cancellation) != Path.GetFileNameWithoutExtension(manifest))
                throw new InvalidDataException("Manifest changed during verification.");
            string published = Path.ChangeExtension(manifest, ".json");
            job.Cancellation.ThrowIfCancellationRequested();
            File.Move(manifest, published);
            manifest = published;
            job.Report(published);
        }
        job.Report($"Verified {verified.Count} unique files across {Entries.Count} entries.");
        return manifest;
    }

    internal static void Check(Entry e, string path, CancellationToken cancellation)
    {
        if (new FileInfo(path).Length != e.Size || Hash(path, cancellation) != e.Sha256)
            throw new InvalidDataException($"Content mismatch for {e.Path} at {path}");
    }

    // Keep parent directories and original paths. Unrelated shards need not
    // be available when recovering one set or file from a trusted manifest.
    public Snapshot Select(string path)
    {
        path = NkdsPaths.Key(path);
        if (!Entries.Any(e => e.Path == path))
            throw new InvalidDataException($"No such snapshot entry: {path}");
        string prefix = path + "/";
        return this with
        {
            Entries = Entries.FindAll(e => e.Path == path ||
                e.Path.StartsWith(prefix, StringComparison.Ordinal) ||
                (e.IsDirectory() && path.StartsWith(e.Path + "/", StringComparison.Ordinal)))
        };
    }

    public void Restore(string mount, string destination, bool checkout = false, NkdsJob job = null)
    {
        job ??= new NkdsJob();
        job.Cancellation.ThrowIfCancellationRequested();
        mount = Path.GetFullPath(mount);
        destination = Path.TrimEndingDirectorySeparator(Path.GetFullPath(destination));
        if (Path.Exists(destination))
            throw new IOException($"Destination must be new: {destination}");
        NkdsPaths.CheckDestination(Entries);

        string temp = destination + ".partial-" + Guid.NewGuid().ToString("N");
        job.Report($"Restoring through {temp}");
        Directory.CreateDirectory(temp);
        int count = 0;
        long bytes = 0;
        foreach (var e in Entries)
        {
            job.Progress(checkout ? "Linking" : "Restoring", count++, bytes, e.Path);
            bytes += e.Size;
            string path = Path.Combine(temp, e.Path.Replace('/', Path.DirectorySeparatorChar));
            if (e.IsDirectory())
            {
                if (Path.Exists(path))
                    throw new IOException($"Directory name collision: {e.Path}");
                Directory.CreateDirectory(path);
            }
            else if (checkout)
            {
                string blob = e.Blob(mount);
                if (new FileInfo(blob).Length != e.Size)
                    throw new InvalidDataException($"Mounted file size changed: {e.Path}");
                try
                {
                    File.CreateSymbolicLink(path, blob);
                    if (!NkdsPaths.Same(new FileInfo(path).LinkTarget, blob))
                        throw new IOException($"Could not confirm the link for {e.Path}.");
                }
                catch (Exception ex) when (OperatingSystem.IsWindows() && ex is IOException or UnauthorizedAccessException)
                {
                    throw new IOException($"Cannot create the link for {e.Path}. Use a local folder with symbolic link permission or choose Restore files. {ex.Message}", ex);
                }
            }
            else
            {
                using (var source = File.OpenRead(e.Blob(mount)))
                using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
                {
                    source.CopyToAsync(file, job.Cancellation).GetAwaiter().GetResult();
                    file.Flush(true);
                }
                Check(e, path, job.Cancellation);
                File.SetLastWriteTimeUtc(path, new DateTime(e.ModifiedUtcTicks, DateTimeKind.Utc));
            }
        }
        for (int i = Entries.Count - 1; i >= 0; i--)
            if (Entries[i].IsDirectory())
                Directory.SetLastWriteTimeUtc(Path.Combine(temp, Entries[i].Path.Replace('/', Path.DirectorySeparatorChar)),
                    new DateTime(Entries[i].ModifiedUtcTicks, DateTimeKind.Utc));
        job.Cancellation.ThrowIfCancellationRequested();
        Directory.Move(temp, destination);
    }
}
