#:project ../Libraries/RVNkds/RVNkds.csproj
#:property PublishAot=false

using RVNkds;
using System.Security.Cryptography;
using System.Text.Json;

var lab = Directory.CreateTempSubdirectory("rv-health-");
string At(string path) => Path.Combine(lab.FullName, path);
string Make(string path) => Directory.CreateDirectory(At(path)).FullName;
try
{
    string view = Make("view");
    string store = Make("store");
    string image = Guid.NewGuid().ToString("N");
    string objects = Make($"view/Directories/{image}");
    var scan = new ArchiveHealth(store, view, At("profile/Nkds.json"));
    Entry Object(string path, byte value)
    {
        byte[] bytes = [value];
        string hash = Convert.ToHexString(SHA256.HashData(bytes));
        File.WriteAllBytes(Path.Join(objects, hash), bytes);
        return new Entry(path, 0, bytes.Length, hash, image);
    }
    string Publish(string label, List<Entry> entries)
    {
        var snapshot = new Snapshot(1, Guid.NewGuid().ToString("N"), entries) { Label = label };
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(snapshot);
        string digest = Convert.ToHexString(SHA256.HashData(json));
        string marker = Make($"view/Directories/{snapshot.Id}");
        File.WriteAllBytes(Path.Join(marker, digest + ".pending"), json);
        string path = Path.Join(store, digest + ".json");
        File.WriteAllBytes(path, json);
        return path;
    }
    var a = new Entry("A", 0, 0, null, null);
    var b = a with { Path = "B" };
    var shared = Object("A/one.bin", 1);
    var unique = Object("two.bin", 2);
    string first = Publish("First", [a, shared, b, shared with { Path = "B/copy.bin" }]);
    string second = Publish("Second", [a, shared with { Path = "A/renamed.bin" }, unique]);
    string pending = Path.ChangeExtension(first, ".pending");
    File.WriteAllText(pending, "unfinished");

    void Pause()
    {
        using var cancel = new CancellationTokenSource();
        int revisions = 0;
        try
        {
            scan.Check(new NkdsJob { Cancellation = cancel.Token, Report = message =>
            {
                if (message.StartsWith("Checking ") && !message.StartsWith("Checking archive") && ++revisions == 2)
                    cancel.Cancel();
            } });
            throw new Exception("Cancellation ignored.");
        }
        catch (OperationCanceledException) { }
    }
    var job = new NkdsJob();
    Pause();
    if (scan.LastReport() != null)
        throw new Exception("Published an incomplete health check.");
    var reopened = new ArchiveHealth(store, view, At("profile/Nkds.json"));
    var healthy = reopened.Check(job);
    if (!healthy.Healthy || healthy.Objects != 2 || healthy.Resumed < 1 || healthy.Bytes != 2 ||
        healthy.Manifests.Length != 2 || !File.Exists(pending))
        throw new Exception("Checkpoint, deduplication or pending isolation failed.");
    if (scan.Check(job).Resumed != 0)
        throw new Exception("Reused work from a completed check.");
    Pause();
    if (scan.Check(job, fresh: true).Resumed != 0)
        throw new Exception("Ignored fresh check.");
    Pause();
    File.WriteAllText(At("store/changed.nkds"), "replacement");
    if (scan.Check(job).Resumed != 0)
        throw new Exception("Reused work after the backing files changed.");

    Pause();
    File.WriteAllBytes(shared.Blob(view), [9]);
    File.SetLastWriteTimeUtc(shared.Blob(view), DateTime.UtcNow.AddDays(-1));
    File.Delete(unique.Blob(view));
    var damaged = scan.Check(job);
    if (damaged.Healthy || damaged.Issues.Length != 4 ||
        damaged.Issues.Count(i => i.Error.Contains("SHA-256")) != 3 ||
        damaged.Issues.Count(i => i.Sha256 == shared.Sha256) != 3 ||
        !damaged.Issues.Any(i => i.Label == "Second" && i.Example == "A/renamed.bin"))
        throw new Exception("Damage was hidden or lost across sets and revisions.");

    File.WriteAllBytes(shared.Blob(view), [1]);
    File.WriteAllBytes(unique.Blob(view), [2]);
    File.Move(first, At("kept"));
    File.WriteAllText(second, "{}");
    if (scan.Check(job).Issues.Length != 2)
        throw new Exception("Missing or unreadable manifests were ignored.");
    File.Move(second, At("kept-second"));
    if (scan.Check(job).Issues.Count(i => i.Label == "Missing snapshot") != 2)
        throw new Exception("Lost the history of previously known snapshots.");
    Directory.Move(objects, At("removed"));
    Directory.Move(At("view/Directories"), At("offline"));
    try { scan.Check(job); throw new Exception("Accepted a disconnected mount."); }
    catch (IOException) { }
    if (scan.LastReport().Issues.Length != 2)
        throw new Exception("Lost the last completed report on disconnect.");
    Console.WriteLine("NKDS health checks passed.");
}
finally { lab.Delete(true); }
