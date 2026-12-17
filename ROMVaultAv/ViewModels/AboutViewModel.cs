using System;
using System.IO;

namespace RomVaultAv.ViewModels;

/// <summary>
/// Port of RomVault's FrmHelpAbout.
/// </summary>
public class AboutViewModel : ViewModelBase
{
    public const string WebsiteUrl = "http://www.romvault.com/";
    public const string DonateUrl = "http://paypal.me/romvault";

    /// <summary>
    /// Application version in RomVault's format: Major.Minor.Build, plus " WIP{Revision}" for work-in-progress builds.
    /// </summary>
    public static string AppVersion { get; } = BuildVersion();

    public string Title { get; } = "Version " + AppVersion + " : " + Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);

    public string VersionText { get; } = "Version " + AppVersion;

    public Uri WebsiteUri { get; } = new Uri(WebsiteUrl);

    public Uri DonateUri { get; } = new Uri(DonateUrl);

    private static string BuildVersion()
    {
        Version version = typeof(AboutViewModel).Assembly.GetName().Version ?? new Version(0, 0, 0, 0);
        string text = $"{version.Major}.{version.Minor}.{version.Build}";
        if (version.Revision > 0)
            text += $" WIP{version.Revision}";
        return text;
    }
}
