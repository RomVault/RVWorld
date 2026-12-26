using Avalonia;
using Avalonia.Controls;
using System;
using System.Runtime.InteropServices;

namespace RomVaultAv.Helper
{
    /// <summary>
    /// Window behaviour shared by the progress windows (ported from FrmProgressWindow / FrmProgressWindowFix).
    /// </summary>
    internal static class ProgressWindowHelper
    {
        /// <summary>
        /// Shows <paramref name="window"/> (non-modal) centred over, and owned by, <paramref name="parent"/>, so it
        /// always stays on top of the parent. While the window is minimized the parent is minimized too; it is
        /// restored when the window is restored or closed.
        /// </summary>
        /// <remarks>
        /// WinForms hid the parent instead, but in Avalonia hiding an owner also hides its owned windows.
        /// </remarks>
        public static void ShowCentered(Window window, Window? parent)
        {
            if (parent is null)
            {
                window.Show();
                return;
            }

            _ = new ParentLink(window, parent);

            double scaling = parent.DesktopScaling;
            Size parentSize = parent.FrameSize ?? parent.ClientSize;
            double width = double.IsNaN(window.Width) ? window.MinWidth : window.Width;
            double height = double.IsNaN(window.Height) ? window.MinHeight : window.Height;

            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Position = new PixelPoint(
                parent.Position.X + (int)((parentSize.Width - width) / 2 * scaling),
                parent.Position.Y + (int)((parentSize.Height - height) / 2 * scaling));

            window.Show(parent);
        }

        #region Disable the title bar close button (Windows only; other platforms rely on OnClosing)

        private const uint SC_CLOSE = 0xF060;
        private const uint MF_BYCOMMAND = 0x0000;
        private const uint MF_GRAYED = 0x0001;

        [DllImport("user32.dll")]
        private static extern IntPtr GetSystemMenu(IntPtr hWnd, [MarshalAs(UnmanagedType.Bool)] bool bRevert);

        [DllImport("user32.dll")]
        private static extern int EnableMenuItem(IntPtr hMenu, uint uIDEnableItem, uint uEnable);

        /// <summary>
        /// Greys out the title bar close button. Call once the window has been opened.
        /// </summary>
        public static void DisableCloseButton(Window window)
        {
            if (!OperatingSystem.IsWindows())
                return;

            IntPtr hwnd = window.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
            if (hwnd == IntPtr.Zero)
                return;

            IntPtr menu = GetSystemMenu(hwnd, false);
            if (menu != IntPtr.Zero)
                EnableMenuItem(menu, SC_CLOSE, MF_BYCOMMAND | MF_GRAYED);
        }

        #endregion

        private sealed class ParentLink
        {
            private readonly Window _window;
            private readonly Window _parent;
            private bool _parentClosed;

            // Set while the parent is minimized because this window was minimized; holds the state to restore.
            private WindowState? _parentRestoreState;

            public ParentLink(Window window, Window parent)
            {
                _window = window;
                _parent = parent;

                _window.PropertyChanged += OnWindowPropertyChanged;
                _window.Closed += OnWindowClosed;
                _parent.PropertyChanged += OnParentPropertyChanged;
                _parent.Closed += OnParentClosed;
            }

            // X11 can report the previous state again while a request is pending.
            // Only entering or leaving Minimized should update the other window.
            private static bool MinimizedStateChanged(AvaloniaPropertyChangedEventArgs e)
            {
                if (e.Property != Window.WindowStateProperty)
                    return false;

                bool wasMinimized = e.GetOldValue<WindowState>() == WindowState.Minimized;
                bool isMinimized = e.GetNewValue<WindowState>() == WindowState.Minimized;
                return wasMinimized != isMinimized;
            }

            private void OnWindowPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
            {
                if (_parentClosed || !MinimizedStateChanged(e))
                    return;

                if (e.GetNewValue<WindowState>() == WindowState.Minimized)
                {
                    if (_parent.WindowState != WindowState.Minimized)
                    {
                        _parentRestoreState = _parent.WindowState;
                        _parent.WindowState = WindowState.Minimized;
                    }
                }
                else
                {
                    RestoreParent();
                    _window.Activate();
                }
            }

            private void OnParentPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
            {
                if (!MinimizedStateChanged(e))
                    return;

                // Parent restored from the taskbar: bring this window back with it.
                if (e.GetNewValue<WindowState>() != WindowState.Minimized)
                {
                    _parentRestoreState = null;
                    if (_window.WindowState == WindowState.Minimized)
                        _window.WindowState = WindowState.Normal;
                }
            }

            private void RestoreParent()
            {
                if (_parentRestoreState is not WindowState restoreState)
                    return;

                _parentRestoreState = null;
                if (_parent.WindowState == WindowState.Minimized)
                    _parent.WindowState = restoreState;
            }

            private void OnWindowClosed(object? sender, EventArgs e)
            {
                _window.PropertyChanged -= OnWindowPropertyChanged;
                _window.Closed -= OnWindowClosed;
                _parent.PropertyChanged -= OnParentPropertyChanged;
                _parent.Closed -= OnParentClosed;

                if (!_parentClosed)
                    RestoreParent();
            }

            private void OnParentClosed(object? sender, EventArgs e)
            {
                _parentClosed = true;
            }
        }
    }
}
