using System.IO;
using RVUtils;
using Flags = RomVaultCore.RvDB.RvFile.FileFlags;

namespace RomVaultCore.RvDB
{
    // A v3 record wraps its descendants. Reading the two halves separately
    // lets the browser jump over the entire subtree between them.
    public struct CacheEntry
    {
        internal Flags FlagsRead => _flags;
        private Flags _flags;
        internal byte[] AltCRC, AltSHA1, AltMD5;
        internal bool Repack;
        internal object Generation;
        public long Offset { get; private set; }
        internal long End;
        public bool Contains(CacheEntry entry) => Generation == entry.Generation &&
            Offset <= entry.Offset && entry.Offset < End;
        internal RvFile.ToSortDirType ToSort;
        internal RvFile.ToSortDirType LegacyToSort;
        public string Name { get; private set; }
        public string FileName { get; private set; }
        public FileType Type { get; private set; }
        public DatStatus Dat { get; private set; }
        public GotStatus Got { get; private set; }
        public RvTreeRow.TreeSelect? Selection { get; private set; }
        public int Children { get; private set; }
        public long Files { get; internal set; }
        public long Present { get; internal set; }
        public long Missing { get; internal set; }
        public ulong? Size { get; private set; }
        public byte[] CRC { get; private set; }
        public byte[] SHA1 { get; private set; }
        public byte[] MD5 { get; private set; }
        public bool IsDirectory => Type == FileType.Dir || Type == FileType.Zip || Type == FileType.SevenZip;

        private bool Has(Flags flag) => (_flags & flag) != 0;

        internal static CacheEntry ReadHeader(BinaryReader reader, bool root, FileType? known = null)
        {
            CacheEntry entry = new CacheEntry
            {
                Offset = reader.BaseStream.Position - (known.HasValue ? 1 : 0),
                Type = known ?? (root ? FileType.Dir : (FileType)reader.ReadByte()),
                _flags = (Flags)reader.ReadUInt32()
            };
            if (entry.Type < FileType.Dir || entry.Type > FileType.FileSevenZip ||
                ((uint)entry._flags >> 23) != 0)
                throw new InvalidDataException("Unsupported cache record.");

            entry.Name = reader.ReadString();
            entry.FileName = reader.ReadString();
            reader.ReadInt64(); // timestamp
            if (entry.Has(Flags.HasDat))
                reader.ReadInt32();

            entry.Dat = (DatStatus)reader.ReadByte();
            if ((int)entry.Dat == 5)
                entry.Dat = DatStatus.InDatCollect;
            entry.Got = (GotStatus)reader.ReadByte();
            if (entry.Type == FileType.Zip || entry.Type == FileType.SevenZip)
            {
                byte wanted = reader.ReadByte();
                byte actual = reader.ReadByte();
                entry.Repack = (wanted & 128) != 0 && (wanted & 127) != actual;
            }
            if (entry.Has(Flags.HasTree))
                entry.Selection = new RvTreeRow(reader).Checked;
            if (entry.Has(Flags.HasGame))
                _ = new RvGame(reader);
            if (entry.Has(Flags.HasDirDat))
            {
                int count = ReadCount(reader);
                for (int i = 0; i < count; i++)
                    _ = new RvDat(reader);
            }
            if (entry.Has(Flags.HasChildren))
            {
                if (!entry.IsDirectory)
                    throw new InvalidDataException("File with children in cache.");
                entry.Children = ReadCount(reader);
            }
            return entry;
        }

        private static int ReadCount(BinaryReader reader)
        {
            int count = reader.ReadInt32();
            if (count < 0 || count > reader.BaseStream.Length - reader.BaseStream.Position)
                throw new InvalidDataException("Invalid cache record count.");
            return count;
        }

        internal void ReadTail(BinaryReader reader)
        {
            if (Has(Flags.Size)) Size = reader.ReadUInt64();
            if (Has(Flags.CRC)) CRC = reader.ReadByteArray();
            if (Has(Flags.SHA1)) SHA1 = reader.ReadByteArray();
            if (Has(Flags.MD5)) MD5 = reader.ReadByteArray();
            if (Has(Flags.HeaderFileType)) reader.ReadByte();
            if (Has(Flags.AltSize)) reader.ReadUInt64();
            if (Has(Flags.AltCRC)) AltCRC = reader.ReadByteArray();
            if (Has(Flags.AltSHA1)) AltSHA1 = reader.ReadByteArray();
            if (Has(Flags.AltMD5)) AltMD5 = reader.ReadByteArray();
            if (Has(Flags.Merge)) reader.ReadString();
            if (Has(Flags.Status)) reader.ReadString();
            if (Has(Flags.ZipFileIndex)) reader.ReadInt32();
            if (Has(Flags.ZipFileHeader)) reader.ReadUInt64();
            if (Has(Flags.CHDVersion)) reader.ReadInt32();
            if (Has(Flags.ToSortStatus)) ToSort = (RvFile.ToSortDirType)reader.ReadByte();
            if (Has(Flags.MIAStatus)) reader.ReadByte();
            LegacyToSort = (RvFile.ToSortDirType)(reader.ReadUInt32() >> 30);
        }
    }
}
