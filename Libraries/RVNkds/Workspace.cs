using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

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
    [JsonIgnore] public WorkingCopy Checkout => Copies.FirstOrDefault(c => c.Root == Root);

    public void CheckMappings(IEnumerable<string> paths)
    {
        if (Copies.Length == 0)
            return;
        foreach (string path in paths.Where(p => !string.IsNullOrEmpty(p)))
        {
            string mapping = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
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
        bool same = Store == store && Root == root;
        var copy = Copies.FirstOrDefault(c => c.Root == root);
        if (copy != null && (copy.View != view || copy.Store != store))
            throw new IOException("This checkout uses absolute links. Keep its datastore and mount path or use a different working folder.");
        return new Workspace(store, view, root, executable, scratch, same ? Active : copy?.Manifest, same ? Pending : null)
            { Copies = Copies, HealthIntervalDays = Store == store ? HealthIntervalDays : 0 };
    }

    private static string Normalize(string path)
    {
        if (!Path.IsPathFullyQualified(path))
            throw new IOException("Select absolute paths for the NKDS folders.");
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    }

    private static bool Overlaps(string a, string b) =>
        a == b || a.StartsWith(Path.Join(b, "/"), StringComparison.Ordinal) ||
        b.StartsWith(Path.Join(a, "/"), StringComparison.Ordinal);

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

    public Workspace PackRevision(MountSession session, NkdsJob job, string label)
    {
        if (Root == null || !Directory.Exists(Root))
            throw new DirectoryNotFoundException("Choose an existing working directory first.");
        CheckMountFolder();
        if (Active != null)
            session.Connect(Store, View, job);
        string path = Pack.Create(Root, Store, Active == null ? null : Manifest(Active), View, label, job);
        return this with { Pending = Path.GetFileName(path) };
    }

    public Workspace Verify(string name, MountSession session, NkdsJob job)
    {
        string path = Manifest(name);
        session.Connect(Store, View, job);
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
        Root = root, Active = name, Pending = null,
        Copies = [.. Copies.Where(c => c.Root != root), new WorkingCopy(root, Store, View, name, image)]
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
        if (checkout && Root == destination)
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
        return checkout ? Track(destination, name, snapshot.Id) : this;
    }
}
