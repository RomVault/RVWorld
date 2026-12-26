using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml.Serialization;

namespace RomVaultCore
{
    public sealed class ToSortStorage
    {
        public const string MarkerName = ".romvault-volume";

        [XmlAttribute] public string DirectoryPath;
        [XmlAttribute] public string Share;
        [XmlAttribute] public string MarkerPath;
        [XmlAttribute] public string MarkerId;

        public static ToSortStorage Find(string path)
        {
            string fullPath = Path.GetFullPath(path);
            StringComparison comparison = RVIO.Unix.IsUnix ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            return Settings.rvSettings.ToSortStorage.FirstOrDefault(s => string.Equals(s.DirectoryPath, fullPath, comparison));
        }

        public static Action Watch(string path)
        {
            string fullPath = Path.GetFullPath(path);
            ToSortStorage expected = Find(fullPath);
            if (expected?.MarkerPath == null)
                return null;

            void Verify()
            {
                if (!Directory.Exists(fullPath))
                    throw new IOException("The protected ToSort directory is unavailable.");
                if (ReadMarker(expected.MarkerPath) != expected.MarkerId)
                    throw new IOException("The storage marker belongs to a different volume.");
            }

            Verify();
            return Verify;
        }

        private static string ReadMarker(string path)
        {
            using (var stream = File.OpenRead(path))
            using (var reader = new StreamReader(stream, Encoding.UTF8))
            {
                if (stream.Length <= 128 && Guid.TryParse(reader.ReadToEnd(), out Guid id) && id != Guid.Empty)
                    return id.ToString("D");
            }
            throw new IOException("Invalid .romvault-volume file. Expected a single UUID.");
        }

        public static void EnableMarker(string path, string folder)
        {
            string root = Path.GetFullPath(path);
            string parent = Path.GetFullPath(folder);
            StringComparison comparison = RVIO.Unix.IsUnix ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            DirectoryInfo dir = new DirectoryInfo(root);
            while (dir != null && !string.Equals(dir.FullName, parent, comparison))
                dir = dir.Parent;
            if (dir == null || !Directory.Exists(root))
                throw new IOException("Choose the ToSort directory or one of its parent directories.");

            Action verify = Watch(root);
            if (LinuxMount.GetId(root) != LinuxMount.GetId(parent))
                throw new IOException("The marker must be on the same mount as the ToSort directory.");

            string marker = Path.Combine(parent, MarkerName);
            if (!File.Exists(marker))
            {
                verify?.Invoke();
                using (var stream = new FileStream(marker, FileMode.CreateNew, FileAccess.Write))
                using (var writer = new StreamWriter(stream))
                    writer.WriteLine(Guid.NewGuid().ToString("D"));
            }

            Save(root, new ToSortStorage
            {
                DirectoryPath = root,
                Share = Find(root)?.Share,
                MarkerPath = marker,
                MarkerId = ReadMarker(marker)
            });
        }

        public static void Remove(string path) => Save(path, null);

        private static void Save(string path, ToSortStorage entry)
        {
            var entries = Settings.rvSettings.ToSortStorage;
            ToSortStorage previous = Find(path);
            entries.Remove(previous);
            if (entry != null)
                entries.Add(entry);
            try
            {
                Settings.WriteConfig();
            }
            catch
            {
                entries.Remove(entry);
                if (previous != null)
                    entries.Add(previous);
                throw;
            }
        }
    }
}
