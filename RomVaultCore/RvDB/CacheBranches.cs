using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace RomVaultCore.RvDB
{
    public sealed partial class CacheBrowser
    {
        // Only complete branches may be serialized back into their original
        // slots. Ancestors supply paths and DAT tables to the normal decoder.
        internal sealed class BranchReader : BinaryReader
        {
            // Other builds may set extra bits that consume no bytes. Browsing
            // can skip those, but this writer cannot preserve their meaning.
            private static readonly RvFile.FileFlags WritableFlags = Enum.GetValues(typeof(RvFile.FileFlags))
                .Cast<RvFile.FileFlags>().Aggregate((left, right) => left | right);

            private readonly CancellationToken _token;
            private readonly Dictionary<long, long[]> _paths = new Dictionary<long, long[]>();
            private readonly Dictionary<long, long> _starts = new Dictionary<long, long>();

            internal readonly HashSet<long> ExplicitSelection = new HashSet<long>();
            internal RepairPages Pages { get; set; }
            internal Func<RvFile, List<RvDat>, bool> DeferChild { get; set; }
            internal int ExpectedCount => _starts.Count;
            internal readonly SortedDictionary<long, RvFile> Branches = new SortedDictionary<long, RvFile>();

            internal BranchReader(string path, CancellationToken token)
                : base(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 131072))
            {
                _token = token;
                if (ReadInt32() != DBVersion.Version) throw new InvalidDataException("Invalid cache version.");
            }

            internal BranchReader(CacheBrowser browser, IEnumerable<CacheEntry> selection,
                bool includeToSort, CancellationToken token)
                : base(browser._reader.BaseStream, Encoding.UTF8, true)
            {
                _token = token;
                foreach (CacheEntry entry in selection)
                {
                    if (entry.Generation != browser._generation || entry.Type != FileType.Dir ||
                        entry.Selection == null || entry.Offset == browser.Root.Offset)
                        throw new ArgumentException("Choose a directory from this cache's navigation tree.");
                    ExplicitSelection.Add(entry.Offset);
                }
                var roots = new SortedSet<long>(ExplicitSelection);
                if (roots.Count == 0) throw new ArgumentException("Choose a directory first.");

                var paths = new Dictionary<long, SortedSet<long>>();
                long root = browser.Root.Offset;
                long romVault = browser._directories[root].FirstChild;
                if (includeToSort)
                {
                    foreach (var destination in browser.RepairDestinations)
                        roots.Add(destination.Offset);
                }

                long end = 0;
                foreach (long start in roots)
                {
                    if (start < end) continue; // already covered by a selected parent
                    DirectoryRange range = browser._directories[start];
                    end = range.End;
                    _starts.Add(range.FirstChild, start);
                    long child = start;
                    while (child != root)
                    {
                        long parent = browser._directories[child].Parent;
                        if (!paths.TryGetValue(parent, out var children))
                            paths[parent] = children = new SortedSet<long>();
                        children.Add(child);
                        child = parent;
                    }
                }

                // Preserve the first root even for a ToSort-only scan.
                if (paths[root].Add(romVault))
                    paths[romVault] = new SortedSet<long>();
                foreach (var path in paths)
                {
                    DirectoryRange range = browser._directories[path.Key];
                    _paths.Add(range.FirstChild, path.Value.Concat(new[] { range.Tail }).ToArray());
                }
                BaseStream.Position = root;
            }

            internal void Validate(RvFile.FileFlags flags)
            {
                _token.ThrowIfCancellationRequested();
                if ((flags & ~WritableFlags) != 0)
                    throw new InvalidDataException("This folder contains cache flags unsupported by this build.");
            }

            internal long[] Children(RvFile node, RvFile.FileFlags flags)
            {
                Validate(flags);
                if (!node.IsDirectory) return null;

                long position = BaseStream.Position;
                if (_starts.Count == 0 && node.Parent != null && node.Parent.Parent == null)
                    Branches.Add(position, node);
                if (_starts.TryGetValue(position, out long offset))
                    Branches.Add(offset, node);

                if (!_paths.TryGetValue(position, out long[] children)) return null;
                node.Tree?.SetChecked(RvTreeRow.TreeSelect.UnSelected, true);
                return children;
            }
        }

        // The global scanner and repair workers call DB.Write themselves.
        // Never allow their partial root to replace the complete cache.
        internal sealed class BranchRoot : RvFile
        {
            internal RepairPages Pages { get; }
            internal bool Paged => Pages != null;
            public BranchRoot(BranchReader reader) : base(reader) { Pages = reader.Pages; }
        }
    }
}
