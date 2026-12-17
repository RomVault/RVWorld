using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using System;
using System.Threading.Tasks;

namespace RomVaultAv.Views
{
    public partial class SplashWindow : Window
    {
        // Same timing as FrmSplashScreen: fade in +0.05 and fade out -0.1 every 50ms.
        private const double FadeInStep = 0.05;
        private const double FadeOutStep = -0.1;

        private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(50) };
        private double _step = FadeInStep;
        private TaskCompletionSource? _fadeOutDone;

        public SplashWindow()
        {
            InitializeComponent();
            _timer.Tick += Timer_Tick;
            Opened += (s, e) =>
            {
                if (ActualTransparencyLevel == WindowTransparencyLevel.None)
                {
                    // No window transparency on this platform: show it solid instead of fading over black.
                    this.Bind(BackgroundProperty, this.GetResourceObservable("SystemControlBackgroundAltHighBrush"));
                    SplashRoot.Opacity = 1;
                    return;
                }
                _timer.Start();
            };
        }

        /// <summary>Fades the splash out; completes once it is fully transparent.</summary>
        public Task FadeOutAsync()
        {
            if (SplashRoot.Opacity <= 0 || ActualTransparencyLevel == WindowTransparencyLevel.None)
                return Task.CompletedTask;

            _fadeOutDone ??= new TaskCompletionSource();
            _step = FadeOutStep;
            _timer.Start();
            return _fadeOutDone.Task;
        }

        private void Timer_Tick(object? sender, EventArgs e)
        {
            double opacity = Math.Round(Math.Clamp(SplashRoot.Opacity + _step, 0, 1), 2);
            SplashRoot.Opacity = opacity;

            if (_step > 0 && opacity >= 1)
            {
                _timer.Stop();
            }
            else if (_step < 0 && opacity <= 0)
            {
                _timer.Stop();
                _fadeOutDone?.TrySetResult();
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            _timer.Stop();
            _fadeOutDone?.TrySetResult();
            base.OnClosed(e);
        }
    }
}