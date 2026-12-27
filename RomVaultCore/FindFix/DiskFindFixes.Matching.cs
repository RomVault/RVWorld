using System;
using RomVaultCore.RvDB;
using Key = RomVaultCore.FindFix.DiskHashIndex.Key;
using Location = RomVaultCore.FindFix.DiskHashIndex.Location;

namespace RomVaultCore.FindFix
{
    internal sealed partial class DiskFindFixes
    {
        private readonly bool[] _needed = new bool[6];

        public void Run()
        {
            _worker.Report(new bgwText("Indexing selected sources by CRC"));
            _worker.Report(1);
            _zero.MarkSingleton();
            _index.Add(Key.CRC, _zero.CRC, new Location(-1, 0));
            Count = 1;
            Visit(DB.DirRoot, true, true, NoteKeys);

            _worker.Report(new bgwText("Indexing secondary hashes"));
            _worker.Report(2);
            if (Array.IndexOf(_needed, true) >= 0)
                IndexSecondary();

            _worker.Report(new bgwText("Matching missing files"));
            _worker.Report(3);
            Visit(DB.DirRoot, true, false, MergeMissing);

            _worker.Report(new bgwText("Finding Fixes"));
            _worker.Report(4);
            for (int i = 0; i < Count; i++)
            {
                CheckCancel();
                RvFile file = Resolve(_index.At(i));
                if (i != 0 && file.IsSingleton && (file.RepStatus == RepStatus.Correct || file.RepStatus == RepStatus.InToSort))
                    continue;

                FindFixesListCheck.ListCheck(file.FileGroup);
            }
            CheckCancel();
        }

        private void NoteKeys(RvFile file)
        {
            // A primary CRC lookup already visits every possible exact match.
            if (file.CRC == null)
            {
                _needed[(int)Key.SHA1] |= file.SHA1 != null;
                _needed[(int)Key.MD5] |= file.MD5 != null;
            }
            if (file.HeaderFileType == HeaderFileType.Nothing) return;
            _needed[(int)Key.AltCRC] |= file.CRC != null;
            _needed[(int)Key.AltSHA1] |= file.SHA1 != null;
            _needed[(int)Key.AltMD5] |= file.MD5 != null;
        }

        private void IndexSecondary()
        {
            // The first Count records are the CRC representatives. Index
            // merged group values, including hashes supplied by later members.
            for (int i = 0; i < Count; i++)
            {
                CheckCancel();
                Location location = _index.At(i);
                RvFile file = Resolve(location);
                for (Key key = Key.SHA1; key <= Key.AltMD5; key++)
                {
                    if (!_needed[(int)key]) continue;

                    byte[] digest;
                    if (!file.IsSingleton)
                        digest = Digest(file.FileGroup, key);
                    else
                    {
                        switch (key)
                        {
                            case Key.SHA1: digest = file.SHA1; break;
                            case Key.MD5: digest = file.MD5; break;
                            case Key.AltCRC: digest = file.AltCRC; break;
                            case Key.AltSHA1: digest = file.AltSHA1; break;
                            default: digest = file.AltMD5; break;
                        }
                    }
                    _index.Add(key, digest, location);
                }
            }
        }

        private void MergeMissing(RvFile file)
        {
            if (file.AltSize != null || file.AltCRC != null || file.AltSHA1 != null || file.AltMD5 != null)
                throw new InvalidOperationException("Missing files cannot have alt values");

            if (file.HeaderFileType != HeaderFileType.Nothing)
            {
                FileGroup alternate = Match(file, Key.AltCRC, file.CRC)
                    ?? Match(file, Key.AltSHA1, file.SHA1) ?? Match(file, Key.AltMD5, file.MD5);
                if (alternate != null)
                {
                    alternate.MergeAltFileIntoGroup(file);
                    return;
                }
            }

            FileGroup match = file.CRC != null ? Match(file, Key.CRC, file.CRC)
                : Match(file, Key.SHA1, file.SHA1) ?? Match(file, Key.MD5, file.MD5);
            if (match != null)
                match.MergeFileIntoGroup(file);
            else if (file.CRC == null && file.SHA1 == null && file.MD5 == null &&
                     (file.Size == 0 || (file.Size == null && file.Name.Length > 1 && file.Name.EndsWith("/", StringComparison.Ordinal))))
                ZeroGroup.MergeFileIntoGroup(file);
        }
    }
}
