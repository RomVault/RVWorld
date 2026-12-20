using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;

namespace RVNkds;

// Only the local RV profile changes when switching working copies. Archive
// history remains usable from its manifests even if this file is lost.
public sealed record Workspace(string Store, string View, string Root, string Executable, string Scratch,
    string Active = null, string Pending = null)
{
    public static readonly string ProfilePath = Path.Combine("config", "Nkds.json");

    // Keep track of links even while the manager is pointed at a different folder.
    public sealed record WorkingCopy(string Root, string Store, string View, string Manifest, string Image)
    {
        public bool Available() => Directory.Exists(Root) &&
            File.Exists(Path.Combine(View, "Directories", Image, Path.ChangeExtension(Manifest, ".pending")));
    }

    public WorkingCopy[] Copies { get; init; } = [];
    public int HealthIntervalDays { get; init; }
    public bool AutoSaveAfterFix { get; init; }
    public string ReclaimRootId { get; init; }
    [JsonIgnore] public bool ReclaimAfterSave => ReclaimRootId != null;
    public bool ReconnectOnStartup { get; init; }
    [JsonIgnore] public WorkingCopy Checkout => Copies.FirstOrDefault(c => NkdsPaths.Same(c.Root, Root));

    public Workspace WithReclamation(bool enabled)
    {
        if (!enabled)
            return this with { ReclaimRootId = null };
        if (Checkout == null)
            throw new IOException("Automatic relinking requires a registered linked ROM root.");
        CheckReclaimRoot();
        return ReclaimAfterSave ? this : this with { ReclaimRootId = Reclaim.Identity(Root) };
    }

    public void CheckReclaimRoot()
    {
        if (ReclaimAfterSave && (Checkout == null || Reclaim.Identity(Root) != ReclaimRootId))
            throw new IOException("The linked ROM root changed. Check its storage and turn off automatic relinking in NKDS snapshots.");
    }

    public void CheckMappings(IEnumerable<string> paths)
    {
        if (Copies.Length == 0)
            return;
        foreach (string path in paths.Where(p => !string.IsNullOrEmpty(p)))
        {
            string mapping = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
            if (ReclaimAfterSave && Overlaps(mapping, Root))
                CheckReclaimRoot();
            foreach (var copy in Copies)
                if (Overlaps(mapping, copy.Root) && !copy.Available())
                    throw new IOException($"Reconnect the working copy in Settings → NKDS Snapshots before continuing. Check {copy.Root} and {copy.View}.");
        }
    }

    public static Workspace Load(string path)
    {
        string json;
        try { json = File.ReadAllText(path); }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
        var saved = JsonSerializer.Deserialize<Workspace>(json);
        if (saved == null || !Path.IsPathFullyQualified(saved.Store) || !Path.IsPathFullyQualified(saved.View) ||
            (saved.Active != null && (!Revision.IsManifest(saved.Active) || !saved.Active.EndsWith(".json"))) ||
            (saved.Pending != null && (!Revision.IsManifest(saved.Pending) || !saved.Pending.EndsWith(".pending"))) ||
            saved.HealthIntervalDays is not (0 or 1 or 7 or 30) ||
            (saved.ReclaimAfterSave && !Path.IsPathFullyQualified(saved.Root)) ||
            saved.Copies == null || saved.Copies.Any(c => !Path.IsPathFullyQualified(c.Root) ||
                !Path.IsPathFullyQualified(c.View) || !Guid.TryParseExact(c.Image, "N", out _) ||
                !Revision.IsManifest(c.Manifest) || !c.Manifest.EndsWith(".json")))
            throw new InvalidDataException("Invalid NKDS workspace settings.");
        return saved;
    }

    public void Write(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write))
        {
            JsonSerializer.Serialize(stream, this);
            stream.Flush(true);
        }
        File.Move(temp, path, true);
    }

    public Workspace Configure(string store, string view, string root, string executable, string scratch)
    {
        store = Normalize(store);
        view = Normalize(view);
        root = string.IsNullOrWhiteSpace(root) ? null : Normalize(root);
        scratch = string.IsNullOrWhiteSpace(scratch) ? null : Normalize(scratch);
        Separate(store, view);
        if (root != null)
        {
            Separate(root, store);
            Separate(root, view);
        }
        if (scratch != null)
        {
            Separate(scratch, store);
            Separate(scratch, view);
            if (root != null)
                Separate(scratch, root);
        }
        if (executable != "nkds" && !Path.IsPathFullyQualified(executable))
            throw new IOException("Choose the absolute path to the nkds executable or use nkds from PATH.");
        bool same = NkdsPaths.Same(Store, store) && NkdsPaths.Same(Root, root);
        var copy = Copies.FirstOrDefault(c => NkdsPaths.Same(c.Root, root));
        if (copy != null && (!NkdsPaths.Same(copy.View, view) || !NkdsPaths.Same(copy.Store, store)))
            throw new IOException("This checkout uses absolute links. Keep its datastore and mount path or use a different working folder.");
        return new Workspace(store, view, root, executable, scratch, same ? Active : copy?.Manifest, same ? Pending : null)
        {
            Copies = Copies,
            HealthIntervalDays = NkdsPaths.Same(Store, store) ? HealthIntervalDays : 0,
            ReconnectOnStartup = NkdsPaths.Same(Store, store) && NkdsPaths.Same(View, view) && Executable == executable && ReconnectOnStartup,
            AutoSaveAfterFix = same && AutoSaveAfterFix,
            ReclaimRootId = same && copy != null ? ReclaimRootId : null
        };
    }

    private static string Normalize(string path)
    {
        if (!Path.IsPathFullyQualified(path))
            throw new IOException("Select absolute paths for the NKDS folders.");
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    }

    private static bool Overlaps(string a, string b) =>
        NkdsPaths.Under(a, b) || NkdsPaths.Under(b, a);

    private static void Separate(string a, string b)
    {
        if (Overlaps(a, b))
            throw new IOException($"Choose separate folders. {a} overlaps {b}.");
    }

    public string Manifest(string name)
    {
        if (!Revision.IsManifest(name))
            throw new InvalidDataException("Choose a snapshot from this store.");
        return Path.Combine(Store, name);
    }

    public void CheckMountFolder()
    {
        if (!Directory.Exists(View))
            throw new DirectoryNotFoundException("Choose an existing local mount folder first.");
        if (!MountSession.Available(View) && Directory.EnumerateFileSystemEntries(View).Any())
            throw new IOException("The mount folder must be empty or contain an NKDS filesystem view.");
    }

    public Workspace PackRevision(MountSession session, NkdsJob job, string label, bool skipUnchanged = false)
    {
        CheckReclaimRoot();
        if (Root == null || !Directory.Exists(Root))
            throw new DirectoryNotFoundException("Choose an existing working directory first.");
        CheckMountFolder();
        if (Active != null)
            session.Connect(Store, View, job);
        string path = Pack.Create(Root, Store, Active == null ? null : Manifest(Active), View, label, job, skipUnchanged);
        return path == null ? this : this with { Pending = Path.GetFileName(path) };
    }

    // Record the pending name before touching the mount. A failed remount,
    // cancellation or bad object must leave the verified base unchanged.
    public Workspace SaveRevision(MountSession session, NkdsJob job, string label,
        Action<Workspace> remember, bool skipUnchanged = false)
    {
        var saved = PackRevision(session, job, label, skipUnchanged);
        if (saved == this)
            return this;

        remember(saved);
        if (session.Owned)
        {
            job.Report("Refreshing the read-only mount…");
            session.Disconnect();
        }
        else if (MountSession.Available(View))
        {
            // Some external views refresh on their own. Never stop one.
            string id = Snapshot.Read(saved.Manifest(saved.Pending)).Id;
            if (!File.Exists(Path.Join(View, "Directories", id, saved.Pending)))
                return saved;
        }

        job.Report("Checking the mounted manifest and file hashes…");
        return saved.VerifyAndRemember(saved.Pending, session, job, remember);
    }

    public string SaveAfterFix(string mappedRoot, MountSession session, Action<Workspace> remember,
        Action<string> progress, CancellationToken cancellation, Func<Dictionary<string, string>> datVersions = null)
    {
        if (!AutoSaveAfterFix)
            return null;
        if (!NkdsPaths.Same(Root, Path.TrimEndingDirectorySeparator(Path.GetFullPath(mappedRoot))))
            throw new IOException("The ROM root changed. Review automatic saves in NKDS Snapshots.");
        if (Pending != null)
            throw new IOException($"Verify pending snapshot {Pending[..12]} first, then save the repaired ROM root.");
        if (Active == null)
            throw new IOException("Use Save and verify once to start automatic snapshots for this ROM root.");

        // The CLI can load a profile directly, without opening Storage settings.
        Configure(Store, View, Root, Executable, Scratch);
        var job = new NkdsJob
        {
            Executable = Executable, ScratchDirectory = Scratch,
            Cancellation = cancellation, Report = progress, DatVersions = datVersions
        };
        cancellation.ThrowIfCancellationRequested();
        progress("Checking the repaired ROM root…");
        var saved = SaveRevision(session, job, $"After Fix ROMs · {DateTime.Now:yyyy-MM-dd HH:mm:ss}",
            remember, skipUnchanged: true);
        if (saved == this)
            return "Fixes complete. The ROM root is unchanged.";
        if (saved.Pending != null)
            throw new IOException($"Snapshot {saved.Pending[..12]} is pending. Refresh the external mount and choose Verify.");
        return $"Fixes complete. Snapshot {saved.Active[..12]} saved and verified.{job.ReclaimResult}";
    }

    public Workspace VerifyAndRemember(string name, MountSession session, NkdsJob job, Action<Workspace> remember)
    {
        var verified = Verify(name, session, job);
        if (verified == this)
            return this;

        // The new base must be durable before changing any working file.
        remember(verified);
        if (verified.ReclaimAfterSave && verified.Checkout != null)
            Reclaim.Run(verified, job);
        return verified;
    }

    public Workspace Verify(string name, MountSession session, NkdsJob job)
    {
        string path = Manifest(name);
        session.Connect(Store, View, job);
        job.VerificationStarted?.Invoke();
        var snapshot = Snapshot.Read(path);
        string published = snapshot.Verify(path, View, job);
        bool current = Pending != null && Path.GetFileNameWithoutExtension(Pending) == Path.GetFileNameWithoutExtension(name);
        if (!current)
            return this;
        string nameOnDisk = Path.GetFileName(published);
        return Checkout == null ? this with { Active = nameOnDisk, Pending = null }
            : Track(Root, nameOnDisk, snapshot.Id);
    }

    private Workspace Track(string root, string name, string image) => this with
    {
        Root = root, Active = name, Pending = null, AutoSaveAfterFix = NkdsPaths.Same(Root, root) && AutoSaveAfterFix,
        ReclaimRootId = NkdsPaths.Same(Root, root) ? ReclaimRootId : null,
        Copies = [.. Copies.Where(c => !NkdsPaths.Same(c.Root, root)), new WorkingCopy(root, Store, View, name, image)]
    };

    public Workspace Restore(string name, string destination, string entry, bool checkout, MountSession session, NkdsJob job)
    {
        destination = Normalize(destination);
        if (Path.Exists(destination))
            throw new IOException("Choose a new folder name for the destination.");
        for (var dir = Directory.GetParent(destination); dir != null; dir = dir.Parent)
            if (dir.LinkTarget != null)
                throw new IOException("Choose a destination outside symbolic links.");
        Separate(Store, destination);
        Separate(View, destination);
        if (Scratch != null)
            Separate(Scratch, destination);
        if (checkout && NkdsPaths.Same(Root, destination))
        {
            // Recreate the mapped root only at a vacant path. Never make missing
            // parent directories that might be an offline network mount.
            if (Directory.GetParent(destination)?.Exists != true)
                throw new IOException("The parent of the ROM root is unavailable. Check the storage mount.");
        }
        else if (Root != null)
            Separate(Root, destination);
        string path = Manifest(name);
        session.Connect(Store, View, job);
        var snapshot = checkout ? Snapshot.ReadPublished(path, View) : Snapshot.Read(path);
        if (!checkout && !string.IsNullOrEmpty(entry))
            snapshot = snapshot.Select(entry);
        snapshot.Restore(View, destination, checkout, job);
        return checkout ? Track(destination, name, snapshot.Id) with { ReclaimRootId = null } : this;
    }
}
