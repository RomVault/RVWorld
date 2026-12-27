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

        private void ReadHashes(BinaryReader br, FileFlags flags)
        {
            // Keep the length prefixes so saving untouched entries is a single write.
            // Incomplete or nonstandard sets retain the original array representation.
            _crc = (flags & FileFlags.CRC) != 0 ? br.ReadByteArray() : null;
            _sha1 = (flags & FileFlags.SHA1) != 0 ? br.ReadByteArray() : null;
            _md5 = (flags & FileFlags.MD5) != 0 ? br.ReadByteArray() : null;
            if (_crc?.Length != 4 || _sha1?.Length != 20 || _md5?.Length != 16)
                return;

            var packed = new byte[43];
            packed[0] = 4;
            packed[5] = 20;
            packed[26] = 16;
            _crc.CopyTo(packed, 1);
            _sha1.CopyTo(packed, 6);
            _md5.CopyTo(packed, 27);
            _crc = _sha1 = _md5 = null;
            _packedHashes = packed;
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

                _crc = new byte[4];
                _sha1 = new byte[20];
                _md5 = new byte[16];
                Buffer.BlockCopy(packed, 1, _crc, 0, 4);
                Buffer.BlockCopy(packed, 6, _sha1, 0, 20);
                Buffer.BlockCopy(packed, 27, _md5, 0, 16);
                _packedHashes = null;
            }
        }
    }
}
