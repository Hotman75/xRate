using CommunityToolkit.Mvvm.ComponentModel;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Compare mode of the favorites list (phase 11 §3.4): Compare requested (<see cref="AppPreferences.IsChartCompare"/>),
/// history chart shown and at least two favorites. Each row gets its series (<see cref="FavoriteRowViewModel.CompareSlot"/>)
/// from <see cref="ComparisonSession"/>, shared with the chart; follows the board, the preferences and the session.
/// </summary>
public sealed partial class FavoritesViewModel
{
    private readonly ComparisonSession? _comparison;

    /// <summary>The list is in Compare mode (dots shown).</summary>
    [ObservableProperty]
    public partial bool IsCompareMode { get; private set; }

    /// <summary>Localized texts (rows).</summary>
    internal IAppTexts Texts => _texts;

    /// <summary>Click on the dot of <paramref name="row"/>: adds or removes it from the comparison.</summary>
    internal async Task ToggleCompareAsync(FavoriteRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (_disposed || _comparison is null || !row.CanToggleCompare) return;
        var (favorites, selected) = CompareFavorites();
        await _comparison.ToggleAsync(favorites, selected, row.Code.Value);
    }

    /// <summary>Recomputes the Compare state of the list and its rows.</summary>
    private void RefreshCompare()
    {
        var (favorites, selected) = CompareFavorites();
        bool mode = _comparison is not null && _preferences is not null
            && _comparison.IsCompareRequested
            && _preferences.Current.ShowHistoryChart
            && favorites.Count >= 2;
        IReadOnlyList<string> series = mode ? _comparison!.Resolve(favorites, selected) : [];
        bool canAdd = series.Count < ComparisonSelection.MaxSeries;
        bool canWrite = _comparison?.CanWrite ?? false;

        IsCompareMode = mode;
        foreach (var row in Rows)
        {
            row.SetCompare(mode, SlotOf(series, row.Code.Value), canAdd, canWrite);
        }
    }

    private void OnComparisonChanged(object? sender, EventArgs e)
    {
        if (!_disposed) RefreshCompare();
    }

    /// <summary>Favorites in display order (source excluded) and the selected one.</summary>
    private (IReadOnlyList<string> Favorites, string? Selected) CompareFavorites()
    {
        var source = _board.State.Source;
        var favorites = new List<string>(Rows.Count);
        foreach (var row in Rows)
        {
            if (row.Code != source) favorites.Add(row.Code.Value);
        }
        return (favorites, SelectedRow?.Code.Value);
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
