using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

namespace RVNkds;

public sealed class NkdsJob
{
    public string Executable { get; init; } = "nkds";
    public string ScratchDirectory { get; init; }
    public CancellationToken Cancellation { get; init; }
    public Action<string> Report { get; init; } = Console.WriteLine;
    public Func<Dictionary<string, string>> DatVersions { get; init; }
    public string ReclaimResult { get; internal set; } = "";
    public Action VerificationStarted { get; init; }

    private readonly Stopwatch _timer = Stopwatch.StartNew();

    // Keep progress updates bounded even for millions of small files.
    internal void Progress(string action, int count, long bytes, string path)
    {
        Cancellation.ThrowIfCancellationRequested();
        if (_timer.ElapsedMilliseconds < 500)
            return;

        Report($"{action} · {count:N0} entries · {bytes:N0} bytes · {path}");
        _timer.Restart();
    }
}
