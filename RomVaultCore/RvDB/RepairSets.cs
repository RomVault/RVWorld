using RomVaultCore.FindFix;
using RomVaultCore.ReadDat;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RomVaultCore.RvDB
{
    internal sealed partial class DesktopCache
    {
        internal sealed partial class RepairPages
        {
            private readonly HashSet<int> _incomplete = new HashSet<int>();
            private readonly Dictionary<int, HashSet<int>> _zeroEntries = new Dictionary<int, HashSet<int>>();

            // A game may span many hash partitions. Check completeness only
            // after every member has received its initial repair status.
            private void CheckSets(RvFile node)
            {
                bool completeOnly = node.Tree?.Checked == RvTreeRow.TreeSelect.Selected &&
                    DatReader.FindDatRule(node.DatTreeFullName + RVIO.Path.DirSeparatorChar)?.CompleteOnly == true;
                if (completeOnly && _folders.TryGetValue(node, out Folder folder))
                    foreach (int id in folder.Items)
                        if (_items[id].Game) CheckSet(new[] { id });

                for (int i = 0; i < node.ChildCount; i++)
                {
                    RvFile child = node.Child(i);
                    if (child.Game == null) CheckSets(child);
                    else if (completeOnly) CheckSet(Descendants(child).ToArray());
                }
            }

            private IEnumerable<int> Descendants(RvFile node)
            {
                if (_folders.TryGetValue(node, out Folder folder))
                    foreach (int id in folder.Items) yield return id;
                for (int i = 0; i < node.ChildCount; i++)
                    foreach (int id in Descendants(node.Child(i))) yield return id;
            }

            private void CheckSet(int[] items)
            {
                _token.ThrowIfCancellationRequested();
                bool missing = false, found = false;
                foreach (int id in items)
                {
                    Item item = _items[id];
                    for (int i = item.First; i < item.First + item.Count; i++)
                    {
                        var status = (RepStatus)_status[i];
                        missing |= status == RepStatus.Missing;
                        found |= status == RepStatus.Correct || status == RepStatus.CanBeFixed;
                    }
                }
                if (missing && found) _incomplete.UnionWith(items);
            }

            private void Recheck(FileGroup group)
            {
                bool changed = false;
                foreach (RvFile file in group.Files)
                {
                    if (!(file is Member member) || !_incomplete.Contains(member.Id)) continue;
                    if (file.RepStatus == RepStatus.Correct) file.RepStatus = RepStatus.IncompleteRemove;
                    else if (file.RepStatus == RepStatus.CanBeFixed) file.RepStatus = RepStatus.Incomplete;
                    else continue;
                    changed = true;
                }
                if (changed) ClearPartial.RecheckFileGroup(group);
            }

            // As in ToSortZeroByteFilesDontFix, leave empty members alone
            // when the rest of the archive does not require work.
            private void CheckZeros(ReportStatus totals)
            {
                foreach (var pair in _zeroEntries)
                {
                    Item item = _items[pair.Key];
                    if (pair.Value.Count == item.Count) continue;
                    bool active = false;
                    for (int i = item.First; i < item.First + item.Count; i++)
                    {
                        var state = (RepStatus)_status[i];
                        if (state == RepStatus.InToSort || state == RepStatus.Corrupt) continue;
                        if (state == RepStatus.Delete && pair.Value.Contains(i)) continue;
                        active = true;
                        break;
                    }
                    if (active) continue;
                    foreach (int index in pair.Value)
                    {
                        totals.RepStatusAddRemove((RepStatus)_status[index], -1, 0);
                        _status[index] = (byte)RepStatus.InToSort;
                        totals.RepStatusAddRemove(RepStatus.InToSort, 1, 0);
                    }
                }
            }
        }
    }
}
