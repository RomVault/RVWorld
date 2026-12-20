using System;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace RVNkds;

// One read-only mount per RV session. An externally mounted view is never stopped.
public sealed class MountSession : IDisposable
{
    private Process _process;
    private string _store;
    private string _view;
    private volatile string _error;

    public bool Owned => _process is { HasExited: false };

    public static bool Available(string view) =>
        !string.IsNullOrEmpty(view) && Directory.Exists(Path.Combine(view, "Directories"));

    internal static void CheckMountPoint(string view)
    {
        if (Available(view))
            return;
        if (OperatingSystem.IsWindows())
        {
            if (view.Length != 3 || !char.IsAsciiLetter(view[0]) || view[1] != ':' || view[2] != '\\' ||
                Environment.GetLogicalDrives().Contains(view, StringComparer.OrdinalIgnoreCase))
                throw new IOException(@"Choose an unused drive such as N:\ or an existing NKDS filesystem view.");
            return;
        }
        if (!Directory.Exists(view) || Directory.EnumerateFileSystemEntries(view).Any())
            throw new IOException("Choose an empty local mount folder or an existing NKDS filesystem view.");
    }

    public void Connect(string store, string view, NkdsJob job)
    {
        job.Cancellation.ThrowIfCancellationRequested();
        if (Owned && (!NkdsPaths.Same(_store, store) || !NkdsPaths.Same(_view, view)))
            throw new IOException("Disconnect the current mount before changing its location.");
        if (Available(view))
            return;
        if (Owned)
            throw new IOException("The managed mount is unavailable. Disconnect it and reconnect.");
        if (!Directory.Exists(store))
            throw new DirectoryNotFoundException(store);
        if (!Directory.EnumerateFileSystemEntries(store).Any())
            throw new IOException("The datastore is empty. Save your first revision to create the NKDS set.");
        CheckMountPoint(view);

        _process?.Dispose();
        _process = null;
        _store = store;
        _view = view;
        _error = null;
        job.Report("Connecting the read-only NKDS filesystem");
        _process = Process.Start(new ProcessStartInfo(job.Executable)
        {
            ArgumentList = { "mount", "--datastore", store, "--mount", view, "-fs" },
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        });
        _process.OutputDataReceived += CaptureError;
        _process.ErrorDataReceived += CaptureError;
        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();
        try
        {
            // The CLI prints "Mounted" before FUSE has actually gone live.
            var timer = Stopwatch.StartNew();
            while (!Available(view))
            {
                job.Cancellation.ThrowIfCancellationRequested();
                if (_process.WaitForExit(200))
                {
                    _process.WaitForExit();
                    throw new IOException(_error ?? "NKDS exited before exposing the Directories folder.");
                }
                if (timer.Elapsed > TimeSpan.FromMinutes(2))
                    throw new IOException("Timed out waiting for the NKDS filesystem.");
            }
        }
        catch
        {
            Disconnect();
            throw;
        }
    }

    private void CaptureError(object sender, DataReceivedEventArgs e)
    {
        if (e.Data != null && (e.Data.Contains("error", StringComparison.OrdinalIgnoreCase) ||
            e.Data.Contains("failed", StringComparison.OrdinalIgnoreCase)))
            _error = e.Data;
    }

    public void Disconnect()
    {
        if (Owned)
        {
            try { _process.StandardInput.WriteLine(); }
            catch (IOException) { /* Already closing. */ }
            if (!_process.WaitForExit(15000))
                throw new IOException("NKDS is still unmounting. Wait and try disconnecting again.");
        }
        _process?.Dispose();
        _process = null;
    }

    public void Dispose()
    {
        try { Disconnect(); }
        catch (IOException) { _process?.Dispose(); }
    }
}
