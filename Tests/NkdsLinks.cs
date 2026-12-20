#:project ../Libraries/RVIO/RVIO.csproj
#:property PublishAot=false

// dotnet run --file Tests/NkdsLinks.cs
using System.Security.Cryptography;

if (!OperatingSystem.IsLinux())
    return;

var root = Directory.CreateTempSubdirectory();
try
{
    // Non-checkout links still follow the platform's normal write semantics.
    string ordinary = Path.Combine(root.FullName, "ordinary");
    File.WriteAllText(ordinary, "before");
    File.CreateSymbolicLink(ordinary + ".link", ordinary);
    RVIO.File.WriteAllText(ordinary + ".link", "after");
    if (File.ReadAllText(ordinary) != "after" || RVIO.File.Exists("invalid\0name"))
        throw new Exception("Ordinary file behavior changed.");

    var store = root.CreateSubdirectory($"Directories/{Guid.NewGuid():N}");
    byte[] data = [1, 2, 3, 4];
    var target = Path.Combine(store.FullName, Convert.ToHexString(SHA256.HashData(data)));
    File.WriteAllBytes(target, data);
    var work = root.CreateSubdirectory("work");
    string link = Path.Combine(work.FullName, "game.bin");
    File.CreateSymbolicLink(link, target);
    var dir = new RVIO.DirectoryInfo(work.FullName);
    if (new RVIO.FileInfo(link).Length != data.Length || dir.GetFiles().Single().Length != data.Length)
        throw new Exception("RV saw the link length instead of the archived bytes.");

    string renamed = link + ".renamed";
    RVIO.File.Move(link, renamed);
    if (new FileInfo(renamed).LinkTarget != target)
        throw new Exception("Rename duplicated the linked file.");
    RVIO.File.Move(renamed, link);
    if (RVIO.FileStream.OpenFileReadWrite(link, 4096, out var output) != 0)
        throw new Exception(RVIO.Error.ErrorMessage);
    using (output)
        output.WriteByte(9);
    if (File.ReadAllBytes(link)[0] != 9 || !File.ReadAllBytes(target).SequenceEqual(data))
        throw new Exception("In-place writes must stay local.");

    File.CreateSymbolicLink(renamed, target);
    string external = Path.Combine(root.FullName, "ToSort.bin");
    RVIO.File.Move(renamed, external);
    if (new FileInfo(external).LinkTarget != null || !File.ReadAllBytes(external).SequenceEqual(data))
        throw new Exception("A moved file still requires the mount.");

    File.CreateSymbolicLink(renamed, target);
    File.WriteAllBytes(target, [4, 3, 2, 1]);
    try
    {
        RVIO.File.WriteAllText(renamed, "bad");
        throw new Exception("Detached a corrupt target.");
    }
    catch (IOException) { }
    File.Delete(target);
    if (RVIO.File.Exists(renamed))
        throw new Exception("A missing target was counted as present.");
    try
    {
        dir.GetFiles();
        throw new Exception("Silently dropped an unavailable file.");
    }
    catch (RVIO.NkdsReadException) { }
    Console.WriteLine("NKDS link checks passed.");
}
finally
{
    root.Delete(true);
}
