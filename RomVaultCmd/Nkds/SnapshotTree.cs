using RVNkds;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace RomVaultCmd.Nkds;

// Keep the names and per-path metadata in memory. Only the content is shared.
internal sealed class SnapshotTree
{
    private readonly Dictionary<string, Entry> _paths = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<string>> _children = new(StringComparer.Ordinal);
    public long Bytes { get; }
    public int Count => _paths.Count;

    public SnapshotTree(string manifest, string view)
    {
        var snapshot = Snapshot.ReadPublished(manifest, view);
        _paths.Add("", new Entry("", File.GetLastWriteTimeUtc(manifest).Ticks, 0, null, null));
        _children.Add("", []);

        var objects = new Dictionary<(string Image, string Hash), long>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in snapshot.Entries)
        {
            string name = Path.GetFileName(e.Path);
            if (!names.Add(e.Path.Normalize()) || name.EndsWith('.') || name.EndsWith(' ') ||
                name.Any(c => c < 32 || "<>:\"|?*".Contains(c)) || Encoding.UTF8.GetByteCount(name) > 255)
                throw new InvalidDataException($"Ambiguous or unsupported SMB path: {e.Path}");

            _paths.Add(e.Path, e);
            _children[Path.GetDirectoryName(e.Path)].Add(name);
            if (e.IsDirectory())
            {
                _children.Add(e.Path, []);
                continue;
            }

            var key = (e.Image, e.Sha256);
            if (!objects.TryGetValue(key, out long size))
            {
                var file = new FileInfo(e.Blob(view));
                if (file.LinkTarget != null || file.Directory.LinkTarget != null)
                    throw new InvalidDataException($"Unexpected link in the NKDS view for {e.Path}");
                objects.Add(key, size = file.Length);
            }
            if (size != e.Size)
                throw new InvalidDataException($"Incorrect NKDS object length for {e.Path}");
            Bytes = checked(Bytes + e.Size);
        }
    }

    // FUSE supplies a leading slash. Never join a caller's path to the datastore.
    public Entry Find(string path) => _paths.GetValueOrDefault(path[1..]);
    public List<string> Children(string path) => _children.GetValueOrDefault(path[1..]);
}
