using System;
using System.IO;

namespace RomVaultCore.RvDB
{
    internal sealed partial class DesktopCache
    {
        private byte[] _results;

        // Both readers number files in v3 traversal order. Publish changes
        // only after matching completes, so cancellation leaves no half-plan.
        internal void ShowResults(byte[] results)
        {
            if (results != null && results.Length != Files)
                throw new InvalidDataException("The file list changed while matching.");
            if (results == null) DiscardPlan();
            if (_results == results) return;
            ClosePages();
            UpdateTotals(DB.DirRoot, results);
            _results = results;
            if (results != null) RepairStatus.SetReportStatusAsSet();
        }

        private void UpdateTotals(RvFile node, byte[] results)
        {
            if (node is CachedDirectory directory && directory.Runs != null)
            {
                foreach (var run in directory.Runs)
                {
                    for (int i = run.First; i < run.First + run.Count; i++)
                    {
                        byte before = _results?[i] ?? 0;
                        byte after = results?[i] ?? 0;
                        if (before == after) continue;
                        int chunk = i / ChunkSize;
                        int offset = i % ChunkSize;
                        byte original = _initial[chunk][offset];
                        if (before == 0) before = original;
                        if (after == 0) after = original;
                        if (before == after) continue;
                        var mia = (MIAStatus)(_mia[chunk]?[offset] ?? 0);
                        node.RepStatusUpTreeUpdate((RepStatus)before, (RepStatus)after, mia);
                    }
                }
            }
            foreach (var child in node.ResidentChildren)
                if (child.IsDirectory) UpdateTotals(child, results);
        }
    }
}
