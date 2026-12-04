using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Settings;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Compare mode of the chart card (docs/v2/RETOURS-TESTS.md §1.2): toggle in the header (« Compare »), disabled with
/// fewer than two currencies shown, persisted (<see cref="AppPreferences.IsChartCompare"/>). The curves are the currencies
/// shown (favorites and temporary currencies, source excluded), in list order, at most
/// <see cref="ComparisonSelection.MaxSeries"/>; they are turned on or off only with the chips under the chart
/// (<see cref="CompareChips"/>), never by a click on a row. Beyond four currencies shown, a hint is displayed
/// (<see cref="IsCompareLimitHintVisible"/>). The range, free range and zoom of the card apply to <see cref="Comparison"/>
/// as they are. Low / High / Avg and CSV are hidden in Compare mode. Choices go through <see cref="ComparisonSession"/>,
/// shared with the favorites list (color dots of the rows).
/// </summary>
public sealed partial class ChartViewModel
{
    private readonly ComparisonSession _comparison;
    private IReadOnlyList<string> _comparedCodes = [];

    /// <summary>Compare chart: four slots always instantiated (strokes, reading, values of the chips).</summary>
    public ComparisonViewModel Comparison { get; }

    /// <summary>Compare mode shown: requested, history chart shown and at least two currencies shown.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatistics), nameof(IsExportAvailable), nameof(CanExportCsv))]
    [NotifyCanExecuteChangedFor(nameof(ExportCsvCommand))]
    public partial bool IsCompare { get; private set; }

    /// <summary>The Compare toggle is enabled (at least two currencies shown, preferences writable).</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ToggleCompareCommand))]
    public partial bool CanToggleCompare { get; private set; }

    /// <summary>
    /// Chips under the Compare chart: one per currency shown, in list order, synchronized in place by code; empty outside
    /// Compare mode.
    /// </summary>
    public ObservableCollection<CompareChipViewModel> CompareChips { get; } = [];

    /// <summary>Compare mode with more currencies shown than curves: <see cref="CompareLimitHint"/> is shown under the chips.</summary>
    [ObservableProperty]
    public partial bool IsCompareLimitHintVisible { get; private set; }

    /// <summary>« Compare » (toggle tooltip and accessible name).</summary>
    public string CompareText => _texts.ChartCompare;

    /// <summary>« Up to 4 curves at a time. Turn one off to show another. » (hint under the chips).</summary>
    public string CompareLimitHint => _texts.CompareLimitHint(ComparisonSelection.MaxSeries);

    /// <summary>Turns Compare mode on or off (persisted).</summary>
    [RelayCommand(CanExecute = nameof(CanToggleCompare), AllowConcurrentExecutions = true)]
    private async Task ToggleCompareAsync()
    {
        if (_disposed || !CanToggleCompare) return;
        await _comparison.SetCompareAsync(!IsCompare);
    }

    /// <summary>Turns the curve of <paramref name="code"/> on or off (chips; refused for the last curve and a fifth one).</summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task ToggleComparedAsync(string? code)
    {
        if (_disposed || string.IsNullOrWhiteSpace(code)) return;
        await _comparison.ToggleAsync(CompareCandidates.Of(_board.State), code);
    }

    /// <summary>Compare state from the session and the board; true when the curves to show changed.</summary>
    private bool RefreshCompare()
    {
        IReadOnlyList<CompareCandidate> displayed = CompareCandidates.Of(_board.State);
        // A favorite promoted from a temporary currency joins the selection (may raise the session Changed first).
        _comparison.Reconcile(displayed);

        // Same condition as the favorites list (FavoritesViewModel.RefreshCompare): no Compare while the card is hidden.
        bool compare = _comparison.IsCompareRequested && _preferences.Current.ShowHistoryChart && displayed.Count >= 2;
        IReadOnlyList<string> codes = compare ? _comparison.Resolve(displayed) : [];

        CanToggleCompare = _comparison.CanWrite && displayed.Count >= 2;
        IsCompareLimitHintVisible = compare && displayed.Count > ComparisonSelection.MaxSeries;
        SyncCompareChips(compare ? displayed : [], codes);

        bool changed = compare != IsCompare || !SameCodes(codes, _comparedCodes);
        _comparedCodes = codes;
        IsCompare = compare;
        return changed;
    }

    /// <summary>One chip per currency shown, in list order: chips kept by code, moved, added or removed in place.</summary>
    private void SyncCompareChips(IReadOnlyList<CompareCandidate> displayed, IReadOnlyList<string> active)
    {
        for (int i = CompareChips.Count - 1; i >= 0; i--)
        {
            if (IndexOfCandidate(displayed, CompareChips[i].Code) < 0)
            {
                CompareChips[i].Detach();
                CompareChips.RemoveAt(i);
            }
        }

        for (int i = 0; i < displayed.Count; i++)
        {
            string code = displayed[i].Code;
            int current = IndexOfChip(code);
            if (current < 0) CompareChips.Insert(i, new CompareChipViewModel(code, _texts, ToggleComparedAsync));
            else if (current != i) CompareChips.Move(current, i);
        }

        foreach (var chip in CompareChips)
        {
            int slot = IndexOfCode(active, chip.Code) + 1;
            ComparisonSeriesViewModel? series = slot > 0 && slot <= Comparison.Slots.Count ? Comparison.Slots[slot - 1] : null;
            chip.Update(slot, active.Count, _comparison.CanWrite, series);
        }
    }

    private int IndexOfChip(string code)
    {
        for (int i = 0; i < CompareChips.Count; i++)
        {
            if (string.Equals(CompareChips[i].Code, code, StringComparison.OrdinalIgnoreCase)) return i;
        }
        return -1;
    }

    private static int IndexOfCandidate(IReadOnlyList<CompareCandidate> displayed, string code)
    {
        for (int i = 0; i < displayed.Count; i++)
        {
            if (string.Equals(displayed[i].Code, code, StringComparison.OrdinalIgnoreCase)) return i;
        }
        return -1;
    }

    private static int IndexOfCode(IReadOnlyList<string> codes, string code)
    {
        for (int i = 0; i < codes.Count; i++)
        {
            if (string.Equals(codes[i], code, StringComparison.OrdinalIgnoreCase)) return i;
        }
        return -1;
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
