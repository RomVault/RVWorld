using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace RVNkds;

public sealed class Pack
{
    private const long BatchLimit = 4L * 1024 * 1024 * 1024;

    // A batch may cross its limit by one whole file. Existing checkout links
    // never go through staging. The manifest is written after the last batch.
    public static long EstimateScratch(string root, NkdsJob job)
    {
        CheckDirectory(root);
        long staged = 0, largest = 0, metadata = 1024;
        int count = 0;
        foreach (var item in Walk(new DirectoryInfo(root)))
        {
            job.Progress("Estimating scratch", count++, staged, item.FullName);
            // Allow for JSON escaping, object identifiers, timestamps and sizes.
            metadata = checked(metadata + 256 + 6L * Path.GetRelativePath(root, item.FullName).Length);
            if (item is FileInfo file && !file.Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                staged = checked(staged + file.Length);
                largest = Math.Max(largest, file.Length);
            }
        }
        return Math.Max(metadata, Math.Min(staged, checked(BatchLimit + largest)));
    }

    private readonly Dictionary<string, Entry> _stored = new();
    private readonly byte[] _buffer = new byte[1024 * 1024];
    private readonly List<Entry> _entries = new();
    private readonly Dictionary<string, Entry> _original = new();
    private readonly string _mount;
    private readonly string _parent;

    private readonly NkdsJob _job;

    public static string Create(string root, string store, string manifest = null, string mount = null,
        string label = null, NkdsJob job = null, bool skipUnchanged = false)
    {
        store = Path.TrimEndingDirectorySeparator(Path.GetFullPath(store));
        if (manifest != null)
        {
            // Reused objects are dependencies of this store for every future restore.
            if (Path.GetDirectoryName(Path.GetFullPath(manifest)) != store || new FileInfo(manifest).LinkTarget != null)
                throw new IOException("Choose a verified base manifest from the destination datastore.");
        }
        return new Pack(manifest, mount, job ?? new NkdsJob()).Write(root, store, label, skipUnchanged && manifest != null);
    }

    private Pack(string manifest, string mount, NkdsJob job)
    {
        _job = job;
        if (manifest == null)
            return;
        _mount = Path.GetFullPath(mount);
        _parent = Path.GetFileName(manifest);
        var previous = Snapshot.ReadPublished(manifest, _mount);
        foreach (var e in previous.Entries)
        {
            _original.Add(e.Path, e);
            if (e.IsDirectory())
                continue;
            _stored.TryAdd(e.Sha256, e);
        }
    }

    // All batches in one revision share NKDS blocks. A later revision never opens
    // this set for writing, even if the previous writer failed or lost its share.
    private string Write(string root, string store, string label, bool skipUnchanged)
    {
        root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        _job.Cancellation.ThrowIfCancellationRequested();
        if (_job.ScratchDirectory != null)
            CheckDirectory(_job.ScratchDirectory);
        using var scratch = new Scratch(_job.ScratchDirectory);
        CheckDirectory(root);
        CheckDirectory(store);
        CheckDirectory(scratch.Path);
        if (Under(root, store) || Under(store, root) || Under(root, scratch.Path) || Under(store, scratch.Path))
            throw new IOException("Keep source, datastore and scratch space separate.");

        string id = Guid.NewGuid().ToString("N");
        string set = Path.Combine(store, id + ".nkds");
        _job.Report($"Writing new set {set}");
        var batch = scratch.Batch();
        long bytes = 0;
        long logicalBytes = 0;
        long newBytes = 0;
        int count = 0;
        foreach (var item in Walk(new DirectoryInfo(root)))
        {
            string path = Path.GetRelativePath(root, item.FullName);
            _job.Progress("Packing", _entries.Count, logicalBytes, path);
            if (path.Contains('\\') || path.Contains('\uFFFD'))
                throw new IOException($"Unsupported path: {path}");

            if (item is DirectoryInfo)
            {
                _entries.Add(new Entry(path, item.LastWriteTimeUtc.Ticks, 0, null, null));
                continue;
            }

            var file = (FileInfo)item;
            var entry = LinkedEntry(file, path) ?? Stage(file, path, batch);
            _entries.Add(entry);
            logicalBytes += entry.Size;
            if (_stored.TryAdd(entry.Sha256, entry))
            {
                newBytes += entry.Size;
                bytes += entry.Size;
                count++;
            }
            if (bytes >= BatchLimit || count >= 4096)
            {
                Import(set, batch);
                batch = scratch.Batch();
                bytes = 0;
                count = 0;
            }
        }
        if (count > 0)
            Import(set, batch);
        CheckTree(root);

        // A repair may have touched only ToSort. Compare paths and metadata too,
        // since a rename or removal can be a real revision with zero new bytes.
        if (skipUnchanged && _entries.Count == _original.Count &&
            _entries.TrueForAll(e => _original.TryGetValue(e.Path, out var old) && e == old))
            return null;

        // A separate image makes the manifest recoverable from the VFS alone.
        var metadata = Directory.CreateDirectory(Path.Combine(scratch.Path, id));
        string json = Path.Combine(metadata.FullName, "manifest");
        using (var stream = File.Create(json))
            JsonSerializer.Serialize(stream, new Snapshot(1, id, _entries)
            {
                Label = label, Parent = _parent, Dats = _job.DatVersions?.Invoke()
            });
        string name = Snapshot.Hash(json, _job.Cancellation) + ".pending";
        string pending = Path.Combine(store, name);
        string embedded = Path.Combine(metadata.FullName, name);
        File.Move(json, embedded);
        Import(set, metadata, false);
        SavePending(embedded, pending);
        _job.Report($"{logicalBytes:N0} logical bytes, {newBytes:N0} new bytes before NKDS block deduplication.");
        _job.Report($"Remount the datastore and verify {pending}");
        return pending;
    }

