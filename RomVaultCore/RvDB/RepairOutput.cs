using System;
using System.IO;
using System.Text;
using System.Threading;

namespace RomVaultCore.RvDB
{
    internal sealed partial class DesktopCache
    {
        internal sealed class PageWriter : BinaryWriter
        {
            internal readonly RepairPages Pages;

            internal PageWriter(Stream stream, RepairPages pages) : base(stream, Encoding.UTF8, true)
            {
                Pages = pages;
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

        internal sealed partial class RepairPages : IDisposable
        {
            private FileStream _changes;
            private BinaryReader _saved;
            private BinaryWriter _output;
            private readonly byte[] _buffer = new byte[65536];

            internal void OpenOutput(string path)
            {
                _changes = new FileStream(path + "." + Guid.NewGuid().ToString("N") + ".edits",
                    FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 65536, FileOptions.DeleteOnClose);
                _saved = new BinaryReader(_changes, Encoding.UTF8, true);
                _output = new BinaryWriter(_changes, Encoding.UTF8, true);
            }

            internal int DeferredCount(RvFile node)
            {
                return _folders.TryGetValue(node, out var folder) ? folder.Items.Count - folder.Removed : 0;
            }

            // Existing records retain their original order. Merge new ToSort
            // children and resident directories using the normal tree sort.
            internal void WriteChildren(RvFile node, BinaryWriter writer)
            {
                int child = 0;
                foreach (int id in _folders[node].Items)
                {
                    _token.ThrowIfCancellationRequested();
                    Item item = _items[id];
                    if (item.Deleted) continue;
                    BinaryReader reader = item.Saved ? _saved : _reader;
                    Stream stream = reader.BaseStream;
                    if (stream.Position != item.Offset) stream.Position = item.Offset;
                    if (child < node.ChildCount)
                    {
                        var type = (FileType)reader.ReadByte();
                        reader.ReadUInt32();
                        string name = reader.ReadString();
                        while (child < node.ChildCount)
                        {
                            RvFile other = node.Child(child);
                            if (RVSorters.CompareName(type, name, other.FileType, other.Name) <= 0) break;
                            WriteChild(other, writer);
                            child++;
                        }
                        stream.Position = item.Offset;
                    }
                    CopyUntil(stream, writer.BaseStream, item.End, _buffer, _token);
                }
                while (child < node.ChildCount) WriteChild(node.Child(child++), writer);
            }

            private static void WriteChild(RvFile child, BinaryWriter writer)
            {
                writer.Write((byte)child.FileType);
                child.Write(writer);
            }

            internal void CloseSource() => _reader.Dispose();

            public void Dispose()
            {
                _reader.DeferChild = null;
                _output?.Dispose();
                _saved?.Dispose();
                _changes?.Dispose();
            }
        }
    }
}
