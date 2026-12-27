using System;
using System.IO;
using System.Text;
using System.Threading;

namespace RomVaultCore.RvDB
{
    public sealed partial class CacheBrowser
    {
        internal sealed class PageWriter : BinaryWriter
        {
            internal readonly RepairPages Pages;

            internal PageWriter(Stream stream, RepairPages pages) : base(stream, Encoding.UTF8, true)
            {
                Pages = pages;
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
