using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RVNkds;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace RomVaultAv.ViewModels;

public partial class NkdsViewModel
{
    private static readonly int[] Intervals = [0, 1, 7, 30];
    private DateTime _retryAfter;
    private Task _scheduled = Task.CompletedTask;
    private StorageReport? _storage;

    [ObservableProperty] public partial int ScheduleIndex { get; set; }
    [ObservableProperty] public partial string HealthSummary { get; set; } = "No completed archive check yet.";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasIssues))]
    public partial HealthIssue[] Issues { get; set; } = [];
    public bool HasIssues => Issues.Length != 0;
    [ObservableProperty] public partial string SpaceSummary { get; set; } = "";

    [RelayCommand] private Task CheckHealth() => Run(ActionKind.Health);
    [RelayCommand] private Task StartFresh() => Run(ActionKind.FreshHealth);
    [RelayCommand] private Task Measure() => Run(ActionKind.Measure);

    public string RevisionGrowth => Selected != null && _storage != null &&
        _storage.Growth.TryGetValue(Selected.FileName, out long growth) ? $"Added {Size(growth)} to the archive" : "";

    private void ShowStorage(StorageReport? report, long? scratch)
    {
        _storage = report;
        OnPropertyChanged(nameof(RevisionGrowth));
        if (report == null)
        {
            SpaceSummary = "";
            return;
        }

        string difference = report.Saved >= 0 ? $"{Size(report.Saved)} saved" : $"{Size(-report.Saved)} overhead";
        string estimate = scratch.HasValue ? $"Allow about {Size(scratch.Value)} for staging" : "ROM root unavailable";
        SpaceSummary = $"{Size(report.Logical)} across saved snapshots · {Size(report.Stored)} stored · {difference} · {estimate}";
    }

    private void ShowHealth(HealthReport? report)
    {
        Issues = report?.Issues ?? [];
        HealthSummary = report == null ? "No completed archive check yet."
            : $"Last check {report.CompletedUtc.ToLocalTime():g} · {report.Objects:N0} objects · {report.Resumed:N0} resumed · " +
              (report.Healthy ? "No issues found" : $"{Issues.Length:N0} issues");
        if (report != null && !Revisions.Where(r => !r.Pending).Select(r => r.FileName)
            .ToHashSet().SetEquals(report.Manifests))
            HealthSummary += " · Snapshot list changed";
    }

    public Task CheckIfDue(DateTime now)
    {
        int days = _saved.HealthIntervalDays;
        if (Busy || Configuring || days == 0 || now < _retryAfter)
            return Task.CompletedTask;
        string report = new ArchiveHealth(_saved.Store, _saved.View, _profile).ReportPath;
        if (File.GetLastWriteTimeUtc(report).AddDays(days) > now)
            return Task.CompletedTask;

        // Only use an existing connection. An offline server should not trigger
        // repeated scans or unexpected mount processes in the background.
        _retryAfter = now.AddMinutes(15);
        return _scheduled = Run(ActionKind.Scheduled);
    }

    public Task PauseScheduledCheck()
    {
        if (!_scheduled.IsCompleted)
            Cancel();
        return _scheduled;
    }
}
