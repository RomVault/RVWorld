using CommunityToolkit.Mvvm.ComponentModel;
using RomVaultCore;
using System;
using System.IO;

namespace RomVaultAv.ViewModels;

/// <summary>
/// Port of RomVault's FrmSplashScreen.
/// </summary>
public partial class SplashViewModel : ViewModelBase
{
    public string VersionText { get; } = $"Version {AboutViewModel.AppVersion} : {Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory)}";

    [ObservableProperty]
    public partial string Status { get; set; } = "";

    [ObservableProperty]
    public partial double ProgressMaximum { get; set; } = 100;

    [ObservableProperty]
    public partial double ProgressValue { get; set; }

    /// <summary>
    /// Handles ThreadWorker progress messages, as FrmSplashScreen.BgwProgressChanged does. Call on the UI thread.
    /// </summary>
    public void Report(object e)
    {
        switch (e)
        {
            case int percent:
                if (percent >= 0 && percent <= ProgressMaximum)
                    ProgressValue = percent;
                break;
            case bgwSetRange range:
                ProgressMaximum = range.MaxVal;
                ProgressValue = 0;
                break;
            case bgwText text:
                Status = text.Text;
                break;
        }
    }
}