using System;
using System.Collections.Generic;

namespace RomVaultCore.RvDB
{
    // Only exceptional keys need a routing table. Ordinary records go
    // directly to a CRC partition. Hash prefixes choose a partition only:
    // the existing matcher still checks all available hashes and sizes.
    internal sealed class RepairRouting
    {
        private readonly Dictionary<ulong, ulong> _links = new Dictionary<ulong, ulong>();
        private readonly HashSet<ulong> _secondary = new HashSet<ulong>();
        internal bool NeedsSecondaryPass => _secondary.Count != 0;

        private static ulong Key(byte[] value, ulong kind = 0)
        {
            return (kind << 32) | BitConverter.ToUInt32(value, 0);
        }

        private ulong Root(ulong key)
        {
            ulong start = key;
            while (_links.TryGetValue(key, out ulong next)) key = next;
            if (start != key) _links[start] = key;
            return key;
        }

        private void Join(ulong left, ulong right)
        {
            left = Root(left);
            right = Root(right);
            if (left != right) _links[Math.Max(left, right)] = Math.Min(left, right);
        }

        private void Secondary(ulong key, byte[] sha, byte[] md5)
        {
            if (sha != null)
            {
                _secondary.Add(Key(sha, 1));
                Join(key, Key(sha, 1));
            }
            if (md5 != null)
            {
                _secondary.Add(Key(md5, 2));
                Join(key, Key(md5, 2));
            }
        }

        private static ulong Primary(CacheEntry entry)
        {
            if (entry.CRC != null) return Key(entry.CRC);
            if (entry.SHA1 != null) return Key(entry.SHA1, 1);
            return entry.MD5 == null ? 0 : Key(entry.MD5, 2);
        }

        internal void Observe(CacheEntry entry)
        {
            if (entry.CRC == null)
            {
                if (entry.Got == GotStatus.NotGot)
                    Secondary(Primary(entry), entry.SHA1, entry.MD5);
                return;
            }
            if (entry.AltCRC != null)
                Join(Key(entry.CRC), Key(entry.AltCRC));
            else if (entry.AltSHA1 != null || entry.AltMD5 != null)
                Secondary(Key(entry.CRC), entry.AltSHA1, entry.AltMD5);
        }

        internal void Connect(CacheEntry entry)
        {
            if (entry.CRC == null) return;
            Connect(entry.CRC, entry.SHA1, 1);
            Connect(entry.CRC, entry.MD5, 2);
            Connect(entry.CRC, entry.AltSHA1, 1);
            Connect(entry.CRC, entry.AltMD5, 2);
        }

        private void Connect(byte[] crc, byte[] digest, ulong kind)
        {
            if (digest != null && _secondary.Contains(Key(digest, kind)))
                Join(Key(crc), Key(digest, kind));
        }

        internal int Partition(CacheEntry entry, int count)
        {
            // Each batch has its own synthetic empty file.
            uint key = (uint)Root(Primary(entry));
            if (key == 0 && entry.Size == 0) key = (uint)entry.Offset;
            return (int)((key * 2654435761u >> 8) % count);
        }
    }
}
