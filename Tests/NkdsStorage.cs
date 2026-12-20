#:project ../Libraries/RVNkds/RVNkds.csproj
#:property PublishAot=false

using RVNkds;
using System.Security.Cryptography;
using System.Text.Json;

var lab = Directory.CreateTempSubdirectory("rv-storage-");
try
{
    var store = lab.CreateSubdirectory("store");
    var job = new NkdsJob();
    string AddRevision(int paths, int shardBytes)
    {
        var entry = new Entry("base", 0, 100000, new string('A', 64), Guid.Empty.ToString("N"));
        var revision = new Snapshot(1, Guid.NewGuid().ToString("N"),
            Enumerable.Range(0, paths).Select(i => entry with { Path = i.ToString() }).ToList());
        byte[] manifest = JsonSerializer.SerializeToUtf8Bytes(revision);
        string name = Convert.ToHexString(SHA256.HashData(manifest)) + ".json";
        File.WriteAllBytes(Path.Join(store.FullName, name), manifest);
        File.WriteAllBytes(Path.Join(store.FullName, revision.Id + ".nkds"), new byte[100]);
        File.WriteAllBytes(Path.Join(store.FullName, revision.Id + "_0000.nkds"), new byte[shardBytes]);
        return name;
    }
    string first = AddRevision(2, 100000);
    string second = AddRevision(1, 150);
    File.WriteAllBytes(Path.Join(store.FullName, "incomplete.nkds"), new byte[32]);
    File.WriteAllBytes(Path.Join(store.FullName, new string('B', 64) + ".pending"), new byte[12]);
    var report = StorageReport.Measure(store.FullName, job);
    if (report.Logical != 300000 || report.Stored != store.GetFiles().Sum(f => f.Length) ||
        report.Growth[first] != 100100 + new FileInfo(Path.Join(store.FullName, first)).Length ||
        report.Growth[second] != 250 + new FileInfo(Path.Join(store.FullName, second)).Length ||
        report.Saved != report.Logical - report.Stored)
        throw new Exception("Incorrect revision growth or savings.");
    var root = lab.CreateSubdirectory("root");
    File.CreateSymbolicLink(Path.Join(root.FullName, "existing"), Path.Join(store.FullName, first));
    using (var sparse = File.Create(Path.Join(root.FullName, "new.bin")))
        sparse.SetLength(6L << 30);
    if (Pack.EstimateScratch(root.FullName, job) != 6L << 30)
        throw new Exception("Scratch includes unchanged links or truncates a large staged file.");
    Console.WriteLine("NKDS storage checks passed.");
}
finally { lab.Delete(true); }
