using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace RomVaultAv.Helper
{
    /// <summary>
    /// Minimal modal OK message box (Avalonia has no built-in equivalent of WinForms MessageBox).
    /// </summary>
    public static class MessageBox
    {
        private static readonly Lazy<WindowIcon> AppIcon =
            new(() => new WindowIcon(AssetLoader.Open(new Uri("avares://RomVaultAv/Assets/chip.ico"))));

        // Core callbacks are synchronous. Some fatal error paths exit as soon as they return.
        internal static void Show(string text, string caption)
        {
            if (!Dispatcher.UIThread.CheckAccess())
            {
                Dispatcher.UIThread.InvokeAsync(ShowOnUIThread).GetAwaiter().GetResult();
                return;
            }

            Task dialog = ShowOnUIThread();
            if (!dialog.IsCompleted)
            {
                var frame = new DispatcherFrame();
                dialog.GetAwaiter().OnCompleted(() => frame.Continue = false);
                Dispatcher.UIThread.PushFrame(frame);
            }

            Task ShowOnUIThread()
            {
                if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
                    return Task.CompletedTask;

                // Keep the dialog above the progress window even before it receives focus.
                Window? owner = desktop.Windows.LastOrDefault(w => w.IsVisible && w.Owner != null)
                    ?? desktop.MainWindow;
                return owner is null ? Task.CompletedTask : ShowAsync(owner, text, caption);
            }
        }

        public static Task ShowAsync(Window owner, string text, string caption)
        {
            Button ok = new Button
            {
                Content = "OK",
                Width = 80,
                HorizontalAlignment = HorizontalAlignment.Right,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                IsDefault = true,
                IsCancel = true
            };

            Window dialog = new Window
            {
                Title = caption,
                Icon = AppIcon.Value,
                SizeToContent = SizeToContent.WidthAndHeight,
                CanResize = false,
                ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                MinWidth = 300,
                MaxWidth = 600,
                Content = new StackPanel
                {
                    Margin = new Thickness(16),
                    Spacing = 16,
                    Children =
                    {
                        new ScrollViewer
                        {
                            MaxHeight = 400,
                            Content = new SelectableTextBlock { Text = text, TextWrapping = TextWrapping.Wrap }
                        },
                        ok
                    }
                }
            };

            ok.Click += (_, _) => dialog.Close();
            return dialog.ShowDialog(owner);
        }
    }
}
