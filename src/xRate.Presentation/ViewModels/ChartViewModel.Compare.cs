using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Settings;
using xRate.Presentation.Board;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Compare mode of the chart card (phase 11 §3.4): toggle in the header (« Compare »), disabled with fewer than two
/// favorites, persisted (<see cref="AppPreferences.IsChartCompare"/>). Series 1 = selected favorite, series 2 to 4 =
/// <see cref="AppPreferences.ComparedFavorites"/> resolved by <see cref="ComparisonSelection"/>; the first activation
/// without compared favorites prefills the two favorites following the selection. The range, free range and zoom of the
/// card apply to <see cref="Comparison"/> as they are. Low / High / Avg and CSV are hidden in Compare mode. Choices go
/// through <see cref="ComparisonSession"/>, shared with the favorites list (dots of the rows).
/// </summary>
public sealed partial class ChartViewModel
{
    private readonly ComparisonSession _comparison;
    private IReadOnlyList<string> _comparedCodes = [];

    /// <summary>Compare chart: four slots always instantiated (chips, strokes, reading).</summary>
    public ComparisonViewModel Comparison { get; }

    /// <summary>Compare mode shown: requested and at least two favorites.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatistics), nameof(IsExportAvailable), nameof(CanExportCsv))]
    [NotifyCanExecuteChangedFor(nameof(ExportCsvCommand))]
    public partial bool IsCompare { get; private set; }

    /// <summary>The Compare toggle is enabled (at least two favorites, preferences writable).</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ToggleCompareCommand))]
    public partial bool CanToggleCompare { get; private set; }

    /// <summary>Favorites not compared yet, display order (« + » menu of the chips).</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> CompareCandidates { get; private set; } = [];

    /// <summary>One more favorite can be compared (fewer than four series shown).</summary>
    [ObservableProperty]
    public partial bool CanAddToComparison { get; private set; }

    /// <summary>« Compare » (toggle tooltip and accessible name).</summary>
    public string CompareText => _texts.ChartCompare;

    /// <summary>« Add to comparison » (« + » menu).</summary>
    public string AddToComparisonText => _texts.AddToComparison;

    /// <summary>« Up to 4 currencies » (shown when four series are compared).</summary>
    public string CompareLimitText => _texts.CompareLimitReached(ComparisonSelection.MaxSeries);

    /// <summary>Turns Compare mode on or off (persisted).</summary>
    [RelayCommand(CanExecute = nameof(CanToggleCompare), AllowConcurrentExecutions = true)]
    private async Task ToggleCompareAsync()
    {
        if (_disposed || !CanToggleCompare) return;
        var (favorites, selected) = FavoritesOf(_board.State);
        await _comparison.SetCompareAsync(!IsCompare, favorites, selected);
    }

    /// <summary>Adds or removes <paramref name="code"/> from the comparison (« + » menu, chip remove button).</summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task ToggleComparedAsync(string? code)
    {
        if (_disposed || string.IsNullOrWhiteSpace(code)) return;
        var (favorites, selected) = FavoritesOf(_board.State);
        await _comparison.ToggleAsync(favorites, selected, code);
    }

    /// <summary>Compare state from the session and the board; true when the series to show changed.</summary>
    private bool RefreshCompare()
    {
        var (favorites, selected) = FavoritesOf(_board.State);
        // Same condition as the favorites list (FavoritesViewModel.RefreshCompare): no Compare while the card is hidden.
        bool compare = _comparison.IsCompareRequested && _preferences.Current.ShowHistoryChart && favorites.Count >= 2;
        IReadOnlyList<string> codes = compare ? _comparison.Resolve(favorites, selected) : [];

        CanToggleCompare = _comparison.CanWrite && favorites.Count >= 2;
        CanAddToComparison = compare && codes.Count < ComparisonSelection.MaxSeries;
        CompareCandidates = compare ? Candidates(favorites, codes) : [];

        bool changed = compare != IsCompare || !SameCodes(codes, _comparedCodes);
        _comparedCodes = codes;
        IsCompare = compare;
        return changed;
    }

    private Task LoadComparisonAsync()
    {
        if (Quote is not { } quote) return Task.CompletedTask;
        ChartLoadKey window = CurrentKey(quote);
        return Comparison.LoadAsync(Base, _comparedCodes, window.Range, window.From, window.To, Today);
    }

    private void OnComparisonChanged(object? sender, EventArgs e)
    {
        if (_disposed) return;
        if (RefreshCompare()) _ = EnsureLoadedAsync();
    }

    partial void OnIsCompareChanged(bool value)
    {
        Hover = null;
        if (value)
        {
            ClearStatistics();
            return;
        }

        // Back to the single chart: the series is shown again from the cache, with its statistics.
        Comparison.Cancel();
        _loadedKey = null;
    }

    /// <summary>Favorites of the board (display order, source excluded) and the selected one.</summary>
    private static (IReadOnlyList<string> Favorites, string? Selected) FavoritesOf(BoardState state)
    {
        var favorites = new List<string>(state.Quotes.Count);
        foreach (var quote in state.Quotes)
        {
            if (quote.Currency.Code != state.Source) favorites.Add(quote.Currency.Code.Value);
        }
        return (favorites, state.Selected?.Value);
    }

    private static string[] Candidates(IReadOnlyList<string> favorites, IReadOnlyList<string> shown)
    {
        var candidates = new List<string>(favorites.Count);
        foreach (var code in favorites)
        {
            bool isShown = false;
            foreach (var s in shown)
            {
                if (string.Equals(s, code, StringComparison.OrdinalIgnoreCase))
                {
                    isShown = true;
                    break;
                }
            }
            if (!isShown) candidates.Add(code);
        }
        return [.. candidates];
    }

    private static bool SameCodes(IReadOnlyList<string> a, IReadOnlyList<string> b)
    {
        if (a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; i++)
        {
            if (!string.Equals(a[i], b[i], StringComparison.OrdinalIgnoreCase)) return false;
        }
        return true;
    }
}
