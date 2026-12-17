using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using RomVaultAv.ViewModels;
using System;
using System.Threading.Tasks;

namespace RomVaultAv.Views;

public partial class DirectoryMappingsView : Window
{
    private DirectoryMappingsViewModel? _viewModel;

    public DirectoryMappingsView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        DataContext = new DirectoryMappingsViewModel();
    }

    /// <param name="location">Tree directory key to edit, e.g. "RomVault".</param>
    /// <param name="singleRuleMode">True when opened for a single tree directory (compact, with Delete); false for the full mappings list.</param>
    public DirectoryMappingsView(string location, bool singleRuleMode) : this()
    {
        SetLocation(location);
        SetDisplayType(singleRuleMode);
    }

    public DirectoryMappingsViewModel? ViewModel => _viewModel;

    public void SetLocation(string location)
    {
        _viewModel?.SetLocation(location);
    }

    public void SetDisplayType(bool singleRuleMode)
    {
        _viewModel?.SetDisplayType(singleRuleMode);

        CanResize = !singleRuleMode;
        if (singleRuleMode)
        {
            // An explicit Height would override SizeToContent, so clear the XAML default.
            MinHeight = 0;
            Height = double.NaN;
            SizeToContent = SizeToContent.Height;
        }
        else
        {
            SizeToContent = SizeToContent.Manual;
            MinHeight = 320;
            Height = 460;
        }
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        DetachViewModel();

        _viewModel = DataContext as DirectoryMappingsViewModel;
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
        return Helper.FolderPicker.PickFolderAsync(this, "Please select a folder for This Rom Set", currentLocation);
    }

    private void MappingsGrid_DoubleTapped(object? sender, TappedEventArgs e)
    {
        // Only rows count; ignore double-clicks on headers or empty space.
        DataGridRow? row = (e.Source as Visual)?.FindAncestorOfType<DataGridRow>(includeSelf: true);
        if (row?.DataContext is DirMappingItem item)
        {
            _viewModel?.EditMapping(item);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        DataContextChanged -= OnDataContextChanged;
        DetachViewModel();

        base.OnClosed(e);
    }
}
