using xRate.Core.Helpers;
using xRate.Presentation.Conversions;

namespace xRate.Presentation.ViewModels;

/// <summary>"Quick table…" in the menu of a row: 1 / 10 / 100 / 1000 of the source in the row currency, and back.</summary>
public sealed partial class FavoritesViewModel
{
    /// <summary>
    /// Quick table of the source → <paramref name="row"/> currency at the row's rate (fees and custom rate included);
    /// null when the row is not in the list or has no rate (or is the source itself).
    /// </summary>
    public QuickTable? QuickTableFor(FavoriteRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (!Rows.Contains(row)) return null;
        return QuickTable.Build(_board.State.Source, row.Code, row.Rate, _texts, UserCulture.Current);
    }
}
