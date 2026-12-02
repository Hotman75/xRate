using System.ComponentModel;
using Microsoft.UI.Xaml.Controls;
using xRate.App.Controls;
using xRate.Core.Settings;
using xRate.Presentation.ViewModels;

namespace xRate.App.Views;

/// <summary>
/// "Fees" section (phase 7b §2, T19): fee in percent, preset list and hint. The owner assigns <see cref="ViewModel"/>
/// (Settings panel, or the editor of the « Fee 2.5% » pill of <see cref="RateContextBar"/>) and disposes it.
/// The preset ComboBox is filled in code (ComboBoxItem.Tag = <see cref="FeePreset"/>) and follows
/// <see cref="FeesViewModel.Preset"/> both ways.
/// </summary>
public sealed partial class FeesSection : UserControl
{
    private FeesViewModel? _viewModel;
    private bool _syncing;

    public FeesSection()
    {
        InitializeComponent();
        // Phase 8 (8.4): percent in the culture of the numbers, "1,5" and "1.5" accepted.
        FeeBox.NumberFormatter = new CultureNumberFormatter();
        FeeBox.Minimum = FeesViewModel.MinPercent;
        FeeBox.Maximum = FeesViewModel.MaxPercent;
    }

    /// <summary>ViewModel bound with compiled x:Bind.</summary>
    public FeesViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            if (ReferenceEquals(_viewModel, value)) return;
            if (_viewModel is not null) _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _viewModel = value;
            if (_viewModel is not null) _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            Bindings?.Update();
            FillPresets();
        }
    }

    /// <summary>Puts the focus on the fee box (editor of the pill just opened).</summary>
    public void FocusFee() => FeeBox.Focus(Microsoft.UI.Xaml.FocusState.Programmatic);

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(FeesViewModel.Preset)) SelectPreset();
    }

    private void FillPresets()
    {
        _syncing = true;
        try
        {
            PresetBox.Items.Clear();
            if (_viewModel is null) return;
            foreach (FeePreset preset in FeesViewModel.Presets)
            {
                PresetBox.Items.Add(new ComboBoxItem { Content = _viewModel.PresetName(preset), Tag = preset });
            }
        }
        finally
        {
            _syncing = false;
        }
        SelectPreset();
    }

    private void SelectPreset()
    {
        if (_viewModel is null) return;
        _syncing = true;
        try
        {
            foreach (object item in PresetBox.Items)
            {
                if (item is ComboBoxItem { Tag: FeePreset preset } && preset == _viewModel.Preset)
                {
                    PresetBox.SelectedItem = item;
                    return;
                }
            }
            PresetBox.SelectedItem = null;
        }
        finally
        {
            _syncing = false;
        }
    }

    private void OnPresetSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing || _viewModel is null) return;
        if (PresetBox.SelectedItem is ComboBoxItem { Tag: FeePreset preset } && preset != _viewModel.Preset)
        {
            _viewModel.Preset = preset;
        }
    }
}
