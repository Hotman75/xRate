using xRate.Core.Currencies;

namespace xRate.Presentation.Palette;

/// <summary>
/// Additional actions of the favorites rows, appended after their existing menu (Ctrl+Enter and the existing order stay
/// unchanged): History of the pair, then Move up / Move down for the favorites of preferences.json when the
/// file can be edited (not at the top for Move up, not at the bottom for Move down). Pure, no I/O.
/// </summary>
public static class FavoritesRowActions
{
    /// <summary><paramref name="rows"/> with the extra actions added to each favorite row.</summary>
    public static IReadOnlyList<PaletteRow> Apply(IReadOnlyList<PaletteRow> rows, PaletteFavoritesState favorites, PaletteContext context)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(favorites);
        ArgumentNullException.ThrowIfNull(context);

        IPaletteTexts texts = context.Texts;
        CurrencyCode? source = rows.FirstOrDefault(r => r.Kind == PaletteRowKind.Source)?.Icon;

        var result = new List<PaletteRow>(rows.Count);
        foreach (PaletteRow row in rows)
        {
            if (row.Kind != PaletteRowKind.Favorite || row.Icon is not { } code)
            {
                result.Add(row);
                continue;
            }

            var more = new List<PaletteAction>(row.More.Count + 3);
            more.AddRange(row.More);
            if (source is { } from) PaletteActions.AddIf(more, OpenHistory(texts, from, code));
            if (favorites.Available)
            {
                int index = IndexOf(favorites.Favorites, code);
                if (index > 0)
                    more.Add(new PaletteAction(PaletteActionKind.MoveFavoriteUp, texts.MoveUp, Base: code) { Shortcut = PaletteShortcuts.MoveUp });
                if (index >= 0 && index < favorites.Favorites.Count - 1)
                    more.Add(new PaletteAction(PaletteActionKind.MoveFavoriteDown, texts.MoveDown, Base: code) { Shortcut = PaletteShortcuts.MoveDown });
            }
            result.Add(row with { More = more });
        }
        return result;
    }

    /// <summary>"History" of <paramref name="from"/> → <paramref name="to"/>; null when the currencies are identical or unknown.</summary>
    internal static PaletteAction? OpenHistory(IPaletteTexts texts, CurrencyCode from, CurrencyCode to) =>
        from.IsEmpty || to.IsEmpty || from == to
            ? null
            : new PaletteAction(PaletteActionKind.OpenHistory, texts.History, Base: from, Quote: to) { Shortcut = PaletteShortcuts.History };

    private static int IndexOf(IReadOnlyList<CurrencyCode> favorites, CurrencyCode code)
    {
        for (int i = 0; i < favorites.Count; i++)
        {
            if (favorites[i] == code) return i;
        }
        return -1;
    }
}
