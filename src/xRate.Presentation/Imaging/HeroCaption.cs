using xRate.Core.Charting;

namespace xRate.Presentation.Imaging;

/// <summary>
/// Text drawn on a hero card, all already formatted and localized: the small <paramref name="Label"/>
/// ("EUR → USD · 30 days"), the big <paramref name="Value"/> ("1.0834") and an optional change
/// <paramref name="Badge"/> ("▲ 0.42% 7d") colored by <paramref name="BadgeDirection"/>. Value equality: part of the
/// identity of a rendered hero (a different caption is a different picture).
/// </summary>
public sealed record HeroCaption(string Label, string Value, string? Badge = null, TrendDirection BadgeDirection = TrendDirection.Flat)
{
    /// <summary>
    /// True when a picture drawn with <paramref name="shown"/> may stay on screen while the one of
    /// <paramref name="wanted"/> renders: it says nothing <paramref name="wanted"/> contradicts (same value, label a
    /// prefix of the new one, no badge or the same badge), e.g. the caption shown before the series loads. A picture
    /// without text stands in only for a picture without text.
    /// </summary>
    public static bool CanStandIn(HeroCaption? shown, HeroCaption? wanted)
    {
        if (shown is null || wanted is null) return shown is null && wanted is null;
        return string.Equals(shown.Value, wanted.Value, StringComparison.Ordinal)
            && wanted.Label.StartsWith(shown.Label, StringComparison.Ordinal)
            && (shown.Badge is null
                || (string.Equals(shown.Badge, wanted.Badge, StringComparison.Ordinal) && shown.BadgeDirection == wanted.BadgeDirection));
    }
}
