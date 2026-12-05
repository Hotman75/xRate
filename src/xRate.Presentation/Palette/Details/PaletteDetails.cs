using xRate.Core.Currencies;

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
}
