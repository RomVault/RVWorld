using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace RVNkds;

// A cheap indication of unsaved changes. Only Verify and archive checks read
// the ROM contents. Never use these hints to decide which files to save.
public sealed class WorkingTreeStatus
{
    private readonly HashSet<string> _saved = new(StringComparer.Ordinal) { "" };
    private readonly HashSet<string> _changed = new(StringComparer.Ordinal);
    private readonly HashSet<string> _issues = new(StringComparer.Ordinal);
    private readonly string _root;
    private readonly bool _pending;
    private bool _checked;
    private string _unavailable;
    public string Detail { get; private set; }

    private WorkingTreeStatus(Workspace state)
    {
        _root = state.Root;
        _pending = state.Pending != null;
    }

    public string For(string physicalPath)
    {
        string path = Path.GetRelativePath(_root, physicalPath);
        if (path == ".." || path.StartsWith("../", StringComparison.Ordinal) || Path.IsPathRooted(path))
            return "Outside root";
        if (path == ".")
            path = "";
        if (_unavailable != null)
            return _unavailable;

        int slash = path.IndexOf('/');
        bool issue = _issues.Contains("") || path == "" && _issues.Count != 0 ||
            _issues.Contains(slash < 0 ? path : path[..slash]);
        bool dirty = _changed.Contains(path);
        string label = issue ? "Archive issue" : !_saved.Contains(path) ? "No snapshot" : _checked ? "Checked" : "Saved";
        if (dirty)
            label = issue ? "Archive issue · Unsaved" : "Unsaved";
        return _pending ? label + " · Pending" : label;
    }

    public static WorkingTreeStatus Read(Workspace state, string profile, CancellationToken token)
    {
        var result = new WorkingTreeStatus(state);
        if (state.Active == null)
        {
            result._unavailable = result._pending ? "Pending" : "No snapshot";
            result.Detail = result._pending ? "Verify the first snapshot." : "Save the first snapshot of this ROM root.";
            return result;
        }
        try
        {
            token.ThrowIfCancellationRequested();
            if (!Directory.Exists(state.Root) || !Directory.Exists(state.Store) || state.Checkout?.Available() == false)
            {
                result._unavailable = "Offline";
                result.Detail = "Check the ROM root, datastore and linked mount in NKDS snapshots.";
                return result;
            }

            var snapshot = Snapshot.Read(state.Manifest(state.Active));
            var report = new ArchiveHealth(state.Store, state.View, profile).LastReport();
            result._checked = report?.Manifests.Contains(state.Active) == true;
            if (result._checked)
                foreach (var issue in report.Issues.Where(i => i.Manifest == state.Active))
                    result._issues.Add(issue.Image == null ? "" : issue.Set);

            result.Detail = $"Snapshot {state.Active[..12]} · " + (result._checked
                ? $"Archive check {report.CompletedUtc.ToLocalTime():g}. Issues are grouped by top-level set."
                : "No archive health report for this snapshot.") +
                " Changes use names, sizes, timestamps and link targets. Run Verify to check the archived bytes.";
            result.Compare(snapshot, state.View, token);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            result._unavailable = "Check archive";
            result.Detail = ex.Message;
        }
        return result;
    }

    private void Compare(Snapshot snapshot, string view, CancellationToken token)
    {
        var remaining = new Dictionary<string, Entry>(snapshot.Entries.Count, StringComparer.Ordinal);
        foreach (var e in snapshot.Entries)
        {
            token.ThrowIfCancellationRequested();
            remaining.Add(e.Path, e);
            if (e.IsDirectory())
                _saved.Add(e.Path);
        }

        Pack.CheckDirectory(_root);
        Visit(new DirectoryInfo(_root));
        foreach (var e in remaining.Values)
        {
            token.ThrowIfCancellationRequested();
            Changed(e.IsDirectory() ? e.Path : Path.GetDirectoryName(e.Path));
        }

        void Visit(DirectoryInfo dir)
        {
            foreach (var item in dir.EnumerateFileSystemInfos())
            {
                token.ThrowIfCancellationRequested();
                string path = Path.GetRelativePath(_root, item.FullName);
                bool link = item.Attributes.HasFlag(FileAttributes.ReparsePoint);
                remaining.Remove(path, out var saved);
                if (item is DirectoryInfo child)
                {
                    if (link || saved?.IsDirectory() != true || saved.ModifiedUtcTicks != item.LastWriteTimeUtc.Ticks)
                        Changed(path);
                    if (!link)
                        Visit(child);
                }
                else if (saved?.IsDirectory() != false || (link
                    ? item.LinkTarget != saved.Blob(view) || !File.Exists(saved.Blob(view))
                    : ((FileInfo)item).Length != saved.Size || item.LastWriteTimeUtc.Ticks != saved.ModifiedUtcTicks))
                    Changed(Path.GetDirectoryName(path));
            }
        }
    }

    private void Changed(string directory)
    {
        while (directory != null && _changed.Add(directory))
            directory = Path.GetDirectoryName(directory);
    }
}
