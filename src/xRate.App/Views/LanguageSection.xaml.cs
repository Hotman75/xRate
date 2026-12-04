using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using xRate.Presentation.Localization;
using xRate.Presentation.ViewModels;

namespace xRate.App.Views;

/// <summary>
/// "Language" settings section (phase 8, T9). The list is filled in code (one <see cref="ComboBoxItem"/> per
/// <see cref="LanguageViewModel.Options"/>, <c>Language</c> set to the option's tag so each native name gets the
/// right font fallback) and follows <see cref="LanguageViewModel.SelectedOption"/> both ways. The owner (Settings
/// panel) assigns <see cref="ViewModel"/> and disposes it.
/// </summary>
public sealed partial class LanguageSection : UserControl
{
    private LanguageViewModel? _viewModel;
    private bool _syncing;

    public LanguageSection()
    {
        InitializeComponent();
    }

    /// <summary>ViewModel bound with compiled x:Bind.</summary>
    public LanguageViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            if (ReferenceEquals(_viewModel, value)) return;
            if (_viewModel is not null) _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _viewModel = value;
            if (_viewModel is not null) _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            Bindings?.Update();
            FillOptions();
        }
    }

    // ---------- x:Bind function ----------

    internal static Visibility RestartVisibility(bool isRestartRequired) =>
        isRestartRequired ? Visibility.Visible : Visibility.Collapsed;

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LanguageViewModel.SelectedOption)) SelectCurrent();
    }

    private void FillOptions()
    {
        _syncing = true;
        try
        {
            LanguageBox.Items.Clear();
            if (_viewModel is null) return;
            foreach (LanguageOption option in _viewModel.Options)
            {
                var item = new ComboBoxItem { Content = option.DisplayName, Tag = option };
                if (option.Tag is { } tag) item.Language = tag;
                LanguageBox.Items.Add(item);
            }
        }
        finally
        {
            _syncing = false;
        }
        SelectCurrent();
    }

    private void SelectCurrent()
    {
        if (_viewModel is null) return;
        _syncing = true;
        try
        {
            int index = _viewModel.SelectedIndex;
            LanguageBox.SelectedIndex = index >= 0 && index < LanguageBox.Items.Count ? index : -1;
        }
        finally
        {
            _syncing = false;
        }
    }

    private void OnLanguageSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing || _viewModel is null) return;
        if (LanguageBox.SelectedItem is ComboBoxItem { Tag: LanguageOption option } && option != _viewModel.SelectedOption)
        {
            _viewModel.SelectedOption = option;
        }
    }
}
