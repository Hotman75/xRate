using xRate.Core.Currencies;
using xRate.Presentation.Imaging;

namespace xRate.Presentation.Palette.Details;

/// <summary>
/// Hero image of the Details pane of a pair (e.g. a rendered 30-day chart). Single seam: the extension leaves the hero
/// empty while no provider is given. Must answer from memory, never block nor throw.
/// </summary>
public interface IPairHeroProvider
{
    /// <summary>Path or URI of the hero image of <paramref name="source"/> → <paramref name="target"/>; null when none is ready.</summary>
    string? TryGetHero(CurrencyCode source, CurrencyCode target);

    /// <summary>
    /// Light and dark variants of the hero of <paramref name="source"/> → <paramref name="target"/>; null when none is
    /// ready. Default: the single image of <see cref="TryGetHero"/> for both themes.
    /// </summary>
    PairHeroImage? TryGetHeroImage(CurrencyCode source, CurrencyCode target) =>
        TryGetHero(source, target) is { Length: > 0 } path ? new PairHeroImage(path, path) : null;

    /// <summary>
    /// Light and dark variants of the hero of <paramref name="source"/> → <paramref name="target"/> with
    /// <paramref name="caption"/> drawn on it (null: no text); an image with another caption is never returned. Null when
    /// none is ready. Default: <see cref="TryGetHeroImage(CurrencyCode, CurrencyCode)"/> (a provider without text).
    /// </summary>
    PairHeroImage? TryGetHeroImage(CurrencyCode source, CurrencyCode target, HeroCaption? caption) => TryGetHeroImage(source, target);
}
