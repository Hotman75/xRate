using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using xRate.Core.History;

namespace xRate.App.Controls;

/// <summary>
/// Range segments of the history chart (1W / 1M / 1Y / 5Y). <see cref="SelectedRange"/> reflects the value
/// (bind it OneWay to ChartViewModel.Range); <see cref="SelectedRangeChanged"/> is raised only when the user
/// picks another segment (forward it to the range command). Setting <see cref="SelectedRange"/> from code
/// does not raise the event.
/// </summary>
public sealed partial class RangeSelector : UserControl
{
    /// <summary>Identifies the <see cref="SelectedRange"/> dependency property.</summary>
    public static readonly DependencyProperty SelectedRangeProperty = DependencyProperty.Register(
        nameof(SelectedRange), typeof(HistoryRange), typeof(RangeSelector),
        new PropertyMetadata(HistoryRange.Month, OnSelectedRangeChanged));

    private bool _syncing;

    public RangeSelector()
    {
        InitializeComponent();
        SyncChecked();
    }

    /// <summary>Raised with the new range when the user selects a segment (click, touch, keyboard).</summary>
    public event EventHandler<HistoryRange>? SelectedRangeChanged;

    /// <summary>Selected range (Month by default).</summary>
    public HistoryRange SelectedRange
    {
        get => (HistoryRange)GetValue(SelectedRangeProperty);
        set => SetValue(SelectedRangeProperty, value);
    }

    private static void OnSelectedRangeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((RangeSelector)d).SyncChecked();

    private void SyncChecked()
    {
        _syncing = true;
        try
        {
            SegmentFor(SelectedRange).IsChecked = true;
        }
        finally
        {
            _syncing = false;
        }
    }

    private RadioButton SegmentFor(HistoryRange range) => range switch
    {
        HistoryRange.Week => WeekSegment,
        HistoryRange.Year => YearSegment,
        HistoryRange.FiveYears => FiveYearsSegment,
        _ => MonthSegment,
    };

    private void OnSegmentChecked(object sender, RoutedEventArgs e)
    {
        if (_syncing) return;
        HistoryRange range = ReferenceEquals(sender, WeekSegment) ? HistoryRange.Week
            : ReferenceEquals(sender, YearSegment) ? HistoryRange.Year
            : ReferenceEquals(sender, FiveYearsSegment) ? HistoryRange.FiveYears
            : HistoryRange.Month;
        if (range == SelectedRange) return;
        SetValue(SelectedRangeProperty, range);
        SelectedRangeChanged?.Invoke(this, range);
    }
}
