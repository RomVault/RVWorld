using Avalonia.Controls;
using Avalonia.Input;
using RomVaultCore.RvDB;
using RomVaultCore;
using System.IO;
using RVUtils;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace RomVaultAv.Views;

public partial class CacheBrowserWindow : Window
{
    private readonly CancellationTokenSource _stop = new();
    private readonly Stack<(CacheEntry Folder, int Page)> _parents = new();
    private CacheBrowser? _browser;
    private CacheEntry _folder;
    private int _page;
    private bool _busy;
    private string? _readOnlyReason;

    public CacheBrowserWindow()
    {
        InitializeComponent();
        SetupActions();
        Up.Click += (_, _) => Navigate(_parents.Pop());
        Previous.Click += (_, _) => Navigate((_folder, _page - 1));
        Next.Click += (_, _) => Navigate((_folder, _page + 1));
        OpenEntry.Click += (_, _) => OpenSelected();
        Entries.DoubleTapped += (_, _) => OpenSelected();
        Entries.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) OpenSelected();
        };
        Entries.SelectionChanged += (_, _) => ShowDetails();
        Closed += (_, _) =>
        {
            _stop.Cancel();
            if (!_busy) _browser?.Dispose();
        };
    }

    public CacheBrowserWindow(string? path) : this()
    {
        Location.Text = path ?? "Configured cache";
        Opened += async (_, _) =>
        {
            var progress = new Progress<int>(percent =>
            {
                if (_browser == null) Details.Text = $"Indexing cache… {percent}%";
            });
            Details.Text = "Indexing cache…";
            try
            {
                _browser = await Task.Run(() => OpenCache(path, progress));
                if (_stop.IsCancellationRequested)
                    _browser.Dispose();
                else
                    Navigate((_browser.Root, 0));
            }
            catch (Exception ex)
            {
                Details.Text = ex.Message;
            }
        };
    }

    private CacheBrowser OpenCache(string? path, IProgress<int> progress)
    {
        // The standalone process resolves relative mappings from the config
        // directory's parent. Opening a backup must not make it the live cache.
        if (path != null)
        {
            path = Path.GetFullPath(path);
            string? folder = Path.GetDirectoryName(path);
            if (folder != null && File.Exists(Path.Combine(folder, "config", "RomVault3cfg.xml")))
                Environment.CurrentDirectory = folder;
        }

        try
        {
            Settings.rvSettings = Settings.SetDefaults(out string warning);
            path ??= Settings.rvSettings.CacheFile;
            if (!string.IsNullOrEmpty(warning))
                _readOnlyReason = "Resolve duplicate rules in the RomVault settings before editing.";
        }
        catch (Exception ex) when (path != null)
        {
            Settings.rvSettings = null;
            _readOnlyReason = ex.Message;
        }

        var browser = new CacheBrowser(path, _stop.Token, progress);
        if (!browser.IsConfiguredCache)
            _readOnlyReason ??= "Open the configured cache to scan or repair.";
        return browser;
    }

    private void OpenSelected()
    {
        if (_busy || Entries.SelectedItem is not CacheEntry { IsDirectory: true } child) return;
        _parents.Push((_folder, _page));
        Navigate((child, 0));
    }

    private async void Navigate((CacheEntry Folder, int Page) target)
    {
        if (_browser == null || _busy) return;

        _busy = true;
        Actions.IsEnabled = Navigation.IsEnabled = Entries.IsEnabled = false;
        try
        {
            var rows = await Task.Run(() => _browser.ReadPage(target.Folder, target.Page, _stop.Token));
            if (_stop.IsCancellationRequested) return;
            (_folder, _page) = target;
            Entries.ItemsSource = rows;
            Up.IsEnabled = _parents.Count > 0;
            Previous.IsEnabled = _page > 0;
            int pages = Math.Max(1, (_folder.Children - 1) / CacheBrowser.PageSize + 1);
            Next.IsEnabled = _page + 1 < pages;
            PageNumber.Text = $"Page {_page + 1:N0} of {pages:N0}";
            Location.Text = string.Join(" / ", _parents.Reverse().Select(p => p.Folder.Name)
                .Append(_folder.Name).Prepend("Cache").Where(name => !string.IsNullOrEmpty(name)));
            Navigation.IsEnabled = Entries.IsEnabled = true;
            if (rows.Length > 0)
            {
                Entries.SelectedIndex = 0;
                Entries.ScrollIntoView(rows[0], Entries.Columns[0]);
            }
            ShowDetails();
            ShowSelection();
        }
        catch (Exception ex)
        {
            Details.Text = ex.Message;
            _browser.Dispose();
        }
        finally
        {
            _busy = false;
            if (_stop.IsCancellationRequested) _browser.Dispose();
        }
    }

    private void ShowDetails()
    {
        CacheEntry row = Entries.SelectedItem is CacheEntry entry ? entry : _folder;
        UpdateToggle();
        OpenEntry.IsEnabled = Entries.SelectedItem != null && row.IsDirectory;
        Details.Text = row.IsDirectory
            ? $"{row.Children:N0} entries  •  {row.Files:N0} files  •  {row.Present:N0} present  •  {row.Missing:N0} missing from DAT sets"
            : $"CRC32  {row.CRC.ToHexString()}    SHA-1  {row.SHA1.ToHexString()}    MD5  {row.MD5.ToHexString()}";
    }
}
