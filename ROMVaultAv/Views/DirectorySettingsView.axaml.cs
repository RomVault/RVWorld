using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using RomVaultAv.ViewModels;
using System;
using System.ComponentModel;
using System.Threading.Tasks;

namespace RomVaultAv.Views;

public partial class DirectorySettingsView : Window
{
    private DirectorySettingsViewModel? _viewModel;

    public DirectorySettingsView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        DataContext = new DirectorySettingsViewModel();
    }

    /// <param name="location">Tree directory key to edit, e.g. "RomVault".</param>
    /// <param name="singleRuleMode">True when opened for a single tree directory (compact, with Delete); false for the full rules list.</param>
    public DirectorySettingsView(string location, bool singleRuleMode) : this()
    {
        SetLocation(location);
        SetDisplayType(singleRuleMode);
    }

    public DirectorySettingsViewModel? ViewModel => _viewModel;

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
            MinHeight = 600;
            Height = 700;
        }
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        DetachViewModel();

        _viewModel = DataContext as DirectorySettingsViewModel;
        if (_viewModel is not null)
        {
            _viewModel.CloseRequested += OnCloseRequested;
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            _viewModel.ShowMessageAsync = ShowMessageAsync;
        }
    }

    private void DetachViewModel()
    {
        if (_viewModel is null)
            return;

        _viewModel.CloseRequested -= OnCloseRequested;
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _viewModel.ShowMessageAsync = null;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Keep a category moved with the up/down buttons in view.
        if (e.PropertyName == nameof(DirectorySettingsViewModel.SelectedCategoryIndex) && _viewModel is { SelectedCategoryIndex: >= 0 } vm)
        {
            CategoryList.ScrollIntoView(vm.SelectedCategoryIndex);
        }
    }

    private void OnCloseRequested(object? sender, EventArgs e)
    {
        Close();
    }

    private Task ShowMessageAsync(string text, string caption)
    {
        return Helper.MessageBox.ShowAsync(this, text, caption);
    }

    private void RulesGrid_DoubleTapped(object? sender, TappedEventArgs e)
    {
        // Only rows count; ignore double-clicks on headers or empty space.
        DataGridRow? row = (e.Source as Visual)?.FindAncestorOfType<DataGridRow>(includeSelf: true);
        if (row?.DataContext is DatRuleItem item)
        {
            _viewModel?.EditRule(item);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        DataContextChanged -= OnDataContextChanged;
        DetachViewModel();

        base.OnClosed(e);
    }
}
