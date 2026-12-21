# Mount a ROM root on the storage server

The Linux server can present a saved RV snapshot as a read-only filesystem. An SMB client sees regular files at the original relative paths. For example, an entry named `Set A/Game.zip` mounted at `/mnt/user/RV-Test/RomRoot` appears at `\\tower\RV-Test\RomRoot\Set A\Game.zip` if Samba already exports the parent as `RV-Test` on `tower`.

RV reads the snapshot index into memory, opens the NKDS folder view privately and fetches bytes on demand. Paths can share a backing object while keeping their own sizes and modification times. No extra collection of files or symlinks is created on the share.

**Experimental. Use a disposable test share and an independent backup.** RV does not configure Samba or move your collection. Keep the datastore, private mount and temporary files outside the exported tree. Start with a few sets and a known-good restore.

## Build for Linux x64

The storage host needs FUSE 3, access to `/dev/fuse`, `fusermount3` and the matching `nkds` executable on PATH. Use the same mount namespace as Samba. A desktop mount or a private mount in a container will not automatically appear on the server.

With .NET 10, a C compiler and libfuse3 development headers on a compatible Linux build machine, run this from the repository root.

```bash
dotnet publish RomVaultCmd -c Release -r linux-x64 --self-contained true -p:NkdsFuse=true
cd RomVaultCmd/bin/Release/net10.0/linux-x64/publish
ldd ./librvnkds.so
./RomVaultCmd nkds help
```

Copy the complete publish directory together. The .NET runtime is included. NKDS and the system FUSE libraries are external dependencies. Check `ldd ./librvnkds.so` on the target. For a different libfuse ABI, rebuild the adapter using the target's headers and libraries. From a directory containing a copy of `RomVaultCmd/Nkds/rvfuse.c`, the build command is `cc -std=c11 -O2 -Wall -Wextra -fPIC -shared -o librvnkds.so rvfuse.c -lfuse3`.

## Disposable SMB drill

Run this optional test on a test host with **a separate, empty test share**. Leave production shares and their settings alone. The server and Samba must see the same mounts. You need Bash, `smbclient`, `nkds`, `fusermount3`, `mountpoint`, standard Linux utilities and the FUSE-enabled CLI above. Keep `TMPDIR` on local storage outside every export.

For an Unraid trial, copy `Tests/NkdsSmb.sh` and the complete published CLI directory to the test host. Use the actual directory that Samba exports and the matching SMB name. The example assumes a disposable share called `RV-Test` and an existing protected smbclient authentication file outside the share. Substitute your test paths. If Samba runs as a different user, set `RV_GROUP_ID` to the authorized test group's numeric ID as described below.

```bash
export RVCLI=/path/to/server-linux-x64/RomVaultCmd
export TMPDIR=/path/to/local-test-scratch
bash Tests/NkdsSmb.sh /mnt/user/RV-Test //tower/RV-Test -A /path/to/test-auth-file
```

The script refuses a nonempty directory. It creates a uniquely named mount point and generates two duplicate files and an update in private temporary storage. It verifies both revisions, measures the store, restores the updated tree and compares bytes. It mounts the first revision, the update and the original again at that same path. Each time it fetches files through SMB and compares them with the originals. It never changes Samba settings. If interrupted, check for surviving mounts before touching temporary directories.

The automated drill uses a local datastore on the server. Separately test a client on another machine and confirm the intended account has read-only access. On disposable infrastructure, disconnect that client, reconnect and compare hashes again. For a datastore accessed over SMB by RV, also simulate an outage while checking a disposable archive, reconnect the share and choose **Start over**. Preserve your independent backup throughout.

## Test one published snapshot

1. Use a private test datastore containing a published RV snapshot and all earlier sets that it references. Keep the original SHA-256 filename ending in `.json`. A `.pending` file cannot be mounted.
2. Choose an **existing empty directory** under a disposable SMB test share. Make sure the intended storage is online. RV rejects nonempty directories, mount points, symbolic links and paths inside the datastore. It does not create missing share paths.
3. On the storage host, select the exact manifest and mount directory. Replace the sample values with your test paths.

```bash
manifest='/path/to/private-test-store/<full-manifest-checksum>.json'
target='/mnt/user/RV-Test/RomRoot'
./RomVaultCmd nkds mount "$manifest" "$target"
```

The command stays in the foreground. In another terminal, confirm that `mountpoint "$target"` succeeds and compare known file sizes, timestamps and SHA-256 hashes against the originals. Check a duplicate in two sets, an empty directory and a large file. The default mount is for the mounting user.

### Let a designated group read the mount

If Samba accesses files as a different Linux user, choose a group whose members should have read access. Stop the first mount and start it again with the numeric group ID. For example, substitute the name of an existing test group for `rv-readers`.

```bash
gid=$(getent group rv-readers | cut -d: -f3)
./RomVaultCmd nkds mount "$manifest" "$target" --gid "$gid"
```

This enables [FUSE access for other processes with kernel permission checks](https://www.kernel.org/doc/html/latest/filesystems/fuse/fuse.html#mount-options). Directories have mode `0550` and files `0440`. The mounting user and specified group can read the entire snapshot. Check the effective Samba account, group membership, parent permissions and share access rules. An unprivileged mount may require administrator approval for FUSE's `allow_other` option. Keep [Samba's wide links protection](https://www.samba.org/samba/docs/current/man-html/smb.conf.5.html#WIDELINKS) enabled.

From another machine, open the test share using an authorized account. Verify paths, file lengths, random reads and full hashes. Check that writes fail and unauthorized accounts cannot read the data. A local file listing alone does not test SMB. For Unraid, use the [user share path](https://docs.unraid.net/unraid-os/using-unraid-to/manage-storage/shares/) that Samba actually serves. Do not mix disk and user share paths.

## After an RV save

Editing happens in the RV working copy. The server pins one snapshot, so an incomplete repair or a later save cannot change files halfway through a transfer.

1. Save and verify the updated collection in RV. Retain the previous snapshot and its shards.
2. Pause clients and close open files. From another terminal on the server, run `fusermount3 -u "$target"` and wait for the foreground command to exit. The underlying empty directory is visible again.
3. Start the mount with the new manifest and the same target and group. Repeat the client checks before resuming transfers. To go back, repeat with the previous manifest.

Mount startup checks the manifest checksum, embedded copy, object sizes and common SMB name collisions. It does not rehash every object. A short read or missing file produces an I/O error. Detecting same-size corruption requires a full `RomVaultCmd nkds verify` or **Verify** in RV. Keep the original backup and test recovery separately.
