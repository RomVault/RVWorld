using System;
using System.IO;
using System.Linq;
using IOFile = System.IO.File;
using IOFileInfo = System.IO.FileInfo;
using IOPath = System.IO.Path;

namespace RVIO
{
    // Do not let a disconnected mount silently remove files from the scan.
    public sealed class NkdsReadException : IOException
    {
        internal NkdsReadException(string path, Exception inner)
            : base("Cannot read the NKDS target of " + path, inner) { }
    }

    internal static class NkdsLink
    {
        private static string Target(IOFileInfo file)
        {
#if NET10_0_OR_GREATER
            if (file.Exists && file.Attributes.HasFlag(System.IO.FileAttributes.ReparsePoint))
            {
                string target = file.LinkTarget;
                if (target == null || !IOPath.IsPathFullyQualified(target))
                    return null;
                string image = IOPath.GetDirectoryName(target);
                string hash = IOPath.GetFileName(target);
                if (hash.Length == 64 && hash.All(char.IsAsciiHexDigitUpper) &&
                    Guid.TryParseExact(IOPath.GetFileName(image), "N", out _) &&
                    IOPath.GetFileName(IOPath.GetDirectoryName(image)) == "Directories")
                    return target;
            }
#endif
            return null;
        }

        public static bool Exists(string path)
        {
#if NET10_0_OR_GREATER
            if (!string.IsNullOrEmpty(path))
            {
                try
                {
                    var file = new IOFileInfo(path);
                    string target = Target(file);
                    return target == null ? file.Exists : IOFile.Exists(target);
                }
                catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException)
                {
                    // Preserve File.Exists semantics for invalid and inaccessible paths.
                    return false;
                }
            }
#endif
            return IOFile.Exists(path);
        }

        public static long Length(IOFileInfo file)
        {
            string target = Target(file);
            if (target == null)
                return file.Length;
            try
            {
                return new IOFileInfo(target).Length;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                throw new NkdsReadException(file.FullName, ex);
            }
        }

        public static void SetAttributes(string path, FileAttributes attributes)
        {
#if NET10_0_OR_GREATER
            // RV clears the read-only flag just before unlink/rename. Neither
            // operation requires changing permissions on the backing file.
            if (Target(new IOFileInfo(path)) != null)
            {
                if (attributes == FileAttributes.Normal)
                    return;
                Materialize(path);
            }
#endif
            IOFile.SetAttributes(path, (System.IO.FileAttributes)attributes);
        }

        // Writes must never follow a checkout link. Moving to another directory
        // (e.g. ToSort) also needs a standalone file that survives unmounting.
        public static void Materialize(string path)
        {
#if NET10_0_OR_GREATER
            string target = Target(new IOFileInfo(path));
            if (target == null)
                return;

            string temp = IOPath.Combine(IOPath.GetDirectoryName(path), "__RomVault." + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (var source = IOFile.OpenRead(target))
                using (var output = new System.IO.FileStream(temp, FileMode.CreateNew, FileAccess.Write))
                {
                    source.CopyTo(output);
                    output.Flush(true);
                }
                using (var check = IOFile.OpenRead(temp))
                    if (Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(check)) != IOPath.GetFileName(target))
                        throw new IOException("NKDS checksum mismatch for " + path);
                if (OperatingSystem.IsWindows())
                    PublishWindowsCopy(temp, path, target);
                else
                    IOFile.Move(temp, path, true);
            }
            finally
            {
                IOFile.Delete(temp);
            }
#endif
        }

#if NET10_0_OR_GREATER
        // Keep the reparse point separate from the verified file. Publishing
        // without overwrite also protects a file created during the rename.
        private static void PublishWindowsCopy(string temp, string path, string target)
        {
            string link = temp + ".link";
            IOFile.Move(path, link);
            try
            {
                if (new IOFileInfo(link).LinkTarget != target)
                    throw new IOException("The checkout link changed: " + path);
                IOFile.Move(temp, path);
            }
            catch
            {
                try { IOFile.Move(link, path); }
                catch (Exception ex)
                {
                    throw new IOException($"Could not roll back {path}. Check the displaced file at {link}.", ex);
                }
                throw;
            }
            IOFile.Delete(link);
        }
#endif
    }
}
