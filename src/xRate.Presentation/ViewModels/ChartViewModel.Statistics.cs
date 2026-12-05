using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Charting;
using xRate.Core.Export;
using xRate.Core.Helpers;
using xRate.Core.History;
using xRate.Presentation.Conversions;
using xRate.Presentation.Formatting;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Legend and CSV export of the chart card.
/// <list type="bullet">
/// <item>"Low 1.0712 · Mar 3", "High 1.0931 · Mar 21", "Avg 1.0820": <see cref="SeriesStatistics"/> of the
/// complete series (<see cref="HistoryDetail.Full"/>, before downsampling); without range service (constructor
/// before), of the series shown. The legend shows each value on two lines (<see cref="LowValueText"/> /
/// <see cref="LowDateText"/>) so that a date never splits; the one-line texts stay for accessible names.</item>
/// <item>"Export CSV": complete series, <see cref="SeriesCsvWriter"/>, "xRate_EUR-USD_2024-01-01_2024-03-01.csv";
/// "Saved" for <see cref="CopyFeedbackViewModel.VisibleFor"/>. Unavailable in demo mode.</item>
/// </list>
/// Fees and custom rates never apply here (market rates).
/// </summary>
public sealed partial class ChartViewModel
{
    private CancellationTokenSource? _statsCts;
    private RateSeries? _fullSeries;
    private ChartLoadKey? _fullKey;
    private ITimer? _savedTimer;

    /// <summary>Statistics of the series shown; null without data.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatistics))]
    public partial SeriesStatistics? Statistics { get; private set; }

    /// <summary>"Low 1.0712 · Mar 3"; empty without statistics.</summary>
    [ObservableProperty]
    public partial string LowText { get; private set; } = string.Empty;

    /// <summary>"High 1.0931 · Mar 21"; empty without statistics.</summary>
    [ObservableProperty]
    public partial string HighText { get; private set; } = string.Empty;

    /// <summary>"Avg 1.0820"; empty without statistics.</summary>
    [ObservableProperty]
    public partial string AverageText { get; private set; } = string.Empty;

    /// <summary>First line of the "Low" legend: "Low 1.0712"; empty without statistics.</summary>
    [ObservableProperty]
    public partial string LowValueText { get; private set; } = string.Empty;

    /// <summary>Second line of the "Low" legend: "Mar 3" (whole date, never split); empty without statistics.</summary>
    [ObservableProperty]
    public partial string LowDateText { get; private set; } = string.Empty;

    /// <summary>First line of the "High" legend: "High 1.0931"; empty without statistics.</summary>
    [ObservableProperty]
    public partial string HighValueText { get; private set; } = string.Empty;

    /// <summary>Second line of the "High" legend: "Mar 21" (whole date, never split); empty without statistics.</summary>
    [ObservableProperty]
    public partial string HighDateText { get; private set; } = string.Empty;

    /// <summary>The legend has values (hidden in Compare mode).</summary>
    public bool HasStatistics => Statistics is not null && !IsCompare;

    /// <summary>"Export CSV" is shown (extended constructor, not in demo mode, not in Compare mode).</summary>
    public bool IsExportAvailable => !_isDemo && _fileDialogs is not null && _rangeService is not null && !IsCompare;

    /// <summary>"Export CSV".</summary>
    public string ExportCsvText => _texts.ExportCsv;

    /// <summary>"Saved".</summary>
    public string SavedText => _texts.Saved;

    /// <summary>Export in progress.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExportCsvCommand))]
    public partial bool IsExporting { get; private set; }

    /// <summary>True while "Saved" is shown after an export.</summary>
    [ObservableProperty]
    public partial bool IsSavedVisible { get; private set; }

    /// <summary>"Export CSV" enabled: available, a curve shown, no export in progress.</summary>
    public bool CanExportCsv => IsExportAvailable && HasData && !IsExporting;

    /// <summary>Statistics loading of the last series (tests).</summary>
    internal Task StatisticsTask { get; private set; } = Task.CompletedTask;

    /// <summary>Saves the complete series as CSV; false when unavailable, without data, cancelled or failed.</summary>
    [RelayCommand(CanExecute = nameof(CanExportCsv))]
    private async Task<bool> ExportCsvAsync()
    {
        if (_disposed || !IsExportAvailable || Quote is not { } quote) return false;
        ChartLoadKey key = CurrentKey(quote);
        IsExporting = true;
        try
        {
            RateSeries? full = _fullKey == key && _fullSeries is not null ? _fullSeries : await SafeFetchFullAsync(key, CancellationToken.None);
            if (_disposed || full is null || full.Points.Count == 0) return false;

            var (from, to) = DatesOf(key);
            string name = SeriesCsvWriter.FileName(key.Base.Value, key.Quote.Value, from, to);
            bool saved = await _fileDialogs!.SaveTextAsync(name, ".csv", SeriesCsvWriter.Write(full));
            if (saved && !_disposed) ShowSaved();
            return saved;
        }
        finally
        {
            IsExporting = false;
        }
    }

