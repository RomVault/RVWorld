using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace RVNkds;

// A scan has a deterministic object order. Reuse its successful prefix only
// while the inventory, object identity, size and observed timestamps match.
// Publication never consults this local progress file.
internal sealed class HealthCheckpoint : IDisposable
{
    private readonly FileStream _stream;
    private readonly string _scope;
    private bool _canResume;

    public HealthCheckpoint(string path, string scope, bool fresh)
    {
        _scope = Digest(scope);
        _stream = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        _canResume = !fresh && _stream.Length > 0;
        if (fresh)
            _stream.SetLength(0);
    }

    private static string Digest(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    public bool Check(Entry entry, string view, NkdsJob job)
    {
        var file = new FileInfo(entry.Blob(view));
        if (file.LinkTarget != null || file.Directory.LinkTarget != null || file.Length != entry.Size)
            throw new InvalidDataException("Object size or type changed.");
        long modified = file.LastWriteTimeUtc.Ticks;
        byte[] key = SHA256.HashData(Encoding.UTF8.GetBytes(
            $"{_scope}/{entry.Image}/{entry.Sha256}/{entry.Size}/{modified}"));
        if (_canResume && TryResume(key))
            return true;

        if (Snapshot.Hash(file.FullName, job.Cancellation) != entry.Sha256)
            throw new InvalidDataException("SHA-256 mismatch.");
        file.Refresh();
        if (file.Length != entry.Size || file.LastWriteTimeUtc.Ticks != modified)
            throw new InvalidDataException("Object changed during the check.");
        try { _stream.Write(key); }
        catch (IOException ex) { throw new InvalidOperationException("Could not save local check progress.", ex); }
        return false;
    }

    // Local disk failures must abort the run, not label an archived file as corrupt.
    private bool TryResume(byte[] key)
    {
        try
        {
            long start = _stream.Position;
            Span<byte> saved = stackalloc byte[32];
            if (_stream.ReadAtLeast(saved, saved.Length, false) == saved.Length && saved.SequenceEqual(key))
                return true;
            _stream.SetLength(start);
            _stream.Position = start;
            _canResume = false;
            return false;
        }
        catch (IOException ex) { throw new InvalidOperationException("Could not read local check progress.", ex); }
    }

    public void Complete() => _stream.SetLength(0);
    public void Dispose() => _stream.Dispose();
}
