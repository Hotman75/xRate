using xRate.Core.Currencies;
using xRate.Presentation.Palette.Details;

namespace xRate.Presentation.Palette;

/// <summary>
/// Platform-free description of a palette row, built by the composers and mapped to a <c>ListItem</c> by the
/// extension. <paramref name="Icon"/>: currency whose flag is shown; <paramref name="Tags"/>: tags with their color
/// intent (a string converts to a neutral tag); <paramref name="Section"/>: list section title;
/// <paramref name="WithSyncInfo"/>: the extension adds the sync badges (Offline, Update failed) to the row;
/// <paramref name="Details"/>: pair of the Details pane (rate, freshness, 7 / 30-day statistics…), turned into
/// text by <see cref="PaletteDetailsComposer"/> when the row is shown; null = no Details pane.
/// </summary>
public sealed record PaletteRow(
    PaletteRowKind Kind,
    string Title,
    string Subtitle,
    CurrencyCode? Icon,
    PaletteAction Primary,
    IReadOnlyList<PaletteAction> More,
    IReadOnlyList<PaletteTag> Tags,
    string? Section = null,
    bool WithSyncInfo = false,
    PaletteDetailsSeed? Details = null)
{
    /// <summary>
    /// Text the host suggests in the search box while the row is selected: the query of an example row, or the query
    /// with its last currency word completed (<see cref="Search.QueryCompletion"/>); null = none.
    /// </summary>
    public string? TextToSuggest { get; init; }
}
