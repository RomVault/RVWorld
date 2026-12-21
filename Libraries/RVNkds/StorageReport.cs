using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RVNkds;

// Compare entire published trees with the bytes held by the store. A revision's
// index and shards measure incremental growth, never the space safe to delete.
public sealed record StorageReport(long Logical, long Stored, Dictionary<string, long> Growth)
{
    public long Saved => Logical - Stored;

    public static StorageReport Measure(string store, NkdsJob job)
    {
        long logical = 0, stored = 0;
        var sets = new Dictionary<string, long>();
        var manifests = new List<FileInfo>();
        foreach (var file in new DirectoryInfo(store).EnumerateFiles())
        {
            job.Cancellation.ThrowIfCancellationRequested();
            if (file.Extension != ".nkds" && !Revision.IsManifest(file.Name))
                continue;
            if (file.Attributes.HasFlag(FileAttributes.ReparsePoint))
                throw new IOException($"Unexpected datastore link: {file.Name}");
            stored = checked(stored + file.Length);
            if (file.Extension == ".json")
                manifests.Add(file);
            else if (file.Extension == ".nkds")
            {
                // NKDS 2.1 uses <id>.nkds and <id>_0000.nkds, etc.
                string id = Path.GetFileNameWithoutExtension(file.Name).Split('_')[0];
                sets[id] = checked(sets.GetValueOrDefault(id) + file.Length);
            }
        }

        var growth = new Dictionary<string, long>();
        foreach (var file in manifests)
        {
            job.Progress("Reading snapshot sizes", growth.Count, logical, file.Name);
            var snapshot = Snapshot.Read(file.FullName);
            if (!File.Exists(Path.Join(store, snapshot.Id + ".nkds")))
                throw new IOException($"Missing index for {file.Name}. Check archive health before estimating savings.");
            logical = checked(logical + snapshot.Entries.Sum(e => e.Size));
            growth.Add(file.Name, checked(sets[snapshot.Id] + file.Length));
        }
        return new StorageReport(logical, stored, growth);
    }
}
