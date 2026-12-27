using System;
using System.IO;
using System.Text;

namespace RomVaultCore.RvDB
{
    // One temporary file, including on machines with a low handle limit.
    // Append fixed-size blocks and chain them per partition in input order.
    internal sealed class RepairBuckets : IDisposable
    {
        private const int Block = 32768;
        private sealed class Bucket : MemoryStream
        {
            internal long First = -1;
            internal long Last = -1;
            internal readonly BinaryWriter Output;
            internal Bucket() : base(Block) { Output = new BinaryWriter(this, Encoding.UTF8, true); }
        }

        private readonly FileStream _file;
        private readonly Bucket[] _buckets;
        private readonly BinaryWriter _writer;
        private readonly byte[] _buffer = new byte[Block];

        internal RepairBuckets(string path, int count)
        {
            _buckets = new Bucket[count];
            _file = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None,
                Block, FileOptions.DeleteOnClose);
            _writer = new BinaryWriter(_file, Encoding.UTF8, true);
        }

        internal void Add(int index, int item, int ordinal, BinaryReader source, int length)
        {
            var bucket = _buckets[index] ?? (_buckets[index] = new Bucket());
            if (bucket.Length + length + 8 > Block) Flush(bucket);
            bucket.Output.Write(item);
            bucket.Output.Write(ordinal);
            while (length > 0)
            {
                int read = source.Read(_buffer, 0, Math.Min(_buffer.Length, length));
                if (read == 0) throw new EndOfStreamException();
                bucket.Output.Write(_buffer, 0, read);
                length -= read;
            }
        }

        private void Flush(Bucket bucket)
        {
            if (bucket.Length == 0) return;
            long position = _file.Length;
            if (bucket.Last < 0)
                bucket.First = position;
            else
            {
                _file.Position = bucket.Last;
                _writer.Write(position);
            }
            bucket.Last = position;
            _file.Position = position;
            _writer.Write(-1L);
            _writer.Write((int)bucket.Length);
            bucket.WriteTo(_file);
            bucket.SetLength(0);
        }

        internal void Read(int index, Action<BinaryReader> consume)
        {
            Bucket bucket = _buckets[index];
            if (bucket == null) return;
            Flush(bucket);
            using (var input = new BinaryReader(_file, Encoding.UTF8, true))
            {
                long position = bucket.First;
                while (position >= 0)
                {
                    _file.Position = position;
                    position = input.ReadInt64();
                    int bytes = input.ReadInt32();
                    long end = _file.Position + bytes;
                    while (_file.Position < end) consume(input);
                    if (_file.Position != end) throw new InvalidDataException("Invalid repair block.");
                }
            }
        }

        public void Dispose()
        {
            _writer.Dispose();
            _file.Dispose();
        }
    }
}
