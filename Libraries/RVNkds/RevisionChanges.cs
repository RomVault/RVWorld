using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace RVNkds;

public static class RevisionChanges
{
    // Match exact paths. With deduplication a single hash may have many names,
    // so guessing a source path for a rename would be misleading.
    public static IEnumerable<string> Compare(Snapshot previous, Snapshot current, CancellationToken token = default)
    {
        if (previous.Dats != null && current.Dats != null)
        {
            foreach (string key in previous.Dats.Keys.Union(current.Dats.Keys).Order(StringComparer.Ordinal))
            {
                string before = previous.Dats.GetValueOrDefault(key, "absent");
                string after = current.Dats.GetValueOrDefault(key, "absent");
                if (before != after)
                    yield return $"DAT · {key} · {before} → {after}";
            }
        }

        var old = previous.Entries.ToDictionary(e => e.Path, StringComparer.Ordinal);
        foreach (var file in current.Entries)
        {
            token.ThrowIfCancellationRequested();
            if (!old.Remove(file.Path, out var before))
                yield return $"Added · {file.Path}";
            else if (file.IsDirectory() != before.IsDirectory() || file.Sha256 != before.Sha256 || file.Size != before.Size)
                yield return $"Changed · {file.Path}";
            else if (file.ModifiedUtcTicks != before.ModifiedUtcTicks)
                yield return $"Timestamp · {file.Path}";
        }
        foreach (string path in old.Keys)
        {
            token.ThrowIfCancellationRequested();
            yield return $"Removed · {path}";
        }
    }

    public static string[] History(Workspace state, Snapshot snapshot, CancellationToken token)
    {
        var rows = new List<string>();
        if (snapshot.Parent != null)
        {
            string path = state.Manifest(snapshot.Parent);
            if (File.Exists(path))
            {
                var previous = Snapshot.Read(path);
                rows.Add($"Compared with {previous.Label ?? "snapshot"} [{snapshot.Parent[..12]}]");
                rows.AddRange(Compare(previous, snapshot, token));
                if (rows.Count == 1)
                    rows.Add("No recorded differences.");
            }
            else
                rows.Add($"Parent {snapshot.Parent[..12]} unavailable. Cannot compare files.");
        }
        else
            rows.Add("No parent recorded for this snapshot.");

        if (snapshot.Dats == null)
            rows.Add("No DAT versions recorded.");
        else
        {
            rows.Add($"Loaded DATs · {snapshot.Dats.Count:N0}");
            foreach (var pair in snapshot.Dats.OrderBy(p => p.Key, StringComparer.Ordinal))
                rows.Add($"{pair.Key} · {(string.IsNullOrEmpty(pair.Value) ? "unversioned" : pair.Value)}");
        }
        return rows.ToArray();
    }
}
