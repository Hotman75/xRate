namespace xRate.Presentation.Imaging;

/// <summary>Where the caption of a hero was drawn (<see cref="PairHeroRenderer"/>), for tests.</summary>
/// <param name="Label">Mask box of the small label.</param>
/// <param name="Value">Mask box of the big value.</param>
/// <param name="Badge">Pill of the change badge; null when there is none (no badge text, or no room).</param>
/// <param name="BadgeText">Mask box of the badge text; null without badge.</param>
internal sealed record HeroTextLayout(PixelRect Label, PixelRect Value, PixelRect? Badge, PixelRect? BadgeText);
