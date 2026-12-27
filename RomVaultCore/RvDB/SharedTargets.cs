using RomVaultCore.FindFix;
using System.Collections.Generic;

namespace RomVaultCore.RvDB
{
    internal sealed partial class DesktopCache
    {
        internal sealed partial class RepairPages
        {
            private readonly Dictionary<int, List<int>> _targets = new Dictionary<int, List<int>>();

            // A common file can supply thousands of sets. Link only the
            // sources together and let each destination point at their head.
            private void Link(FileGroup group)
            {
                Member first = null, previous = null;
                List<int> targets = null;
                foreach (RvFile file in group.Files)
                {
                    if (!(file is Member m)) continue;
                    if (first == null) first = m;
                    else if (file.RepStatus == RepStatus.CanBeFixed || file.RepStatus == RepStatus.CorruptCanBeFixed)
                    {
                        if (targets == null) targets = new List<int>();
                        targets.Add(m.Ordinal);
                        _next[m.Ordinal] = ~first.Ordinal;
                        continue;
                    }
                    if (previous != null) _next[previous.Ordinal] = m.Ordinal + 1;
                    previous = m;
                }
                if (previous == null) return;
                _next[previous.Ordinal] = ~first.Ordinal;
                if (targets != null && targets.Count > 1) _targets[first.Ordinal] = targets;
            }

            private int Head(int index)
            {
                while (_next[index] > 0) index = _next[index] - 1;
                return ~_next[index];
            }

            internal static bool StillNeeded(RvFile source, RvFile current = null)
            {
                var pages = (DB.DirRoot as BranchRoot)?.Pages;
                return pages != null && pages.OtherTargets(source, current);
            }

            private bool OtherTargets(RvFile source, RvFile current)
            {
                if (_targets.Count == 0 || !_ordinals.TryGetValue(source, out int index) ||
                    !_targets.TryGetValue(Head(index), out var targets)) return false;

                for (int i = targets.Count - 1; i >= 0; i--)
                {
                    int ordinal = targets[i];
                    RvFile resident = Resolve(ordinal, false);
                    if (current != null && resident == current) continue;
                    RepStatus status = resident?.RepStatus ?? (RepStatus)_status[ordinal];
                    if (status == RepStatus.CanBeFixed || status == RepStatus.CorruptCanBeFixed)
                        return true;
                    targets.RemoveAt(i);
                }
                return false;
            }
        }
    }
}
