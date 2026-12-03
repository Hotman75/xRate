using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Charting;
using xRate.Core.Helpers;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Formatting;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// One of the four fixed slots of the Compare chart (phase 11 §3.4): always instantiated (compiled bindings never meet
/// null), inactive when fewer series are compared. Slot 1 is the selected favorite (brand blue, locked); slots 2 to 4 are
/// the compared favorites, color by rank. Chip: dot, code, change over the window, or value at the point read; states
/// loading, unavailable ("unavailable"), stale, late start ("from Mar 2021").
/// </summary>
public sealed partial class ComparisonSeriesViewModel : ObservableObject
{
    private readonly IAppTexts _texts;
    private readonly Func<string, Task> _remove;
    private bool _isReading;

    internal ComparisonSeriesViewModel(int index, IAppTexts texts, Func<string, Task> remove)
    {
        Index = index;
        _texts = texts;
        _remove = remove;
        Geometry = MultiChartSeries.Empty(index);
    }

    /// <summary>Index of the slot, 0 to 3 (color rank; <see cref="MultiChartLayout.Series"/> index).</summary>
    public int Index { get; }

    /// <summary>Slot number, 1 to 4 (as <see cref="FavoriteRowViewModel.CompareSlot"/>).</summary>
    public int Slot => Index + 1;

    /// <summary>True for slot 1 (selected favorite): never removable from the chips.</summary>
    public bool IsPrimary => Index == 0;

    /// <summary>« Remove from comparison » (remove button of the chip).</summary>
    public string RemoveText => _texts.RemoveFromComparison;

    /// <summary>Currency code shown ("USD"); empty when the slot is unused.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanRemove))]
    [NotifyCanExecuteChangedFor(nameof(RemoveCommand))]
    public partial string Code { get; private set; } = string.Empty;

    /// <summary>The slot holds a series (chip shown).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanRemove))]
    [NotifyCanExecuteChangedFor(nameof(RemoveCommand))]
    public partial bool IsActive { get; private set; }

    /// <summary>The series of the slot is being loaded.</summary>
    [ObservableProperty]
    public partial bool IsLoading { get; private set; }

    /// <summary>Active slot without data (offline, no history for the pair): chip « unavailable », no stroke.</summary>
    [ObservableProperty]
    public partial bool IsUnavailable { get; private set; }

    /// <summary>The series comes from a stale cache (refresh failed).</summary>
    [ObservableProperty]
    public partial bool IsStale { get; private set; }

    /// <summary>The series starts more than 7 days after the chart start (drawn from its own date).</summary>
    [ObservableProperty]
    public partial bool StartsLate { get; private set; }

    /// <summary>First date of the series; null without data.</summary>
    [ObservableProperty]
    public partial DateOnly? FirstDate { get; private set; }

    /// <summary>Change over the window in percent (last point); null without data.</summary>
    [ObservableProperty]
    public partial double? Change { get; private set; }

    /// <summary>"+1.20%"; empty without data.</summary>
    [ObservableProperty]
    public partial string ChangeText { get; private set; } = string.Empty;

    /// <summary>Percent at the point read; null without reading or when the series starts later.</summary>
    [ObservableProperty]
    public partial double? ReadingPercent { get; private set; }

    /// <summary>Rate at the point read; null without reading or when the series starts later.</summary>
    [ObservableProperty]
    public partial double? ReadingRate { get; private set; }

    /// <summary>
    /// Value of the chip: change at the point read while reading (empty when the series has no value there), otherwise
    /// over the window; empty without data.
    /// </summary>
    [ObservableProperty]
    public partial string ValueText { get; private set; } = string.Empty;

    /// <summary>Second text of the chip: « unavailable », « from Mar 2021 », or empty.</summary>
    [ObservableProperty]
    public partial string StatusText { get; private set; } = string.Empty;

    /// <summary>Accessible name of the chip ("USD, +1.20%", "GBP, unavailable").</summary>
    [ObservableProperty]
    public partial string AccessibleName { get; private set; } = string.Empty;

    /// <summary>Stroke of the slot in <see cref="ComparisonViewModel.Layout"/> (empty series when unused or unavailable).</summary>
    [ObservableProperty]
    public partial MultiChartSeries Geometry { get; private set; }

    /// <summary>The chip shows a remove button (slots 2 to 4).</summary>
    public bool CanRemove => IsActive && !IsPrimary && Code.Length > 0;

    /// <summary>Removes the series from the comparison (chip remove button).</summary>
    [RelayCommand(CanExecute = nameof(CanRemove))]
    private Task RemoveAsync() => CanRemove ? _remove(Code) : Task.CompletedTask;

    /// <summary>Slot unused: chip hidden.</summary>
    internal void Clear()
    {
        Code = string.Empty;
        IsActive = false;
        IsLoading = false;
        IsUnavailable = false;
        IsStale = false;
        ApplyGeometry(MultiChartSeries.Empty(Index));
    }

    /// <summary>Slot used by <paramref name="code"/>; its series is loading or known (<see cref="ApplyGeometry"/> follows).</summary>
    internal void Assign(string code, bool isLoading, bool isUnavailable, bool isStale)
    {
        Code = code;
        IsActive = true;
        IsLoading = isLoading;
        IsUnavailable = isUnavailable && !isLoading;
        IsStale = isStale;
    }

    /// <summary>Stroke and chip values from the layout (series of this slot).</summary>
    internal void ApplyGeometry(MultiChartSeries geometry)
    {
        Geometry = geometry;
        StartsLate = !geometry.IsEmpty && geometry.StartsLate;
        FirstDate = geometry.FirstDate;
        Change = geometry.Change;
        _isReading = false;
        ReadingPercent = null;
        ReadingRate = null;
        RefreshTexts();
    }

    /// <summary>
    /// Value at the point read (null: no reading, or the series starts later). While reading, a series without value at
    /// that point shows nothing (not its change over the window).
    /// </summary>
    internal void ApplyReading(MultiChartSample? reading, bool isReading)
    {
        _isReading = isReading;
        ReadingPercent = isReading ? reading?.Percent : null;
        ReadingRate = isReading ? reading?.Rate : null;
        RefreshTexts();
    }

    private void RefreshTexts()
    {
        CultureInfo culture = UserCulture.Current;
        ChangeText = Change is { } change ? ChartTextFormatter.SignedPercent(change, culture) : string.Empty;
        ValueText = ReadingPercent is { } percent
            ? ChartTextFormatter.SignedPercent(percent, culture)
            : _isReading ? string.Empty : ChangeText;

        if (IsActive && IsUnavailable) StatusText = _texts.CompareSeriesUnavailable;
        else if (IsActive && StartsLate && FirstDate is { } first) StatusText = _texts.CompareSeriesFrom(ChartTextFormatter.SeriesStart(first, culture));
        else StatusText = string.Empty;

        if (!IsActive)
        {
            AccessibleName = string.Empty;
            return;
        }
        var parts = new List<string>(3) { Code };
        if (ValueText.Length > 0) parts.Add(ValueText);
        if (StatusText.Length > 0) parts.Add(StatusText);
        AccessibleName = string.Join(ChartTextFormatter.SummarySeparator, parts);
    }

    partial void OnIsUnavailableChanged(bool value) => RefreshTextsIfReady();

    partial void OnCodeChanged(string value) => RefreshTextsIfReady();

    partial void OnIsActiveChanged(bool value) => RefreshTextsIfReady();

    // _texts is null while the generated properties are initialized.
    private void RefreshTextsIfReady()
    {
        if (_texts is not null) RefreshTexts();
    }
}
