namespace xRate.Presentation.ViewModels;

/// <summary>Rate alerts from the favorites: "Create alert…" in the menu of a row.</summary>
public sealed partial class FavoritesViewModel
{
    /// <summary>
    /// Raised by <see cref="RequestCreateAlert"/>: the view opens the alert editor (source → row currency)
    /// anchored to the row, through <c>AlertsViewModel.BeginCreate</c>.
    /// </summary>
    public event Action<FavoriteRowViewModel>? CreateAlertRequested;

    /// <summary>"Create alert…" on <paramref name="row"/> (an edit in progress loses focus first). False when the row is not in the list.</summary>
    public bool RequestCreateAlert(FavoriteRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (!Rows.Contains(row)) return false;
        if (EditingRow is { } editing) LoseFocus(editing);
        CreateAlertRequested?.Invoke(row);
        return true;
    }
}
