using System;
using System.Collections.Generic;
using System.IO;

namespace RomVaultCore.RvDB
{
    // Keep the hierarchy and the original child order. A run ends at the
    // next directory or after one page of consecutive file records.
    internal sealed class CachedDirectory : RvFile
    {
        internal sealed class Run
        {
            internal long Start, End;
            internal int Index, DirectoriesBefore, First, Count;
        }

        internal readonly DesktopCache Cache;
        internal List<Run> Runs;
        internal List<RvDat> Dats;
        private int _files;

        internal CachedDirectory(DesktopCache input, List<RvDat> dats = null,
            RvFile parent = null, FileType type = FileType.Dir)
            : base(input, dats, parent, parent == null, type)
        {
            Cache = input;
        }

        internal void Record(DesktopCache input, int index, long start, List<RvDat> dats, RvFile file)
        {
            if (Runs == null)
            {
                Runs = new List<Run>(1);
                Dats = dats;
            }
            Run last = Runs.Count == 0 ? null : Runs[Runs.Count - 1];
            if (last == null || last.Index + last.Count != index || last.Count == DesktopCache.PageSize)
            {
                last = new Run
                {
                    Start = start, Index = index, DirectoriesBefore = index - _files,
                    First = input.Files
                };
                Runs.Add(last);
            }
            last.End = input.BaseStream.Position;
            last.Count++;
            _files++;
            input.Record(file);
        }

        public override int ChildCount => base.ChildCount + _files;

        public override RvFile Child(int index)
        {
            if (Runs == null) return base.Child(index);
            int low = 0, high = Runs.Count;
            while (low < high)
            {
                int middle = (low + high) / 2;
                if (Runs[middle].Index <= index) low = middle + 1;
                else high = middle;
            }
            if (low == 0) return base.Child(index);

            Run run = Runs[low - 1];
            int within = index - run.Index;
            return within < run.Count ? Cache.ReadFile(this, run, within)
                : base.Child(run.DirectoriesBefore + within - run.Count);
        }

        // Edits to this particular child list need stable object identities.
        internal override void MakeEditable()
        {
            if (Runs == null) return;
            var children = new List<RvFile>(ChildCount);
            for (int i = 0; i < ChildCount; i++) children.Add(Child(i));
            Runs = null;
            Dats = null;
            _files = 0;
            ReplaceChildren(children);
        }
    }
}
