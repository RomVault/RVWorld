using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace RomVaultCore.RvDB
{
    internal sealed partial class DesktopCache
    {
        // Worker trees keep physical directories and defer entire archives.
        internal sealed class BranchReader : BinaryReader
        {
            private readonly CancellationToken _token;
            internal RepairPages Pages { get; set; }
            internal Func<RvFile, List<RvDat>, bool> DeferChild { get; set; }

            internal BranchReader(string path, CancellationToken token)
                : base(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 131072))
            {
                _token = token;
                if (ReadInt32() != DBVersion.Version) throw new InvalidDataException("Invalid cache version.");
            }

            internal void Validate(RvFile.FileFlags flags)
            {
                _token.ThrowIfCancellationRequested();
                if ((uint)flags >> 21 != 0)
                    throw new InvalidDataException("This folder contains cache flags unsupported by this build.");
            }

        }

        // The global scanner and repair workers call DB.Write themselves.
        // Never allow their partial root to replace the complete cache.
        internal sealed class BranchRoot : RvFile
        {
            internal RepairPages Pages { get; }
            internal bool Paged => Pages != null;
            public BranchRoot(BranchReader reader) : base(reader) { Pages = reader.Pages; }
        }
    }
}
