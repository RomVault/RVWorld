using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace RomVaultCore.RvDB
{
    // The usual desktop tree owns one shared page, not one per open game.
    internal sealed partial class DesktopCache : BinaryReader
    {
        internal const int PageSize = 256;
        private readonly RvFile[] _page = new RvFile[PageSize];
        private CachedDirectory.Run _current;
        private const int ChunkSize = 65536;
        private readonly List<byte[]> _initial = new List<byte[]>();
        private readonly List<byte[]> _mia = new List<byte[]>();
        internal int Files { get; private set; }

        internal DesktopCache(string path) : base(new FileStream(path, FileMode.Open,
            FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 131072), Encoding.UTF8) { }

        internal void Record(RvFile file)
        {
            int offset = Files % ChunkSize;
            if (offset == 0)
            {
                _initial.Add(new byte[ChunkSize]);
                _mia.Add(null);
            }
            int chunk = Files / ChunkSize;
            _initial[chunk][offset] = (byte)file.RepStatus;
            if (file.MIAStatus != MIAStatus.None)
            {
                if (_mia[chunk] == null) _mia[chunk] = new byte[ChunkSize];
                _mia[chunk][offset] = (byte)file.MIAStatus;
            }
            Files = checked(Files + 1);
        }

        internal RvFile ReadDirectoryOrFile(CachedDirectory parent, List<RvDat> dats, int index)
        {
            long start = BaseStream.Position;
            var type = (FileType)ReadByte();
            if (type >= FileType.Dir && type <= FileType.SevenZip)
                return new CachedDirectory(this, dats, parent, type);
            if (type < FileType.File || type > FileType.FileSevenZip)
                throw new InvalidDataException("Invalid child type in cache.");

            // Run the same status, DAT, ToSort and ignore rules as DB.Read.
            var file = new RvFile(this, dats, parent, false, type);
            parent.Record(this, index, start, dats, file);
            return null;
        }

        internal RvFile ReadFile(CachedDirectory parent, CachedDirectory.Run run, int offset)
        {
            lock (_page)
            {
                if (_current != run)
                {
                    _current = null;
                    // A final paint of the previous tree may read the backup.
                    // Never retain its handle across a second Windows replace.
                    using (var previous = _retired ? OpenInput() : null)
                    {
                        var reader = previous ?? (_input ?? (_input = OpenInput()));
                        if (reader.BaseStream.Position != run.Start) reader.BaseStream.Position = run.Start;
                        for (int i = 0; i < run.Count; i++)
                        {
                            int ordinal = run.First + i;
                            var status = (RepStatus)(_results?[ordinal] ?? 0);
                            if (status == RepStatus.Error)
                                status = (RepStatus)_initial[ordinal / ChunkSize][ordinal % ChunkSize];
                            _page[i] = new RvFile(reader, parent.Dats, parent, cachedStatus: status);
                        }
                        if (reader.BaseStream.Position != run.End)
                            throw new InvalidDataException("The cache changed. Reopen RomVault.");
                    }
                    _current = run;
                }
                return _page[offset];
            }
        }
    }
}
