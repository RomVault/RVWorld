using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace RomVaultCore.RvDB
{
    public sealed partial class CacheBrowser
    {
        private object _previousGeneration;
        private readonly Dictionary<long, CacheEntry> _saved = new Dictionary<long, CacheEntry>();

        // Only roots rewritten in the immediately preceding save can be
        // mapped to a new offset. Their descendants may have moved or gone.
        public bool TryGetSavedDirectory(CacheEntry previous, out CacheEntry current)
        {
            current = default;
            return previous.Generation != null && previous.Generation == _previousGeneration &&
                _saved.TryGetValue(previous.Offset, out current);
        }

        private CacheBrowser Commit(BranchReader branches, CancellationToken token, IProgress<string> progress)
        {
            CheckSnapshot();
            progress?.Report("Saving selected directories…");
            var locations = new Dictionary<long, long>();
            string staging = _path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            using (var output = new FileStream(staging, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1048576))
            {
                try
                {
                    WriteSnapshot(branches, output, locations, token);
                    output.Flush(true);
                }
                catch
                {
                    output.Dispose();
                    File.Delete(staging);
                    throw;
                }
            }

            CacheBrowser next = null;
            try
            {
                // Validate every record, the end marker and the exact length.
                // Keep the new offsets instead of indexing again after publication.
                progress?.Report("Checking the replacement cache…");
                next = new CacheBrowser(staging, token);
                next._previousGeneration = _generation;
                foreach (var location in locations)
                {
                    next._reader.BaseStream.Position = location.Value;
                    var entry = next.ReadEntry();
                    if (entry.Type != FileType.Dir || entry.Name != branches.Branches[location.Key].Name)
                        throw new InvalidDataException("A saved directory could not be reopened.");
                    next._saved.Add(location.Key, entry);
                }
                token.ThrowIfCancellationRequested();
                CheckSnapshot();
                // Windows requires exclusive access to the replacement. Keep
                // the validated offsets and reopen the published file by name.
                next._reader.Dispose();
                File.Replace(staging, _path, _path + "Backup");
                next._path = _path;
                Dispose();
                next._reader = next.OpenReader();
                next.CheckSnapshot();
                return next;
            }
            catch
            {
                next?.Dispose();
                File.Delete(staging);
                throw;
            }
        }

        private void WriteSnapshot(BranchReader branches, Stream output, Dictionary<long, long> locations, CancellationToken token)
        {
            Stream source = _reader.BaseStream;
            source.Position = 0;
            byte[] buffer = new byte[1048576];
            using (var writer = new BinaryWriter(output, Encoding.UTF8, true))
            {
                foreach (var branch in branches.Branches)
                {
                    // The enclosing child count and inherited DAT table stay
                    // in the original byte stream. Replace exactly one record.
                    RvFile node = branch.Value;
                    if (node.Parent == null || node.FileType != FileType.Dir)
                        throw new InvalidDataException("A selected directory was removed during the operation.");

                    CopyUntil(source, output, branch.Key, buffer, token);
                    locations.Add(branch.Key, output.Position);
                    writer.Write((byte)node.FileType);
                    node.Write(writer);
                    source.Position = _directories[branch.Key].End;
                }
                CopyUntil(source, output, _length, buffer, token);
            }
        }

        private static void CopyUntil(Stream source, Stream output, long end, byte[] buffer, CancellationToken token)
        {
            long remaining = end - source.Position;
            if (remaining < 0) throw new InvalidDataException("Overlapping cache ranges.");
            while (remaining > 0)
            {
                token.ThrowIfCancellationRequested();
                int read = source.Read(buffer, 0, (int)Math.Min(remaining, buffer.Length));
                if (read == 0) throw new EndOfStreamException();
                output.Write(buffer, 0, read);
                remaining -= read;
            }
        }
    }
}
