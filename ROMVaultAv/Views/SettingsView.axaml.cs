using Avalonia.Controls;
using RomVaultAv.ViewModels;
using System;
using System.Threading.Tasks;

namespace RomVaultAv.Views;

public partial class SettingsView : Window
{
    private SettingsViewModel? _viewModel;

    public SettingsView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        DataContext = new SettingsViewModel();
    }

    public SettingsViewModel? ViewModel => _viewModel;

    /// <summary>
    /// Loads the current <see cref="RomVaultCore.Settings.rvSettings"/> into the dialog.
    /// </summary>
    public void Load()
    {
        _viewModel?.Load();
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        DetachViewModel();

        _viewModel = DataContext as SettingsViewModel;
        if (_viewModel is not null)
        {
            _viewModel.CloseRequested += OnCloseRequested;
            _viewModel.ShowMessageAsync = ShowMessageAsync;
            _viewModel.PickFolderAsync = PickFolderAsync;
        }
    }

    private void DetachViewModel()
    {
        if (_viewModel is null)
            return;

        _viewModel.CloseRequested -= OnCloseRequested;
        _viewModel.ShowMessageAsync = null;
        _viewModel.PickFolderAsync = null;
    }

    private void OnCloseRequested(object? sender, EventArgs e)
    {
        Close();
    }

    private Task ShowMessageAsync(string text, string caption)
    {
        return Helper.MessageBox.ShowAsync(this, text, caption);
    }

    private Task<string?> PickFolderAsync(string? currentLocation)
    {
        return Helper.FolderPicker.PickFolderAsync(this, "Select a folder for DAT Root", currentLocation);
    }

    protected override void OnClosed(EventArgs e)
    {
        DataContextChanged -= OnDataContextChanged;
        DetachViewModel();

        base.OnClosed(e);
    }
}
