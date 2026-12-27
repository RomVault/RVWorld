using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using RomVaultAv.ViewModels;
using RomVaultAv.Views;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace RomVaultAv
{
    public partial class App : Application
    {
        public override void Initialize()
        {
            AvaloniaXamlLoader.Load(this);
        }

        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                if (desktop.Args is ["--browse-cache", ..])
                {
                    string path = desktop.Args.Length > 1 ? desktop.Args[1] : "RomVault3_3.Cache";
                    desktop.MainWindow = new CacheBrowserWindow(path);
                    base.OnFrameworkInitializationCompleted();
                    return;
                }

                // Keep the app alive while we swap the splash screen for the main window.
                desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

                var splashViewModel = new SplashViewModel();
                var splash = new SplashWindow { DataContext = splashViewModel };

                desktop.MainWindow = splash;
                splash.Show();

                _ = StartupAsync(desktop, splash, splashViewModel);
            }

            base.OnFrameworkInitializationCompleted();
        }


        /// <summary>
        /// Performs the expensive start-up work while the splash screen is visible.
        /// Runs on a background thread, so do not touch UI objects here.
        /// </summary>
        private static async Task LoadAsync(IProgress<string> progress, CancellationToken cancellationToken = default)
        {
            progress.Report("Loading DAT files...");
            await Task.Run(() => Thread.Sleep(100), cancellationToken);

            //TopDat.Name = "First DAT";
            //TopDat.Description = "Loaded at startup";

            progress.Report("Scanning ROMs...");
            await Task.Run(() => Thread.Sleep(100), cancellationToken);

            //TopDat1.Name = "Second DAT";
            //TopDat1.Description = "Loaded at startup";

            progress.Report("Ready.");
        }

        private static async Task StartupAsync(
            IClassicDesktopStyleApplicationLifetime desktop,
            SplashWindow splash,
            SplashViewModel splashViewModel)
        {
            var viewModel = new MainWindowViewModel();

            // Add-in (Fight Club / AirDC) settings are stored in the RomVault config file (as in the WinForms Program.Main).
            // Must be hooked before LoadAsync reads the settings.
            RomVaultCore.Settings.readSettings += Extensions.ExtHelper.readSettings;
            RomVaultCore.Settings.writeSettings +=  Extensions.ExtHelper.writeSettings;

            // MIA add-in hooks (as in the WinForms Program.Main): report found MIA files, and re-apply MIA after a DAT update.
            RomVaultCore.RvDB.RvFile.sendMIA += Extensions.MIA.SendMIAFound;
            RomVaultCore.ReadDat.DatUpdate.UpdateMIAExternal += Extensions.MIA.UpdateMIA;
            RomVaultCore.ReportError.SendErrorMessageExternalLink += Extensions.ExtHelper.SendErrorMessage;
            SettingsViewModel.KeyValidator = Extensions.ExtHelper.ValidateKey;

            try
            {
                var progress = new Progress<string>(message => splashViewModel.Status = message);
                var workerProgress = new Progress<object>(splashViewModel.Report);
                await viewModel.LoadAsync(progress, workerProgress);
                Extensions.ExtHelper.StartUpChecks(typeof(App).Assembly.GetName().Version ?? new Version(0, 0, 0, 0));
                await LoadAsync(progress);
            }
            catch (Exception ex)
            {
                splashViewModel.Status = "Startup failed: " + ex.Message;
                return;
            }

            await splash.FadeOutAsync();

            var mainWindow = new MainWindowView { DataContext = viewModel };
            Extensions.ExtHelper.AddIns(mainWindow, () => viewModel.Working, viewModel.UpdateDats, viewModel.UpdateMIAFromExtension);

            desktop.MainWindow = mainWindow;
            desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;

            mainWindow.Show();
            splash.Close();
        }
    }
}