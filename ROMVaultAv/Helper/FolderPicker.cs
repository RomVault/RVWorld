using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace RomVaultAv.Helper
{
    public static class FolderPicker
    {
        /// <summary>
        /// Shows a folder picker owned by <paramref name="visual"/>'s window, starting at
        /// <paramref name="startLocation"/> (absolute, or relative to the working directory) when it exists.
        /// Returns the chosen folder's full path, or null if cancelled.
        /// </summary>
        public static async Task<string?> PickFolderAsync(Visual visual, string title, string? startLocation)
        {
            IStorageProvider? storageProvider = TopLevel.GetTopLevel(visual)?.StorageProvider;
            if (storageProvider is null)
                return null;

            FolderPickerOpenOptions options = new FolderPickerOpenOptions
            {
                Title = title,
                AllowMultiple = false
            };

            if (!string.IsNullOrWhiteSpace(startLocation))
            {
                try
                {
                    string fullPath = Path.GetFullPath(startLocation);
                    if (Directory.Exists(fullPath))
                        options.SuggestedStartLocation = await storageProvider.TryGetFolderFromPathAsync(fullPath);
                }
                catch (Exception ex) when (ex is ArgumentException or PathTooLongException)
                {
                    // Invalid stored location; just open the picker at its default location.
                }
            }

            IReadOnlyList<IStorageFolder> folders = await storageProvider.OpenFolderPickerAsync(options);
            if (folders.Count == 0)
                return null;

            string? localPath = folders[0].TryGetLocalPath();
            return localPath is null ? null : Path.TrimEndingDirectorySeparator(localPath);
        }
    }
}
