using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using RomVaultAv.Helper;
using RomVaultAv.ViewModels;
using RomVaultCore;
using RVNkds;
using System;
using System.IO;

namespace RomVaultAv.Views;

public partial class NkdsView : Window
{
    private NkdsViewModel Model => (NkdsViewModel)DataContext!;

    public NkdsView() => InitializeComponent();

    protected override async void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        MappingWarning.IsVisible = Settings.rvSettings.DirMappings.Exists(m =>
            m.DirKey.StartsWith("RomVault" + Path.DirectorySeparatorChar, StringComparison.Ordinal) &&
            !string.IsNullOrWhiteSpace(m.DirPath));
        if (Model.HasProfile && !Model.Busy)
            await Model.RefreshCommand.ExecuteAsync(null);
    }

    private async void Browse(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string field })
            return;
        string? current = field switch
        {
            "Store" => Model.Store,
            "View" => Model.View,
            "Scratch" => Model.Scratch,
            _ => Path.GetDirectoryName(Model.Destination)
        };
        string? path = await FolderPicker.PickFolderAsync(this,
            field == "Destination" ? "Choose parent of the new destination folder" : "Choose folder", current);
        if (path == null)
            return;
        switch (field)
        {
            case "Store": Model.Store = path; break;
            case "View": Model.View = path; break;
            case "Scratch": Model.Scratch = path; break;
            case "Destination": Model.Destination = Path.Combine(path, $"RV-{Model.Selected?.Key}"); break;
        }
    }

    private async void BrowseExecutable(object? sender, RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Choose the nkds executable", AllowMultiple = false
        });
        if (files.Count == 1 && files[0].TryGetLocalPath() is string path)
            Model.Executable = path;
    }

    private async void CreateWorkingCopy(object? sender, RoutedEventArgs e)
    {
        string destination = Model.Destination;
        await Model.CheckoutCommand.ExecuteAsync(null);
        if (Model.Failed)
            return;
        if (NkdsPaths.Same(Model.Root, Path.TrimEndingDirectorySeparator(Path.GetFullPath(destination))))
        {
            Model.Status = "The linked files are at your existing ROM root. Run a fresh ROM scan.";
            return;
        }
        var mapping = new DirectoryMappingsView("RomVault", true);
        mapping.ViewModel!.DirLocation = destination;
        await mapping.ShowDialog(this);
        await Model.RefreshCommand.ExecuteAsync(null);
        if (!Model.Failed)
            Model.Status = NkdsPaths.Same(Model.Root, Path.TrimEndingDirectorySeparator(Path.GetFullPath(destination)))
                ? "ROM root updated. Run a fresh ROM scan before finding or applying fixes."
                : $"Created a linked copy at {destination}. The ROM root is unchanged.";
    }

    private void Done(object? sender, RoutedEventArgs e) => Close();

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        if (Model.Busy && !Model.CanBackground)
            e.Cancel = true;
        else if (Model.Configuring)
            Model.CancelFolders();
        base.OnClosing(e);
    }
}
