using System.Text;
using System.Threading;

namespace RomVaultCore.RvDB
{
    internal sealed class CacheLoad
    {
        public readonly CacheNames Names = new CacheNames();
        public readonly byte[] HashBuffer = new byte[3 * 256];
    }

    // One bounded, direct-mapped table per read. Collisions evict a name,
    // never substitute a different spelling or change comparison rules.
    internal sealed class CacheNames
    {
        private readonly string[] _keys = new string[65536];
        private readonly object[] _values = new object[65536];

        public object Store(string name)
        {
            if (name.Length == 0 || name.Length > 1024)
                return name;

            int slot = name.GetHashCode() & (_keys.Length - 1);
            if (_keys[slot] == name)
                return _values[slot];

            _keys[slot] = name;
            object value = name;
            if (name.Length >= 16 && Encoding.UTF8.GetByteCount(name) + 8 < name.Length * 2)
                value = Encoding.UTF8.GetBytes(name);

            _values[slot] = value;
            return value;
        }
    }

    public partial class RvFile
    {
        // Only the loader stores UTF-8. Once requested by the UI or a scan,
        // keep the decoded string for subsequent comparisons.
        private object _name;

        public string Name
        {
            get
            {
                object value = _name;
                if (!(value is byte[] bytes))
                    return (string)value;

                string decoded = Encoding.UTF8.GetString(bytes);
                Interlocked.CompareExchange(ref _name, decoded, value);
                return decoded;
            }
            set => _name = value;
        }

        // Saving the entire database must not promote every cached name.
        private string CacheName => _name is byte[] bytes ? Encoding.UTF8.GetString(bytes) : (string)_name;
    }
}
