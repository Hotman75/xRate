using System;
using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using xRate.Presentation.ViewModels;

namespace xRate.App.Controls;

/// <summary>
/// Compare chip under the chart (docs/v2/RETOURS-TESTS.md §1.2): toggle of one currency's curve. Active: color dot of
/// the curve (slot 1 to 4, visual states Slot0 to Slot4), code and value; inactive: code only, muted. Disabled by the
/// 4-curve limit (<see cref="CompareChipViewModel.CanToggle"/>). AutomationId CompareChip_{CODE} (on the ToggleButton: UIA Toggle and Enabled patterns).
/// The state is applied from <see cref="Chip"/> by code (it follows its property changes while the chip is loaded);
/// the toggle flips its own IsChecked on click, so it is put back on <see cref="CompareChipViewModel.IsActive"/> once the
/// command ran (the last active curve refuses the click). In contrast themes the dot becomes a 20 px stroke sample with
/// the series pattern (<see cref="ComparisonStrokeStyle"/>).
/// </summary>
public sealed partial class ComparisonChip : UserControl
{
    private CompareChipViewModel? _chip;
    private ComparisonSeriesViewModel? _series;
    private bool _loaded;
    private bool _contrastWatched;

    public ComparisonChip()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    /// <summary>Chip of the currency (ChartViewModel.CompareChips item).</summary>
    /// <remarks>CLR property assigned by compiled x:Bind (no boxing into WinRT).</remarks>
    public CompareChipViewModel? Chip
    {
        get => _chip;
        set
        {
            if (ReferenceEquals(_chip, value)) return;
            if (_loaded) Unobserve();
            _chip = value;
            if (_loaded) Observe();
            ApplyAll();
        }
    }

    // ---------- Lifetime ----------

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_loaded) return;
        _loaded = true;
        if (!_contrastWatched)
        {
            _contrastWatched = true;
            HighContrastWatcher.Changed += OnHighContrastChanged;
        }
        Observe();
        ApplyAll();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _loaded = false;
        Unobserve();
        if (!_contrastWatched) return;
        _contrastWatched = false;
        HighContrastWatcher.Changed -= OnHighContrastChanged;
    }

    private void Observe()
    {
        if (_chip is null) return;
        _chip.PropertyChanged += OnChipPropertyChanged;
        ObserveSeries();
    }

    private void Unobserve()
    {
        if (_chip is not null) _chip.PropertyChanged -= OnChipPropertyChanged;
        if (_series is not null) _series.PropertyChanged -= OnSeriesPropertyChanged;
        _series = null;
    }

    private void ObserveSeries()
    {
        var series = _chip?.Series;
        if (ReferenceEquals(series, _series)) return;
        if (_series is not null) _series.PropertyChanged -= OnSeriesPropertyChanged;
        _series = series;
        if (_series is not null) _series.PropertyChanged += OnSeriesPropertyChanged;
    }

    private void OnChipPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(CompareChipViewModel.Series) or null) ObserveSeries();
        ApplyAll();
    }

    private void OnSeriesPropertyChanged(object? sender, PropertyChangedEventArgs e) => ApplyAll();

    // Raised off the UI thread; the callback may run after the window closed.
    private void OnHighContrastChanged(object? sender, EventArgs e) =>
        DispatcherQueue?.TryEnqueue(() =>
        {
            if (!IsLoaded) return;
            try
            {
                ApplyAll();
            }
            catch (System.Runtime.InteropServices.COMException ex)
            {
                System.Diagnostics.Debug.WriteLine($"ComparisonChip: state not updated: {ex.Message}");
            }
        });

    // The toggle flips its own IsChecked on click: run the command, then put it back on the state of the chip.
    private void OnToggleClick(object sender, RoutedEventArgs e)
    {
        if (_chip is { } chip && chip.ToggleCommand.CanExecute(null)) chip.ToggleCommand.Execute(null);
        DispatcherQueue?.TryEnqueue(() =>
        {
            if (_chip is { } current) Toggle.IsChecked = current.IsActive;
        });
    }

    // ---------- State ----------

    private void ApplyAll()
    {
        if (_chip is not { } chip)
        {
            AutomationProperties.SetAutomationId(Toggle, "CompareChip");
            return;
        }

        int slot = Math.Clamp(chip.Slot, 0, 4);
        AutomationProperties.SetAutomationId(Toggle, "CompareChip_" + chip.Code);
        AutomationProperties.SetName(Toggle, chip.AccessibleName);
        Toggle.IsChecked = chip.IsActive;
        Toggle.IsEnabled = chip.CanToggle;
        ToolTipService.SetToolTip(Toggle, string.IsNullOrEmpty(chip.HelpText) ? null : chip.HelpText);
        // Tooltips do not show on a disabled control: expose the same text to UI Automation.
        AutomationProperties.SetHelpText(Toggle, chip.HelpText ?? string.Empty);
        CodeText.Text = chip.Code;

        VisualStateManager.GoToState(this, "Slot" + slot, useTransitions: false);
        bool contrast = HighContrastWatcher.IsOn;
        SwatchHost.Visibility = slot > 0 ? Visibility.Visible : Visibility.Collapsed;
        SwatchDot.Visibility = contrast ? Visibility.Collapsed : Visibility.Visible;
        SwatchLine.Visibility = contrast ? Visibility.Visible : Visibility.Collapsed;
        ComparisonStrokeStyle.Apply(SwatchLine, Math.Max(0, slot - 1), contrast);

        // Slots are reassigned later by LoadAsync: only show the series when it is the chip's own currency.
        var series = chip.Series is { } s && string.Equals(s.Code, chip.Code, StringComparison.OrdinalIgnoreCase) ? s : null;
        string value = chip.IsActive ? series?.ValueText ?? string.Empty : string.Empty;
        string status = chip.IsActive ? series?.StatusText ?? string.Empty : string.Empty;
        ValueTextBlock.Text = value;
        ValueTextBlock.Visibility = value.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        StatusTextBlock.Text = status;
        StatusTextBlock.Visibility = status.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }
}
