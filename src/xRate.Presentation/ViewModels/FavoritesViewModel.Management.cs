namespace xRate.Presentation.ViewModels;

/// <summary>Management of the favorites list: remove (menu, Delete) and reorder (Move up / Move down).</summary>
public sealed partial class FavoritesViewModel
{
    /// <summary>Removes <paramref name="row"/> from the favorites (an edit in progress loses focus first).</summary>
    public bool Remove(FavoriteRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (!Rows.Contains(row)) return false;
        if (EditingRow is { } editing) LoseFocus(editing);
        return _board.RemoveFavorite(row.Code);
    }

    /// <summary>Delete key on the selected row. Ignored while editing (Delete belongs to the field).</summary>
    public bool RemoveSelected() =>
        !IsEditing && SelectedRow is { } row && Remove(row);

    /// <summary>Moves <paramref name="row"/> one place up. False on the first row.</summary>
    public bool MoveUp(FavoriteRowViewModel row) => Move(row, -1);

    /// <summary>Moves <paramref name="row"/> one place down. False on the last row.</summary>
    public bool MoveDown(FavoriteRowViewModel row) => Move(row, +1);

    private bool Move(FavoriteRowViewModel row, int delta)
    {
        ArgumentNullException.ThrowIfNull(row);
        int from = Rows.IndexOf(row);
        int to = from + delta;
        if (from < 0 || to < 0 || to >= Rows.Count) return false;
        if (EditingRow is { } editing) LoseFocus(editing);
        return _board.MoveFavorite(from, to);
    }
}
