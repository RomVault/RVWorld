# Experimental NKDS snapshots

**Keep an independent, tested copy.** The [NKDS guide](https://github.com/Nanook/NKit/wiki/NKDS-User-Guide) describes an alpha datastore. One unreadable shared block can affect several sets and versions. Hashes detect corruption. Recovering the bytes requires redundancy. Never use this experiment to retire your only copy.

## What RV writes

Pack a directory containing multiple RV sets together. RV hashes the original file bytes, including ZIP, 7z, CHD and disc containers. It stages one copy per SHA-256 and calls `nkds adddir` in batches. NKDS can share blocks within that revision. Rebuilt compressed archives may have little block overlap.

Each pack writes a new GUID-named NKDS set. The previous set stays untouched. Passing the previous manifest reuses identical files across revisions, even after a rename. Changed files cost their full size before compression and block sharing within the new set. Separate revisions do not share partial files.

The read-only NKDS folder view exposes objects under `Directories/<image>/<SHA256>`. A checkout recreates the RV paths locally with absolute file symlinks. Use this branch's RV build. RV reads the target lengths, renames or removes local links and creates ordinary files for repairs. In-place writes and moves between directories first make a verified local copy. Always leave room for repairs and ToSort. **Saving is manual by default.** The desktop manager blocks other RV operations while open. Close RV before using the command line to pack or fix.

## Manage snapshots in RomVault

Build the Avalonia desktop app with `dotnet build ROMVaultAv -c Release`. Use .NET 10 and the NKDS 2.1 CLI. Start with an isolated RV profile and disposable copies of a few sets, their DATs and ToSort. Keep other writers out of the source and store.

| Platform | Reading and editing snapshots |
| --- | --- |
| Windows | Install `nkds.exe` and the Windows filesystem driver for your NKit build. Use a free drive letter for the read-only view. A linked working copy also needs permission to create symbolic links on the local filesystem. Independent restores work without links. |
| Linux | Use `nkds` with FUSE 3 and an empty local mount folder. Linux also supports automatic relinking and the optional read-only server for SMB. |
| macOS | The desktop and CLI paths are enabled experimentally. They need a compatible NKit folder mount. Native behavior is untested. |

The archive uses the same manifest format on each platform. Keep a separate RV profile and checkout per machine because mount paths and links are absolute. Windows rejects conflicting names such as `Game.zip` and `game.zip`, reserved device names, stream names and trailing dots or spaces before writing a restore. Recover those files on a filesystem that can represent the original names.

### First save

1. Open **Settings → NKDS Snapshots…**. RV shows the current ROM root from **Directory Mappings**. A save includes the files physically under that root. Check any per-set mappings that point elsewhere.
2. Choose a dedicated **Datastore** for the archive and a separate, stable location for reading it. On Windows, type an unused drive such as `N:\` in **Local mount drive**. On Linux, select an empty **Local mount folder**. You can also point RV at an existing NKDS view containing `Directories`. Under **NKDS executable and temporary storage**, choose the executable if `nkds` is outside PATH and a local scratch directory if needed. Click **Save settings**. RV remembers the settings in `config/Nkds.json`.
3. Give the snapshot a name or keep the automatic timestamp. **Save and verify** writes a new snapshot and reads back its files. Wait for verification to finish before using it. **Contents** shows the file count and sizes. Logical size counts every path. Unique size counts identical files once before NKDS compression. Store size includes all top-level `.nkds` files, even incomplete saves.

### Read the ROM tree

The tree compares the mapped ROM root with the active snapshot at startup and after operations. Open **NKDS snapshots** at the bottom of the main window to review a warning or refresh the view.

| Label | Meaning |
| --- | --- |
| Saved | The folder appears in the active snapshot and its metadata matches |
| Checked | The last completed archive check included this snapshot and reported no issue for the set |
| Unsaved | A path, size, last-write time or link target changed under the folder |
| Pending | A save still needs verification. The tree compares against the last published base |
| Archive issue | The last check reported damage to this top-level set or its manifest |
| Offline | RV cannot reach the ROM root, store or registered checkout |
| Outside root | This directory mapping points outside the physical tree being saved |

These are hints. A metadata scan can miss a same-size edit with the same timestamp. **Save and verify** reads ordinary files again. **Verify** checks the archived contents. Hover over the label for the snapshot ID and check information.

### Save automatically after repairs

1. Make and test the first verified snapshot of the mapped ROM root. If you have switched to a linked copy, confirm its current base in the manager.
2. In **Storage settings → After repairs**, enable **Save and verify a snapshot after Fix ROMs**. Choose **Save settings**. The setting applies to this ROM root and datastore in this profile, including CLI runs with `-fix`, `-scanfix` or `-all`.
3. Use the usual DAT update, scan, find fixes and **Fix ROMs** workflow. Leave the repair window open until the result appears. After successful changes, RV saves a timestamped revision and verifies it before advancing the base.

Updating DATs alone never creates a revision. A successful fix can trigger a save even without a DAT update. RV skips cancelled or failed repairs and unchanged trees. A rename or deletion can create a revision without new file bytes. The snapshot covers the whole physical ROM root, including unrelated changes there. It excludes other locations such as ToSort, separately mapped sets and DATs kept outside the root.

**Stop save** leaves the repairs on disk. Check **NKDS Snapshots** for a pending revision. If another program manages the mount and it cannot see the new data yet, refresh it and choose **Verify**. An outstanding pending save blocks another automatic save. If further repairs ran meanwhile, use **Save and verify** after resolving the pending revision. The CLI returns a nonzero exit code when a requested automatic save needs attention.

Full verification can take days on large archives. To batch several repairs into a single revision, keep automatic saving off and use **Save and verify** when ready. Each SMB mount still serves its chosen revision until you [switch it on the storage host](Mount.md#after-an-rv-save).

### Review a revision

Select **Changes → Load changes**. RV compares the saved manifests against the actual parent, even after switching back to an older checkout. It lists added, removed and changed paths, timestamp changes and the DAT versions loaded by RV. Renames appear as removal and addition because identical bytes can have multiple names. Older snapshots may lack parent or DAT information. Standalone `nkds pack` has no loaded RV database. Keep separate copies of the original DATs and configuration.

During manual verification or an archive check, choose **Run in background** to browse the ROM tree. The bottom of the main window shows progress. Reopen **NKDS snapshots** there to cancel. Finish or cancel manual verification before running another scan or repair. Packing and mount changes stay in the manager. The automatic save after a repair still uses the Fix ROMs window.

### Check archive health

Open **Archive health and space**. **Check or resume** reads all published snapshots and checks each distinct NKDS object once, even if several sets or revisions use it. It checks both the external and embedded manifests. Pending saves stay separate. **Verify** still reads every referenced object before publishing a save.

**Cancel** pauses a pass. Resume with the same profile, store and mount. RV keeps a local progress file in `config/NkdsHealth` with about 32 bytes per checked object. An interrupted file starts again from the beginning. Changes to the snapshot list or shard sizes and times invalidate the saved progress. RV also compares each object's identity, length and timestamp. Changes that preserve those attributes can escape a resumed pass. Choose **Start over** for a fresh read of every object, especially after storage trouble.

In **Storage settings**, choose **Automatic archive checks** and save with **Save settings**. The default is off. Daily, weekly and 30-day checks start when RV is open, idle and outside the manager, with the datastore already mounted. RV checks the schedule every minute and retries an unavailable connection after 15 minutes. A completed check starts the next interval. No scheduled task or background service is installed. Open the manager to see progress or cancel. Exiting RV during a background check pauses the pass so it can resume later.

If a check finds damage, look for the snapshot name, short ID, set, affected path count and an example file. The local JSON report contains the example's complete image and object IDs. Previously seen manifests that disappeared remain flagged. For unreadable manifests, RV cannot identify all affected sets. Keep a separate copy of the manifests and their checksums. Reconnect a stale mount and rerun before diagnosing lost data. Restore unaffected sets separately and recover damaged bytes from a tested backup.

### Understand storage figures

**Measure space** reads the manifests and walks the ROM root without staging ROM data. Select a saved snapshot to see the size it added.

| Figure | What it counts |
| --- | --- |
| Logical bytes | Original file lengths across every published snapshot, counting repeated files and versions each time |
| Stored bytes | Sizes of all top-level NKDS files and external snapshot manifests, including pending saves and incomplete NKDS sets |
| Saved or overhead | Difference between those figures. Filesystem allocation, RAID parity, backups and local working files are outside this calculation |
| Added by a snapshot | Its NKDS index, shards and external manifest. Later revisions can depend on these files |
| Staging estimate | The larger of the estimated JSON size and the file batch budget. Existing checkout links need no staging. Leave extra room for filesystem overhead, NKDS and repairs |

These are measurements at the time of the request. Repeat after changing the store. A missing shard can lower the stored byte count, so check health before interpreting savings. Real savings over a single live ROM collection can be smaller than savings over multiple full historical copies.

### Choose what to do with a snapshot

| Goal | Action | Result |
| --- | --- | --- |
| Test a full recovery | **Restore files** → choose a new directory | Independent files you can compare with your originals |
| Recover one set or file | **Restore only one set or file** → **Contents** or enter a path such as `Set A/Game.zip` | Only the chosen files and their parent directories |
| Edit a snapshot in RV | **Work in RV** → **Create working copy…** | A linked copy of the entire snapshot. Choose **Apply** in Directory Mappings to switch to it. Closing the mapping dialog leaves your current ROM root unchanged. |

**Browse…** suggests a new folder name under the directory you pick. RV refuses to replace an existing folder. In a disposable test, a linked copy can also be created at the original ROM root if that path is vacant and its parent exists. The mapping then stays the same.

After a switch, run a fresh ROM scan. Review automatic saving for the new root. Update DATs, review and apply fixes, then use **Save and verify** if saving manually. Selecting a different snapshot in the history does not change the root.

On Windows, RV leaves repaired files local after saving. For a fresh linked copy, create a checkout of the verified revision in a new directory. During an in-place repair RV moves the original link aside while installing the verified copy. After an interruption, inspect any `__RomVault.*.tmp` and `__RomVault.*.tmp.link` files and compare with a separate restore before cleaning up or saving again.

### Reclaim space in a linked ROM root (Linux only)

After testing an independent restore, open **Storage settings → Linked ROM root**. Enable **Replace local files with links after verifying a new snapshot** and click **Save settings**. This option starts off and only appears for a registered checkout. **Keep other writers stopped.** It applies to all matching ordinary files in that checkout, including changes made outside RV.

RV saves the verified base first, then checks the directory identity, local file metadata and SHA-256 against the mounted object. It atomically exchanges each match with a link, checks the displaced file again and removes the matching local copy. Changed files stay local. Verifying historical snapshots never reclaims space. Once relinked, the file needs the mount. All NKDS shards and earlier snapshots remain in place.

Use a Linux working filesystem supporting symlinks, `statx` and `renameat2(RENAME_EXCHANGE)`. If the root identity changes after a remount, confirm the expected checkout before turning relinking off and enabling it again. A failure during relinking leaves the published snapshot available and may leave a mix of files and links. After an interruption inspect any `.rv-relink-*` siblings before another save. They can contain displaced originals. Recover to a new directory and compare bytes before cleanup.

### Paths on SMB

The datastore holds the shared bytes. The working copy provides the familiar set names and relative paths. For example, a snapshot of `RomRoot/Set A/Game.zip` can recreate that exact path. Its local file link points to a read-only NKDS object.

For other computers to see those paths as ordinary files, [mount a published snapshot on the Linux storage host](Mount.md). The optional `RomVaultCmd nkds mount` command serves a read-only tree through FUSE. RV edits stay in the working copy. Remount a verified update at the same path when clients are idle. Windows and other SMB clients can read the published files without installing NKit. RV makes no changes to SMB exports. Test with an isolated share before considering any migration.

### Reconnect and resume

RV keeps its mount running after the manager closes and releases it on exit. While connected by RV, you can enable **Reconnect this mount when RV starts** in **Storage settings**. Startup requires the same mapped root and an active snapshot. RV checks its manifest against the mounted copy. Otherwise choose **Connect** before scanning or fixing a mapped checkout. Keep its absolute mount path unchanged. Both the desktop and command line check the working folder and mounted revision marker for checkouts registered in the same RV profile. Use **Verify** for a full readback.

If RV did not start the mount, it leaves it running. Refresh the external mount yourself after a save. If publication was interrupted, select the entry marked **Needs verification** and use **Verify** after reconnecting. This resumes verification without another pack. Cancellation waits for an in-progress NKDS batch. Preserve any pending data and the previous revision until you have tested recovery.

## Try a small, backed-up sample from the command line

### Windows (PowerShell)

Run from the repository with `nkds.exe` on PATH and a disposable copy of a few sets in `$HOME\rv-sample`. Choose an unused drive letter. Stop on any error.

```powershell
dotnet build RomVaultCmd -c Release
if ($LASTEXITCODE) { throw 'Build failed' }
$rv = (Resolve-Path '.\RomVaultCmd\bin\Release\net10.0\RomVaultCmd.exe').Path
$lab = Join-Path $HOME ("rv-nkds-" + [guid]::NewGuid())
$store = (New-Item -ItemType Directory -Path "$lab\store" -Force).FullName
$view = 'N:\'
if (Get-PSDrive -Name $view[0] -ErrorAction SilentlyContinue) { throw 'Choose a free drive' }
& $rv nkds pack "$HOME\rv-sample" $store
if ($LASTEXITCODE) { throw 'Pack failed' }
Write-Host "nkds.exe mount --datastore `"$store`" --mount $view -fs"
```

Run the printed command in a second terminal. Leave it running. Once `N:\Directories` appears, return to the first terminal.

```powershell
$pending = @(Get-ChildItem -LiteralPath $store -Filter '*.pending' -File)
if ($pending.Count -ne 1) { throw 'Expected one new revision' }
& $rv nkds verify $pending[0].FullName $view
if ($LASTEXITCODE) { throw 'Verification failed' }
$first = [IO.Path]::ChangeExtension($pending[0].FullName, 'json')
& $rv nkds restore $first $view "$lab\restored"
if ($LASTEXITCODE) { throw 'Restore failed' }
```

Compare the restored tree and file hashes with the sample. To test linked repairs, run `& $rv nkds checkout $first $view "$lab\RomRoot"` and keep the drive mounted. NKit's `nkds.exe mount` provides the archive view. The optional `RomVaultCmd nkds mount` command runs on a Linux storage host to serve the original paths.

### Linux (Bash)

Use .NET 10, Linux FUSE 3 and `nkds` on PATH. The CLI and folder layout were tested with NKDS 2.1.0. Use a dedicated store, a stable local mount path and a local case-sensitive filesystem for the checkout. The sample below uses Bash. Run it from the repository with a disposable copy of several sets in `$HOME/rv-sample`.

```bash
dotnet build RomVaultCmd -c Release
rv="$PWD/RomVaultCmd/bin/Release/net10.0/RomVaultCmd"
sample="$HOME/rv-sample"
lab=$(mktemp -d "$HOME/rv-nkds.XXXXXXXX")
store="$lab/store"
view="$lab/view"
mkdir "$store" "$view" "$lab/scratch"
export TMPDIR="$lab/scratch"
"$rv" nkds pack "$sample" "$store"
printf 'In another terminal run nkds mount -ds "%s" -m "%s" -fs\n' "$store" "$view"
```

Leave that terminal open. Mount the whole datastore with only `-fs`. Keep update mode off. Wait for the new directories to appear. The glob below assumes exactly one pending revision in the fresh store. After a failure, use the specific manifest path printed by pack.

```bash
pending=("$store"/*.pending)
"$rv" nkds verify "${pending[0]}" "$view"
first="${pending[0]%.pending}.json"
"$rv" nkds restore "$first" "$view" "$lab/restored"
diff -r "$sample" "$lab/restored"
"$rv" nkds checkout "$first" "$view" "$lab/RomRoot"
```

Stop on any error or difference. Verification reads the embedded manifest and every distinct referenced file through the VFS. Only a successful pass renames the external `.pending` to `.json`. Keep the original file name, which contains the SHA-256 of the manifest. Checkout checks the mounted manifest and sizes. Repeat `verify` on a published JSON file for a full integrity check.

From the same local RV profile directory, run these commands to check the whole archive or measure space. Press Ctrl+C to pause a health check. Repeat the command to resume or append `--fresh` to discard progress. The CLI prints the report location. It returns 0 for a clean pass, 1 for issues or errors, and 130 for cancellation.

```bash
"$rv" nkds health "$store" "$view"
"$rv" nkds space "$store" "$lab/RomRoot"
```

## After a DAT update

Map the corresponding RV directories to the checkout in a separate RV profile. Keep the DATs, cache, ToSort and store outside the checkout. For a CLI test, place **copies** of the matching DATs in `$lab/DatRoot` and input files in `$lab/ToSort`. Run `(cd "$lab" && "$rv" -all)` and inspect the repairs. RV can move or delete files in ToSort. Retain the DATs and configuration for each revision separately.

Use the verified base manifest from the destination datastore. Each new revision can depend on objects in its earlier sets. A command-line checkout does not register itself in a desktop profile, so confirm the mount is connected before running repairs.

```bash
"$rv" nkds pack "$lab/RomRoot" "$store" "$first" "$view"
```

With RV closed, press Enter in the mount terminal, then repeat the same mount command. Keep the same path. Verify the new manifest and recover a set to a new directory. Replace the example set name with its exact relative path.

```bash
pending=("$store"/*.pending)
"$rv" nkds verify "${pending[0]}" "$view"
second="${pending[0]%.pending}.json"
"$rv" nkds diff "$first" "$second"
"$rv" nkds restore "$second" "$view" "$lab/check" "Set A"
diff -r "$lab/RomRoot/Set A" "$lab/check/Set A"
```

A fresh checkout of the new version replaces local copies with links in a **new** directory. Keep the previous workspace until the new version and backup both pass recovery tests. A full restore omits the last argument. A file or subtree restore reads only its dependencies and preserves the relative path.

## Storage and recovery limits

- Pack only quiescent regular files and directories. Use a filesystem snapshot for a changing source. Metadata checks cannot detect every concurrent edit. Input links outside the verified base, backslashes and Unicode replacement characters are rejected. Avoid devices, sockets and pipes.
- Restore preserves file bytes, paths, empty subdirectories and last-write times to filesystem precision. It does not preserve ownership, ACLs, extended attributes, hard-link topology or alternate streams.
- Budget local scratch space for 4 GiB plus the largest file and space for the manifest. Batches close after 4 GiB or 4,096 new files. Metadata memory grows with the file count. Every full verification rereads all distinct referenced bytes, including prior revisions.
- For SMB, prefer a single writer on the storage host or stage new sets separately on local storage. Transfer the complete new index, shards and pending manifest to the dedicated store with readers stopped, then verify through a fresh mount of the destination. Check the share is actually mounted before each operation. Test disconnects on disposable data before scaling up.
- Keep **all** revisions' indexes and shards together, including earlier sets referenced by newer manifests. Do not remove, roll back or compact them. Preserve the matching NKDS executable and independent copies of the manifest checksums. If the sidecar is lost, copy `Directories/<revision-id>/<checksum>.pending` out of the mount, compare against your independent checksum and verify again.
- Test file recovery on a second machine with a working NKDS folder mount. The tested NKDS 2.1 alpha rejected a Folder image from `adddir` when we tried `nkds export`. The RV restore path requires the read-only folder view.
- Failed packs may leave incomplete sets or `.tmp` files. Never promote them manually. RV flushes and checks the manifest copy in the store before listing it as pending. Restore publishes only after rereading the written bytes. A failed operation can leave a sibling `.partial-*` directory. Recover to a new location. A missing or corrupt object requires the backup, even when other sets are still recoverable.

## Regression checks

On any supported desktop with .NET 10, run `dotnet run --project Tests/NkdsPortable`. It simulates NKit's folder view and tests deduplication, nested paths, automatic revisions, recovery and health checks without a driver. On Windows it also checks drive selection and rejection of unsafe names. With symbolic link permission, run `dotnet run --file Tests/NkdsLinks.cs` to check linked writes and missing or damaged objects. Use the sample above to test a real driver.

On Linux with .NET 10, a C compiler and libfuse3 headers, run this from the repository root.

```bash
bash Tests/Nkds.sh
```

The script builds the Release CLI and desktop app and runs twelve checks with disposable data. It covers repair outcomes, automatic saves, linked writes, DAT and ZIP repairs, snapshot recovery, health checks, space estimates, desktop commands, relinking, tree labels and server callbacks. It needs no kernel mount or SMB share.

With `nkds` on PATH and FUSE available, `dotnet run --file Tests/NkdsReclaim.cs -- --live` uses a temporary datastore to check relinking, recovery across revisions and a concurrent edit. Run it from the repository root.

On a FUSE-capable machine, `bash Tests/NkdsFuse.sh --kernel` also tests the outer kernel mount with a synthetic backing view. Repeat the sample workflow with your installed NKDS version to check the actual datastore.

To try the complete path with real NKDS, see the [disposable SMB drill](Mount.md#disposable-smb-drill).
