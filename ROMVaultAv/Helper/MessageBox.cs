using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using System;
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
                Topmost = owner.Topmost,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                MinWidth = 300,
                MaxWidth = 600,
                Content = new StackPanel
                {
                    Margin = new Thickness(16),
                    Spacing = 16,
                    Children =
                    {
                        new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap },
                        ok
                    }
                }
            };

            ok.Click += (_, _) => dialog.Close();
            return dialog.ShowDialog(owner);
        }
    }
}
