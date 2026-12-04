namespace xRate.Presentation.ViewModels;

/// <summary>Phase 7b: custom rates from the favorites, "Set custom rate…" in the menu of a row.</summary>
public sealed partial class FavoritesViewModel
{
    /// <summary>
    /// Raised by <see cref="RequestSetCustomRate"/>: the view opens the custom rate editor (source → row currency)
    /// anchored to the row.
    /// </summary>
    public event Action<FavoriteRowViewModel>? SetCustomRateRequested;

    /// <summary>"Set custom rate…" on <paramref name="row"/> (an edit in progress loses focus first). False when the row is not in the list.</summary>
    public bool RequestSetCustomRate(FavoriteRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (!Rows.Contains(row)) return false;
        if (EditingRow is { } editing) LoseFocus(editing);
        SetCustomRateRequested?.Invoke(row);
        return true;
    }
}
