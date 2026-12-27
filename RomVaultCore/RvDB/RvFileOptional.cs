using System.Threading;

namespace RomVaultCore.RvDB
{
    public partial class RvFile
    {
        // Most entries never need these fields. In particular, assigning absent
        // cache values during load or copy must not allocate an extension.
        private sealed class OptionalData
        {
            public ulong? AltSize;
            public byte[] AltCRC;
            public byte[] AltSHA1;
            public byte[] AltMD5;
            public string Merge;
            public string Status;
            public uint? CHDVersion;
        }

        private OptionalData _optional;
        private OptionalData Optional => LazyInitializer.EnsureInitialized(ref _optional);

        public ulong? AltSize
        {
            get => _optional?.AltSize;
            set { if (value != null || _optional != null) Optional.AltSize = value; }
        }

        public byte[] AltCRC
        {
            get => _optional?.AltCRC;
            set { if (value != null || _optional != null) Optional.AltCRC = value; }
        }

        public byte[] AltSHA1
        {
            get => _optional?.AltSHA1;
            set { if (value != null || _optional != null) Optional.AltSHA1 = value; }
        }

        public byte[] AltMD5
        {
            get => _optional?.AltMD5;
            set { if (value != null || _optional != null) Optional.AltMD5 = value; }
        }

        public string Merge
        {
            get => _optional?.Merge;
            set { if (value != null || _optional != null) Optional.Merge = value; }
        }

        public string Status
        {
            get => _optional?.Status;
            set { if (value != null || _optional != null) Optional.Status = value; }
        }

        public uint? CHDVersion
        {
            get => _optional?.CHDVersion;
            set { if (value != null || _optional != null) Optional.CHDVersion = value; }
        }
    }
}
