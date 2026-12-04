using CommunityToolkit.Mvvm.ComponentModel;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Compare mode of the favorites list (docs/v2/RETOURS-TESTS.md §1.2): Compare requested
/// (<see cref="AppPreferences.IsChartCompare"/>), history chart shown and at least two currencies shown. Each row gets the
/// rank of its curve (<see cref="FavoriteRowViewModel.CompareSlot"/>, color dot, not interactive) from
/// <see cref="ComparisonSession"/>, shared with the chart; curves are turned on or off only with the chips of the chart.
/// Follows the board, the preferences and the session.
/// </summary>
public sealed partial class FavoritesViewModel
{
    private readonly ComparisonSession? _comparison;

    /// <summary>The list is in Compare mode (color dots shown).</summary>
    [ObservableProperty]
    public partial bool IsCompareMode { get; private set; }

    /// <summary>Localized texts (rows).</summary>
    internal IAppTexts Texts => _texts;

    /// <summary>Recomputes the Compare state of the list and its rows.</summary>
    private void RefreshCompare()
    {
        IReadOnlyList<CompareCandidate> displayed = CompareCandidates.Of(_board.State);
        _comparison?.Reconcile(displayed);
        bool mode = _comparison is not null && _preferences is not null
            && _comparison.IsCompareRequested
            && _preferences.Current.ShowHistoryChart
            && displayed.Count >= 2;
        IReadOnlyList<string> series = mode ? _comparison!.Resolve(displayed) : [];

        IsCompareMode = mode;
        foreach (var row in Rows)
        {
            row.SetCompare(mode, SlotOf(series, row.Code.Value));
        }
    }

    private void OnComparisonChanged(object? sender, EventArgs e)
    {
        if (!_disposed) RefreshCompare();
    }

    private static int SlotOf(IReadOnlyList<string> series, string code)
    {
        for (int i = 0; i < series.Count; i++)
        {
            if (string.Equals(series[i], code, StringComparison.OrdinalIgnoreCase)) return i + 1;
        }
        return 0;
    }
}
