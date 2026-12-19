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

        // Capture the stable identity once. Never replace a recorded share with
        // the local directory exposed by an unmount, or with another share.
        public static Action Watch(string path)
        {
            string fullPath = Path.GetFullPath(path);
            ToSortStorage expected = Find(fullPath);
            ulong id = LinuxMount.GetId(fullPath);
            string share = id == 0 ? null : LinuxMount.GetShare(id, File.ReadLines("/proc/self/mountinfo"));
            if (expected == null && share == null)
                return null;

            if (expected?.Share != null && expected.Share != share)
                throw new IOException("The expected SMB share is unavailable. Reconnect it and try again.");

            // A mount ID is useful within one operation. Check it again before
            // merging a directory listing or modifying files, without reparsing /proc.
            void Verify()
            {
                if (share != null && LinuxMount.GetId(fullPath) != id)
                    throw new IOException("The SMB mount changed during the operation.");
                if (expected?.MarkerPath != null)
                {
                    if (!Directory.Exists(fullPath))
                        throw new IOException("The protected ToSort directory is unavailable.");
                    if (ReadMarker(expected.MarkerPath) != expected.MarkerId)
                        throw new IOException("The storage marker belongs to a different volume.");
                }
            }

            Verify();
            if (share != null && expected?.Share == null)
            {
                Save(fullPath, new ToSortStorage
                {
                    DirectoryPath = fullPath,
                    Share = share,
                    MarkerPath = expected?.MarkerPath,
                    MarkerId = expected?.MarkerId
                });
            }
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
