using xRate.Core.Currencies;
using xRate.Presentation.Imaging;

namespace xRate.Presentation.Palette.Details;

/// <summary>
/// Content of the Details pane of a pair, platform free: <paramref name="Title"/> ("270.85 USD"),
/// <paramref name="Body"/> ("250.00 EUR = 270.85 USD"), metadata <paramref name="Entries"/> and the
/// <paramref name="Link"/> that opens the pair in xRate. <paramref name="From"/> / <paramref name="To"/>: the pair, for
/// the hero image (<see cref="IPairHeroProvider"/>).
/// </summary>
public sealed record PaletteDetails(
    string Title,
    string Body,
    IReadOnlyList<PaletteDetailsEntry> Entries,
    PaletteDetailsLink? Link,
    CurrencyCode From,
    CurrencyCode To)
{
    /// <summary>
    /// Buttons of the pane (History, Swap currencies, Create alert), taken from the menu of the row
    /// (<see cref="PaletteDetailsComposer.Build(PaletteDetailsSeed, PaletteDetailsData, PaletteContext, IReadOnlyList{PaletteAction})"/>);
    /// empty by default.
    /// </summary>
    public IReadOnlyList<PaletteAction> Actions { get; init; } = [];

    /// <summary>"250.00 EUR converted to US dollar": line under the converted amount; empty by default.</summary>
    public string Subtitle { get; init; } = string.Empty;

    /// <summary>
    /// Rate and inverse rate lines ("1 EUR = 1.0834 USD"), shown above the tables of the Markdown body; empty by default.
    /// </summary>
    public IReadOnlyList<PaletteDetailsEntry> Rates { get; init; } = [];

    /// <summary>Rows of the 7 / 30-day trend table (low, high, change), when the series of the pair is loaded; empty by default.</summary>
    public IReadOnlyList<PaletteDetailsTrend> Trends { get; init; } = [];

    /// <summary>Cells of the 1 / 10 / 100 / 1000 amounts table, in order; empty by default.</summary>
    public IReadOnlyList<PaletteDetailsAmount> Amounts { get; init; } = [];

    /// <summary>Caption drawn on the hero chart (<see cref="PairHeroCaptionComposer"/>); null: chart without text.</summary>
    public HeroCaption? Hero { get; init; }

    /// <summary>
    /// Whether the pane shows the hero chart of the recent series; false for a rate of a past date (the recent curve
    /// would not match the rate shown). True by default.
    /// </summary>
    public bool ShowsHero { get; init; } = true;

    /// <summary>
    /// Markdown body of the pane (<see cref="PaletteDetailsMarkdown"/>), shown instead of <see cref="Title"/> and
    /// <see cref="Body"/> when not empty; empty by default.
    /// </summary>
    public string Markdown { get; init; } = string.Empty;
}
