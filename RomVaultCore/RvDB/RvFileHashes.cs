using System;
using System.IO;
using RVUtils;

namespace RomVaultCore.RvDB
{
    public partial class RvFile
    {
        private const FileFlags AllHashes = FileFlags.CRC | FileFlags.SHA1 | FileFlags.MD5;
        private volatile byte[] _packedHashes;
        private byte[] _crc;
        private byte[] _sha1;
        private byte[] _md5;

        public byte[] CRC
        {
            get { ExpandHashes(); return _crc; }
            set { ExpandHashes(); _crc = value; }
        }

        public byte[] SHA1
        {
            get { ExpandHashes(); return _sha1; }
            set { ExpandHashes(); _sha1 = value; }
        }

        public byte[] MD5
        {
            get { ExpandHashes(); return _md5; }
            set { ExpandHashes(); _md5 = value; }
        }

        private void ReadHashes(BinaryReader br, FileFlags flags, byte[] scratch)
        {
            if ((flags & AllHashes) != AllHashes)
            {
                _crc = (flags & FileFlags.CRC) != 0 ? br.ReadByteArray() : null;
                _sha1 = (flags & FileFlags.SHA1) != 0 ? br.ReadByteArray() : null;
                _md5 = (flags & FileFlags.MD5) != 0 ? br.ReadByteArray() : null;
                return;
            }

            // Preserve all three length prefixes. Each field can occupy up
            // to 256 bytes. Reuse scratch space for the duration of this load.
            int used = 0;
            for (int i = 0; i < 3; i++)
            {
                byte length = br.ReadByte();
                scratch[used++] = length;
                int end = used + length;
                while (used < end)
                {
                    int read = br.Read(scratch, used, end - used);
                    if (read == 0) throw new EndOfStreamException();
                    used += read;
                }
            }

            byte[] packed = new byte[used];
            Buffer.BlockCopy(scratch, 0, packed, 0, used);
            _packedHashes = packed;
        }

        private static byte[] Unpack(byte[] packed, ref int offset)
        {
            byte[] hash = new byte[packed[offset++]];
            Buffer.BlockCopy(packed, offset, hash, 0, hash.Length);
            offset += hash.Length;
            return hash;
        }

        private void ExpandHashes()
        {
            // Callers can edit the arrays in place. Publish a single set even
            // when multiple workers first access the same entry together.
            byte[] packed = _packedHashes;
            if (packed == null)
                return;

            lock (packed)
            {
                if (_packedHashes == null)
                    return;

                int offset = 0;
                _crc = Unpack(packed, ref offset);
                _sha1 = Unpack(packed, ref offset);
                _md5 = Unpack(packed, ref offset);
                _packedHashes = null;
            }
        }
    }
}
