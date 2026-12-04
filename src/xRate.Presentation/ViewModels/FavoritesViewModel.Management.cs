namespace xRate.Presentation.ViewModels;

/// <summary>
/// Management of the favorites list: remove (menu, Delete) and reorder (Move up / Move down).
/// Temporary currencies (first rows) are closed by Remove and never move.
/// </summary>
public sealed partial class FavoritesViewModel
{
    /// <summary>
    /// Removes <paramref name="row"/> from the favorites, or closes it when it is a temporary currency
    /// (an edit in progress loses focus first).
    /// </summary>
    public bool Remove(FavoriteRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (!Rows.Contains(row)) return false;
        if (EditingRow is { } editing) LoseFocus(editing);
        return row.IsTemporary ? _board.RemoveTemporary(row.Code) : _board.RemoveFavorite(row.Code);
    }

    /// <summary>Delete key on the selected row. Ignored while editing (Delete belongs to the field).</summary>
    public bool RemoveSelected() =>
        !IsEditing && SelectedRow is { } row && Remove(row);

    /// <summary>Moves <paramref name="row"/> one place up. False on the first favorite and on a temporary row.</summary>
    public bool MoveUp(FavoriteRowViewModel row) => Move(row, -1);

    /// <summary>Moves <paramref name="row"/> one place down. False on the last favorite and on a temporary row.</summary>
    public bool MoveDown(FavoriteRowViewModel row) => Move(row, +1);

    /// <summary>Row index → favorite index (the controller moves favorites; temporary rows come first).</summary>
    private bool Move(FavoriteRowViewModel row, int delta)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (row.IsTemporary) return false;
        int index = Rows.IndexOf(row);
        if (index < 0) return false;

        int temporaries = 0;
        foreach (var r in Rows)
        {
            if (r.IsTemporary) temporaries++;
        }
        int from = index - temporaries;
        int to = from + delta;
        if (from < 0 || to < 0 || to >= Rows.Count - temporaries) return false;
        if (EditingRow is { } editing) LoseFocus(editing);
        return _board.MoveFavorite(from, to);
    }
}
