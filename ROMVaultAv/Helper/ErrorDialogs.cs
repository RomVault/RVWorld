using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using RomVaultAv.Views;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace RomVaultAv.Helper;

public static class ErrorDialogs
{
    public static void ShowErrorForm(string message) => ShowModal(owner =>
    {
        var dialog = new ErrorReportView(message) { Topmost = owner.Topmost };
        return dialog.ShowDialog(owner);
    });

    public static void ShowDialog(string text, string caption) =>
        ShowModal(owner => MessageBox.ShowAsync(owner, text, caption));

    private static void ShowModal(Func<Window, Task> showDialog)
    {
        Dispatcher.UIThread.Invoke(() =>
        {
            if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
                throw new InvalidOperationException("A desktop application lifetime is required to show an error dialog.");

            Window? owner = desktop.Windows.LastOrDefault(window => window.IsVisible && window.IsActive)
                ?? desktop.Windows.LastOrDefault(window => window.IsVisible);
            if (owner is null)
                throw new InvalidOperationException("No visible window is available to own the error dialog.");

            if (!Dispatcher.UIThread.SupportsRunLoops)
                throw new PlatformNotSupportedException("Synchronous error dialogs require a nested UI event loop.");

            Task dialogTask = showDialog(owner);
            if (!dialogTask.IsCompleted)
            {
                // Core callbacks are synchronous and some exit the process immediately after returning.
                var frame = new DispatcherFrame();
                dialogTask.GetAwaiter().OnCompleted(() => frame.Continue = false);
                Dispatcher.UIThread.PushFrame(frame);
            }

            if (!dialogTask.IsCompleted)
                throw new InvalidOperationException("The UI dispatcher shut down before the error dialog closed.");
            dialogTask.GetAwaiter().GetResult();
        });
    }
}
