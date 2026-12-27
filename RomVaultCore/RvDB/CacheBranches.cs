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
            private readonly CancellationToken _token;
            private readonly Dictionary<long, long[]> _paths = new Dictionary<long, long[]>();
            private readonly Dictionary<long, long> _starts = new Dictionary<long, long>();

            internal int ExpectedCount => _starts.Count;
            internal readonly SortedDictionary<long, RvFile> Branches = new SortedDictionary<long, RvFile>();

            internal BranchReader(CacheBrowser browser, IEnumerable<CacheEntry> selection,
                bool includeToSort, CancellationToken token)
                : base(browser._reader.BaseStream, Encoding.UTF8, true)
            {
                _token = token;
                var roots = new SortedSet<long>();
                foreach (CacheEntry entry in selection)
                {
                    if (entry.Generation != browser._generation || entry.Type != FileType.Dir ||
                        entry.Selection == null || entry.Offset == browser.Root.Offset)
                        throw new ArgumentException("Choose a directory from this cache's navigation tree.");
                    roots.Add(entry.Offset);
                }
                if (roots.Count == 0) throw new ArgumentException("Choose a directory first.");

                var paths = new Dictionary<long, SortedSet<long>>();
                long root = browser.Root.Offset;
                long romVault = browser._directories[root].FirstChild;
                if (includeToSort)
                {
                    for (int i = 0; i < browser.Root.Children; i += PageSize)
                        foreach (var child in browser.ReadPage(browser.Root, i / PageSize, token))
                            if (child.Offset != romVault) roots.Add(child.Offset);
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

            internal long[] Children(RvFile node)
            {
                _token.ThrowIfCancellationRequested();
                if (!node.IsDirectory) return null;

                long position = BaseStream.Position;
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
            public BranchRoot(BranchReader reader) : base(reader) { }
        }
    }
}