    partial void OnLayoutChanged(ChartLayout value)
    {
        OnPropertyChanged(nameof(CanExportCsv));
        ExportCsvCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsExportingChanged(bool value) => OnPropertyChanged(nameof(CanExportCsv));

    /// <summary>Statistics of a series just shown (complete series fetched in the background with the range service).</summary>
    private void StartStatistics(ChartLoadKey key, RateSeries? series, int version)
    {
        _statsCts?.Cancel();
        _statsCts?.Dispose();
        _statsCts = null;
        _fullSeries = null;
        _fullKey = null;
        if (series is not null) StartChangeWindows(key);

        if (series is null || _rangeService is null)
        {
            SetStatistics(series is null ? null : SeriesStatistics.Of(series.Points));
            StatisticsTask = Task.CompletedTask;
            return;
        }

        // The sampled series gives a first legend; the complete one replaces it.
        SetStatistics(SeriesStatistics.Of(series.Points));
        var cts = new CancellationTokenSource();
        _statsCts = cts;
        StatisticsTask = LoadStatisticsAsync(key, version, cts.Token);
    }

    private async Task LoadStatisticsAsync(ChartLoadKey key, int version, CancellationToken ct)
    {
        RateSeries? full = await SafeFetchFullAsync(key, ct);
        if (_disposed || ct.IsCancellationRequested || version != _loadVersion || full is null) return;
        _fullSeries = full;
        _fullKey = key;
        SetStatistics(SeriesStatistics.Of(full.Points));
    }

    private async Task<RateSeries?> SafeFetchFullAsync(ChartLoadKey key, CancellationToken ct)
    {
        if (_rangeService is null) return null;
        var (from, to) = DatesOf(key);
        try
        {
            return await _rangeService.GetRangeAsync(key.Base, key.Quote, from, to, HistoryDetail.Full, ct);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
#pragma warning disable CA1031 // Complete series unavailable: the legend of the sampled series stays.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"ChartViewModel: complete series unavailable: {ex.Message}");
            return null;
        }
    }

    private void ClearStatistics()
    {
        _statsCts?.Cancel();
        _fullSeries = null;
        _fullKey = null;
        SetStatistics(null);
        ClearChangeWindows();
    }

    private void SetStatistics(SeriesStatistics? stats)
    {
        Statistics = stats;
        if (stats is null)
        {
            LowText = HighText = AverageText = string.Empty;
            LowValueText = LowDateText = HighValueText = HighDateText = string.Empty;
            return;
        }

        var culture = UserCulture.Current;
        LowValueText = $"{_texts.ChartLow} {ChartTextFormatter.Rate(stats.Min.Rate, culture)}";
        LowDateText = ChartTextFormatter.HoverDate(stats.Min.Date, _seriesRange, culture);
        HighValueText = $"{_texts.ChartHigh} {ChartTextFormatter.Rate(stats.Max.Rate, culture)}";
        HighDateText = ChartTextFormatter.HoverDate(stats.Max.Date, _seriesRange, culture);
        // Accessible names only (the legend shows LowValueText / LowDateText in NoWrap runs): plain text, no
        // invisible joiners that a screen reader could spell out.
        LowText = $"{LowValueText}{ConversionTexts.Separator}{LowDateText}";
        HighText = $"{HighValueText}{ConversionTexts.Separator}{HighDateText}";
        AverageText = $"{_texts.ChartAverage} {ChartTextFormatter.Rate(stats.Average, culture)}";
    }

    private void ShowSaved()
    {
        IsSavedVisible = true;
        _savedTimer?.Dispose();
        _savedTimer = _time.CreateTimer(
            _ => _dispatcher.Post(() => IsSavedVisible = false),
            null,
            CopyFeedbackViewModel.VisibleFor,
            Timeout.InfiniteTimeSpan);
    }

    private void DisposeStatistics()
    {
        _statsCts?.Cancel();
        _statsCts?.Dispose();
        _statsCts = null;
        CancelChangeWindows();
        _savedTimer?.Dispose();
        _savedTimer = null;
    }
}
