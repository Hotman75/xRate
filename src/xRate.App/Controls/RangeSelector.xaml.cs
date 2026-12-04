using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using xRate.Core.History;

namespace xRate.App.Controls;

/// <summary>
/// Range segments of the history chart (phase 11: 1W / 1M / 3M / 1Y / 5Y / Max, order of HistoryRangeLadder.Steps). <see cref="SelectedRange"/> reflects the value
/// (bind it OneWay to ChartViewModel.Range); <see cref="SelectedRangeChanged"/> is raised only when the user
/// picks another segment (forward it to the range command). Setting <see cref="SelectedRange"/> from code
/// does not raise the event.
/// Phase 7b (T21): optional « Custom » segment (<see cref="IsCustomAvailable"/>, hidden by default). While
/// <see cref="IsCustom"/> is true it is the checked segment and picking any preset (even the current one) raises
/// <see cref="SelectedRangeChanged"/>; a click on it raises <see cref="CustomRequested"/> (the owner opens its editor at
/// <see cref="CustomAnchor"/> and calls <see cref="SyncSelection"/> if the editor closes without applying).
/// </summary>
public sealed partial class RangeSelector : UserControl
{
    /// <summary>Identifies the <see cref="SelectedRange"/> dependency property.</summary>
    public static readonly DependencyProperty SelectedRangeProperty = DependencyProperty.Register(
        nameof(SelectedRange), typeof(HistoryRange), typeof(RangeSelector),
        new PropertyMetadata(HistoryRange.Month, OnSelectedRangeChanged));

    /// <summary>Identifies the <see cref="IsCustomAvailable"/> dependency property.</summary>
    public static readonly DependencyProperty IsCustomAvailableProperty = DependencyProperty.Register(
        nameof(IsCustomAvailable), typeof(bool), typeof(RangeSelector),
        new PropertyMetadata(false, (d, _) => ((RangeSelector)d).UpdateCustomVisibility()));

    /// <summary>Identifies the <see cref="IsCustom"/> dependency property.</summary>
    public static readonly DependencyProperty IsCustomProperty = DependencyProperty.Register(
        nameof(IsCustom), typeof(bool), typeof(RangeSelector),
        new PropertyMetadata(false, OnSelectedRangeChanged));

    /// <summary>Identifies the <see cref="CustomText"/> dependency property.</summary>
    public static readonly DependencyProperty CustomTextProperty = DependencyProperty.Register(
        nameof(CustomText), typeof(string), typeof(RangeSelector), new PropertyMetadata("Custom"));

    private bool _syncing;
    private bool _holdSync;

    public RangeSelector()
    {
        InitializeComponent();
        SyncChecked();
    }

    /// <summary>Raised with the new range when the user selects a segment (click, touch, keyboard).</summary>
    public event EventHandler<HistoryRange>? SelectedRangeChanged;

    /// <summary>Phase 7b: raised when the user activates the « Custom » segment (click, touch, Space).</summary>
    public event EventHandler? CustomRequested;

    /// <summary>Selected range (Month by default).</summary>
    public HistoryRange SelectedRange
    {
        get => (HistoryRange)GetValue(SelectedRangeProperty);
        set => SetValue(SelectedRangeProperty, value);
    }

    /// <summary>Phase 7b: shows the « Custom » segment (false by default: four segments, as before).</summary>
    public bool IsCustomAvailable
    {
        get => (bool)GetValue(IsCustomAvailableProperty);
        set => SetValue(IsCustomAvailableProperty, value);
    }

    /// <summary>Phase 7b: a free range is shown (bind it OneWay to ChartViewModel.IsCustomRange).</summary>
    public bool IsCustom
    {
        get => (bool)GetValue(IsCustomProperty);
        set => SetValue(IsCustomProperty, value);
    }

    /// <summary>Phase 7b: accessible name and tooltip of the « Custom » segment.</summary>
    public string CustomText
    {
        get => (string)GetValue(CustomTextProperty);
        set => SetValue(CustomTextProperty, value);
    }

    /// <summary>Phase 7b: element under which the free range editor opens (the « Custom » segment).</summary>
    public FrameworkElement CustomAnchor => CustomSegment;

    /// <summary>Checks the segment matching <see cref="IsCustom"/> and <see cref="SelectedRange"/> again (editor closed without applying).</summary>
    public void SyncSelection() => SyncChecked();

    private static void OnSelectedRangeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((RangeSelector)d).SyncChecked();

    private void UpdateCustomVisibility()
    {
        CustomSegment.Visibility = IsCustomAvailable ? Visibility.Visible : Visibility.Collapsed;
        SyncChecked();
    }

    private void SyncChecked()
    {
        if (_holdSync) return;
        _syncing = true;
        try
        {
            if (IsCustom && IsCustomAvailable) CustomSegment.IsChecked = true;
            else if (SegmentFor(SelectedRange) is { } segment) segment.IsChecked = true;
            else UncheckAll();
        }
        finally
        {
            _syncing = false;
        }
    }

    /// <summary>Segment of each preset range (phase 11: exhaustive, no fallback segment); null for an unknown value.</summary>
    private RadioButton? SegmentFor(HistoryRange range) => range switch
    {
        HistoryRange.Week => WeekSegment,
        HistoryRange.Month => MonthSegment,
        HistoryRange.ThreeMonths => ThreeMonthsSegment,
        HistoryRange.Year => YearSegment,
        HistoryRange.FiveYears => FiveYearsSegment,
        HistoryRange.Max => MaxSegment,
        _ => null,
    };

    /// <summary>Preset range of a segment (phase 11: exhaustive); null for any other sender.</summary>
    private HistoryRange? RangeOf(object sender) =>
        ReferenceEquals(sender, WeekSegment) ? HistoryRange.Week
        : ReferenceEquals(sender, MonthSegment) ? HistoryRange.Month
        : ReferenceEquals(sender, ThreeMonthsSegment) ? HistoryRange.ThreeMonths
        : ReferenceEquals(sender, YearSegment) ? HistoryRange.Year
        : ReferenceEquals(sender, FiveYearsSegment) ? HistoryRange.FiveYears
        : ReferenceEquals(sender, MaxSegment) ? HistoryRange.Max
        : null;

    /// <summary>Unknown range value (never written by the app): no segment checked rather than a wrong one.</summary>
    private void UncheckAll()
    {
        foreach (var child in SegmentsPanel.Children)
        {
            if (child is RadioButton button) button.IsChecked = false;
        }
    }

    private void OnSegmentChecked(object sender, RoutedEventArgs e)
    {
        if (_syncing || RangeOf(sender) is not { } range) return;
        // Phase 7b: leaving a free range for the remembered preset is a change too.
        if (range == SelectedRange && !IsCustom) return;
        // Phase 7b: leaves the free range locally too; the segment just checked is already the right one.
        _holdSync = true;
        try
        {
            if (IsCustom) SetValue(IsCustomProperty, false);
            SetValue(SelectedRangeProperty, range);
        }
        finally
        {
            _holdSync = false;
        }
        SelectedRangeChanged?.Invoke(this, range);
    }

    private void OnCustomClick(object sender, RoutedEventArgs e)
    {
        if (_syncing || !IsCustomAvailable) return;
        CustomRequested?.Invoke(this, EventArgs.Empty);
    }
}