    // History must never see a partially copied manifest after a disconnect.
    private void SavePending(string source, string pending)
    {
        string temp = pending + "." + Guid.NewGuid().ToString("N") + ".tmp";
        using (var input = File.OpenRead(source))
        using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write))
        {
            input.CopyToAsync(output, _job.Cancellation).GetAwaiter().GetResult();
            output.Flush(true);
        }
        if (Snapshot.Hash(temp, _job.Cancellation) != Path.GetFileNameWithoutExtension(pending))
            throw new InvalidDataException($"Datastore manifest failed readback: {temp}");
        _job.Cancellation.ThrowIfCancellationRequested();
        File.Move(temp, pending);
    }

    private void CheckTree(string root)
    {
        var expected = new Dictionary<string, Entry>(_entries.Count);
        foreach (var e in _entries)
            expected.Add(e.Path, e);
        foreach (var item in Walk(new DirectoryInfo(root)))
        {
            string path = Path.GetRelativePath(root, item.FullName);
            _job.Progress("Checking source", _entries.Count - expected.Count, 0, path);
            if (!expected.Remove(path, out var e) || e.IsDirectory() != (item is DirectoryInfo))
                throw new IOException($"Tree changed while packing: {path}");
            bool changed = item is FileInfo file && LinkedEntry(file, path) is Entry linked
                ? linked != e
                : e.ModifiedUtcTicks != item.LastWriteTimeUtc.Ticks || item is FileInfo f && f.Length != e.Size;
            if (changed)
                throw new IOException($"Tree changed while packing: {path}");
        }
        if (expected.Count != 0)
            throw new IOException("Files disappeared while packing.");
    }

    private static bool Under(string parent, string path) =>
        path == parent || path.StartsWith(Path.Join(parent, "/"), StringComparison.Ordinal);

    internal static void CheckDirectory(string path)
    {
        for (var dir = new DirectoryInfo(path); dir != null; dir = dir.Parent)
            if (!dir.Exists || dir.LinkTarget != null)
                throw new IOException($"Expected an existing directory without links: {dir.FullName}");
    }

    private static IEnumerable<FileSystemInfo> Walk(DirectoryInfo dir)
    {
        foreach (var item in dir.EnumerateFileSystemInfos())
        {
            if (item is DirectoryInfo && item.Attributes.HasFlag(FileAttributes.ReparsePoint))
                throw new IOException($"Cannot archive a directory link: {item.FullName}");
            yield return item;
            if (item is DirectoryInfo child)
                foreach (var descendant in Walk(child))
                    yield return descendant;
        }
    }

    private Entry LinkedEntry(FileInfo file, string path)
    {
        if (!file.Attributes.HasFlag(FileAttributes.ReparsePoint))
            return null;

        string target = file.LinkTarget;
        if (_mount == null || !_stored.TryGetValue(Path.GetFileName(target), out var blob) ||
            blob.Blob(_mount) != target || new FileInfo(target).Length != blob.Size)
            throw new IOException($"Link outside the mounted base snapshot: {path}");

        if (_original.TryGetValue(path, out var original) && original.Sha256 == blob.Sha256)
            return original;
        return blob with { Path = path };
    }

    private Entry Stage(FileInfo file, string path, DirectoryInfo batch)
    {
        string temporary = Path.Combine(batch.FullName, "incoming");
        long modified = file.LastWriteTimeUtc.Ticks;
        long size = file.Length;
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using (var source = file.OpenRead())
        using (var output = File.Create(temporary))
        {
            int read;
            while ((read = source.Read(_buffer)) > 0)
            {
                _job.Cancellation.ThrowIfCancellationRequested();
                hash.AppendData(_buffer, 0, read);
                output.Write(_buffer, 0, read);
            }
            file.Refresh();
            if (output.Length != size || file.Length != size || modified != file.LastWriteTimeUtc.Ticks)
                throw new IOException($"File changed while packing: {file.FullName}");
        }

        string digest = Convert.ToHexString(hash.GetHashAndReset());
        if (_stored.TryGetValue(digest, out var existing))
        {
            File.Delete(temporary);
            return existing with { Path = path, ModifiedUtcTicks = modified };
        }
        File.Move(temporary, Path.Combine(batch.FullName, digest));
        return new Entry(path, modified, size, digest, batch.Name);
    }

    private void Import(string set, DirectoryInfo batch, bool release = true)
    {
        // Let a running adddir finish its batch before observing cancellation.
        _job.Cancellation.ThrowIfCancellationRequested();
        _job.Report(release ? "Writing a new batch to NKDS" : "Saving the recovery manifest");
        using var process = Process.Start(new ProcessStartInfo(_job.Executable)
        {
            UseShellExecute = false,
            ArgumentList = { "adddir", "--datastore", set, batch.FullName }
        });
        process.WaitForExit();
        if (process.ExitCode != 0)
            throw new IOException($"nkds adddir failed (exit {process.ExitCode}) for {set}");
        if (release)
            batch.Delete(true);
    }

    private sealed class Scratch : IDisposable
    {
        private readonly DirectoryInfo _root;
        public Scratch(string parent)
        {
            _root = parent == null
                ? Directory.CreateTempSubdirectory("rv-nkds-")
                : new DirectoryInfo(parent).CreateSubdirectory("rv-nkds-" + Guid.NewGuid().ToString("N"));
        }

        public string Path => _root.FullName;
        public DirectoryInfo Batch() => _root.CreateSubdirectory(Guid.NewGuid().ToString("N"));
        public void Dispose() => _root.Delete(true);
    }
}
