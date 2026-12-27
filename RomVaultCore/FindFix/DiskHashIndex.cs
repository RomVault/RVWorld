using System;
using System.Collections.Generic;
using System.IO;

namespace RomVaultCore.FindFix
{
    // One writer, one scan. Buckets are resident, links and tree coordinates
    // are fixed-size records in a disposable file. Record zero is the null link.
    internal sealed class DiskHashIndex : IDisposable
    {
        internal enum Key { CRC, SHA1, MD5, AltCRC, AltSHA1, AltMD5 }

        internal readonly struct Location
        {
            public readonly int Directory;
            public readonly int Child;

            public Location(int directory, int child)
            {
                Directory = directory;
                Child = child;
            }
        }

        private const int RecordBytes = 16;
        private readonly uint[] _heads;
        private readonly FileStream _stream;
        private readonly BinaryReader _reader;
        private readonly BinaryWriter _writer;
        private uint _count;

        public DiskHashIndex(int megabytes)
        {
            if (megabytes < 1 || megabytes > 512)
                throw new ArgumentOutOfRangeException(nameof(megabytes));

            _heads = new uint[megabytes * 1024 * 1024 / sizeof(uint)];
            string path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            _stream = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite,
                FileShare.None, 4096, FileOptions.DeleteOnClose | FileOptions.RandomAccess);
            _reader = new BinaryReader(_stream);
            _writer = new BinaryWriter(_stream);
        }

        // A fingerprint only filters candidates. The caller must compare
        // the complete key and all available sizes and hashes before merging.
        private static uint Fingerprint(Key key, byte[] digest)
        {
            uint value = 2166136261u ^ (uint)key;
            foreach (byte b in digest)
                value = unchecked((value ^ b) * 16777619u);
            return value;
        }

        public void Add(Key key, byte[] digest, Location location)
        {
            if (digest == null)
                return;

            uint hash = Fingerprint(key, digest);
            long bucket = hash % _heads.Length;
            _stream.Position = (long)_count * RecordBytes;
            _writer.Write(_heads[bucket]);
            _writer.Write(hash);
            _writer.Write(location.Directory);
            _writer.Write(location.Child);
            _heads[bucket] = checked(++_count);
        }

        public IEnumerable<Location> Candidates(Key key, byte[] digest)
        {
            uint hash = Fingerprint(key, digest);
            uint record = _heads[hash % _heads.Length];
            while (record != 0)
            {
                _stream.Position = (record - 1L) * RecordBytes;
                record = _reader.ReadUInt32();
                if (_reader.ReadUInt32() == hash)
                    yield return new Location(_reader.ReadInt32(), _reader.ReadInt32());
            }
        }

        public Location At(int index)
        {
            _stream.Position = (long)index * RecordBytes + 8;
            return new Location(_reader.ReadInt32(), _reader.ReadInt32());
        }

        public void Dispose()
        {
            _stream.Dispose();
        }
    }
}
