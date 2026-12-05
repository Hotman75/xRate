namespace xRate.Presentation.Palette;

/// <summary>
/// Extra links of the main page home view, appended after the rows of <see cref="ConversionRowComposer.Home"/>:
/// Convert clipboard, Recent conversions, Rate alerts, Fees. Each link has a short subtitle, and so does the
/// "Favorites" link of the home rows (their other rows stay unchanged). Pure.
/// </summary>
public static class HomeLinksComposer
{
    /// <summary><paramref name="home"/> followed by the link rows.</summary>
    public static IReadOnlyList<PaletteRow> Apply(IReadOnlyList<PaletteRow> home, PaletteContext context)
    {
        ArgumentNullException.ThrowIfNull(home);
        ArgumentNullException.ThrowIfNull(context);
        IPaletteTexts texts = context.Texts;

        var rows = new List<PaletteRow>(home.Count + 4);
        foreach (PaletteRow row in home)
        {
            // "Favorites" link of the home rows: subtitle of the Tools section, unless it already has one.
            rows.Add(row.Kind == PaletteRowKind.Info && row.Primary.Kind == PaletteActionKind.OpenFavorites && string.IsNullOrEmpty(row.Subtitle)
                ? row with { Subtitle = texts.ToolFavoritesSubtitle }
                : row);
        }
        rows.Add(Link(PaletteActionKind.OpenClipboard, texts.ConvertClipboard, texts.ToolClipboardSubtitle));
        rows.Add(Link(PaletteActionKind.OpenRecentConversions, texts.RecentConversions, texts.ToolRecentConversionsSubtitle));
        rows.Add(Link(PaletteActionKind.OpenAlerts, texts.RateAlerts, texts.ToolRateAlertsSubtitle));
        rows.Add(Link(PaletteActionKind.OpenFees, texts.Fees, texts.ToolFeesSubtitle));
        return rows;
    }

    private static PaletteRow Link(PaletteActionKind kind, string title, string subtitle) =>
        new(PaletteRowKind.Link, title, subtitle, null, new PaletteAction(kind, title), [], []);
}
