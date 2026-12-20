using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace RVNkds;

public sealed record HealthIssue(string Manifest, string Label, string Set, string Example, string Error,
    int Count, string Image = null, string Sha256 = null)
{
    public string Summary => $"{Label} [{Manifest[..12]}] · {Set} · {Count:N0} affected · {Example} · {Error}" +
        (Sha256 == null ? "" : $" · Object {Sha256[..12]}");
}

public sealed record HealthReport(DateTime StartedUtc, DateTime CompletedUtc, string[] Manifests,
    int Objects, int Resumed, long Bytes, HealthIssue[] Issues)
{
    public bool Healthy => Issues.Length == 0;
}

// Keep the report and restart position in the local RV profile, outside the archive.
public sealed class ArchiveHealth
{
    private readonly string _store;
    private readonly string _view;
    private readonly string _state;
    public string ReportPath => _state + ".json";

    public ArchiveHealth(string store, string view, string profile)
    {
        _store = Path.TrimEndingDirectorySeparator(Path.GetFullPath(store));
        _view = Path.TrimEndingDirectorySeparator(Path.GetFullPath(view));
        string id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(_store)));
        _state = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(profile)), "NkdsHealth", id);
        if (_state.StartsWith(Path.Join(_store, "/"), StringComparison.Ordinal) ||
            _state.StartsWith(Path.Join(_view, "/"), StringComparison.Ordinal))
            throw new IOException("Run the health check from an RV profile outside the datastore and mount.");
    }

    public HealthReport LastReport() => File.Exists(ReportPath)
        ? JsonSerializer.Deserialize<HealthReport>(File.ReadAllText(ReportPath)) : null;

    private string[] Inventory() => Directory.EnumerateFiles(_store, "*.json")
        .Select(Path.GetFileName).Where(Revision.IsManifest).Order(StringComparer.Ordinal).ToArray();

    // The FUSE timestamp alone may not change when a backing shard is replaced.
    private string Shards() => string.Join("\n", new DirectoryInfo(_store).EnumerateFiles("*.nkds")
        .OrderBy(f => f.Name, StringComparer.Ordinal).Select(f => $"{f.Name}/{f.Length}/{f.LastWriteTimeUtc.Ticks}"));

    public HealthReport Check(NkdsJob job, bool fresh = false)
    {
        DateTime started = DateTime.UtcNow;
        job.Cancellation.ThrowIfCancellationRequested();
        RequireMount();
        Directory.CreateDirectory(Path.GetDirectoryName(_state));
        string[] names = Inventory();
        string shards = Shards();
        using var progress = new HealthCheckpoint(_state + ".progress",
            _store + "\0" + _view + "\0" + string.Join("/", names) + "\0" + shards, fresh);

        var issues = new Dictionary<(string, string), HealthIssue>();
        var objects = new Dictionary<(string, string, long), string>();
        int resumed = 0;
        long bytes = 0;
        string[] expected = LastReport()?.Manifests ?? [];
        if (names.Length == 0 && expected.Length == 0)
            throw new IOException("No published snapshots found. Check the datastore and verify your first save.");
        foreach (var missing in expected.Except(names))
            issues.Add((missing, ""), new(missing, "Missing snapshot", "Manifest", missing, "Missing from the datastore.", 1));

        foreach (string name in names)
        {
            job.Cancellation.ThrowIfCancellationRequested();
            string path = Path.Join(_store, name);
            job.Report($"Checking {name[..12]} · {objects.Count:N0} distinct objects · {resumed:N0} resumed");
            Snapshot snapshot;
            try
            {
                if (new FileInfo(path).LinkTarget != null)
                    throw new InvalidDataException("Unexpected manifest link.");
                snapshot = Snapshot.Read(path);
            }
            catch (Exception ex) when (ReadFailure(ex))
            {
                issues.Add((name, ""), new(name, "Unreadable snapshot", "Manifest", name, ex.Message, 1));
                continue;
            }

            string title = string.IsNullOrEmpty(snapshot.Label) ? "Snapshot" : snapshot.Label;
            try { snapshot.CheckMounted(path, _view, job.Cancellation); }
            catch (Exception ex) when (ReadFailure(ex))
            {
                RequireMount();
                issues.Add((name, ""), new(name, title, "Embedded manifest", name, ex.Message, 1));
            }

            foreach (var entry in snapshot.Entries)
            {
                job.Cancellation.ThrowIfCancellationRequested();
                if (entry.IsDirectory())
                    continue;

                var key = (entry.Image, entry.Sha256, entry.Size);
                if (!objects.TryGetValue(key, out string error))
                {
                    job.Progress("Checking archive", objects.Count, bytes, entry.Path);
                    try
                    {
                        if (progress.Check(entry, _view, job))
                            resumed++;
                        bytes = checked(bytes + entry.Size);
                    }
                    catch (Exception ex) when (ReadFailure(ex))
                    {
                        RequireMount();
                        error = ex.Message;
                    }
                    objects.Add(key, error);
                }
                if (error == null)
                    continue;

                // One row per affected set and revision, even for a missing batch.
                int slash = entry.Path.IndexOf('/');
                string set = slash < 0 ? entry.Path : entry.Path[..slash];
                if (issues.TryGetValue((name, set), out var prior))
                    issues[(name, set)] = prior with { Count = prior.Count + 1 };
                else
                    issues.Add((name, set), new(name, title, set, entry.Path, error, 1, entry.Image, entry.Sha256));
            }
        }

        job.Cancellation.ThrowIfCancellationRequested();
        RequireMount();
        if (!names.SequenceEqual(Inventory()) || shards != Shards())
            throw new IOException("The datastore changed during the check. Run it again.");
        var report = new HealthReport(started, DateTime.UtcNow, expected.Union(names).ToArray(),
            objects.Count, resumed, bytes, issues.Values.ToArray());
        string temp = _state + "." + Guid.NewGuid().ToString("N") + ".tmp";
        using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write))
        {
            JsonSerializer.Serialize(output, report);
            output.Flush(true);
        }
        File.Move(temp, ReportPath, true);
        progress.Complete();
        return report;
    }

    private static bool ReadFailure(Exception ex) =>
        ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException;

    private void RequireMount()
    {
        if (!MountSession.Available(_view))
            throw new IOException("NKDS disconnected. Reconnect the read-only mount and resume the check.");
    }
}
