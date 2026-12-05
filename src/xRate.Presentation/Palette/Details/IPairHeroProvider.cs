using xRate.Core.Currencies;

namespace xRate.Presentation.Palette.Details;

/// <summary>
/// Hero image of the Details pane of a pair (e.g. a rendered 30-day chart). Single seam: the extension leaves the hero
/// empty while no provider is given. Must answer from memory, never block nor throw.
/// </summary>
public interface IPairHeroProvider
{
    /// <summary>Path or URI of the hero image of <paramref name="source"/> → <paramref name="target"/>; null when none is ready.</summary>
    string? TryGetHero(CurrencyCode source, CurrencyCode target);
}
