# ToSort storage protection

On Linux, add a ToSort folder while its SMB share is mounted. Existing ToSort
folders learn their share on the first scan or fix that sees it mounted.
RomVault records the CIFS or SMB3 source, mount point and mounted subtree
in the local configuration. It checks them before each operation and checks
the live mount ID again before applying directory listings and writing files.

This needs Linux support for the statx mount ID and access to
`/proc/self/mountinfo`. RomVault cannot identify a share that it has never
seen mounted. Use a marker for other filesystems or for an additional check.

## Optional volume marker

1. While the intended volume is connected, right-click its ToSort folder in
   Avalonia and choose **Enable Volume Marker…**.
2. Select the folder itself or an ancestor on the same volume. For example,
   ToSort and ToSortFileOnly can both use a marker in their shared parent.
   Enable protection separately for each root.
3. RomVault creates a `.romvault-volume` file containing a UUID or reads the
   existing UUID. Keep that file in place. A missing, invalid or different
   marker stops the scan or fix. Restore the original volume and retry.

To intentionally change volumes, use **Forget Storage Identity** and confirm
in its submenu. This clears the saved checks for that path without deleting
the marker. Reconnect the intended storage before scanning or enabling checks
again. A successfully verified empty directory still clears stale entries.

## Regression test

Run this from the repository root with .NET 10.

    dotnet run --file Tests/StorageIdentity.cs -c Release

The test uses temporary folders and synthetic SMB mount records. It never
mounts a share. It exercises marker persistence, an empty replacement folder,
a wrong volume, a disconnect during a scan and a marker loss during a fix.
