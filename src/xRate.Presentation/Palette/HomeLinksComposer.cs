namespace xRate.Presentation.Palette;

/// <summary>
/// Extra links of the main page home view, appended after the rows of <see cref="ConversionRowComposer.Home"/>
/// (which stay unchanged): Recent conversions, Rate alerts, Convert clipboard, Fees. Pure.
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
        rows.AddRange(home);
        rows.Add(Link(PaletteActionKind.OpenClipboard, texts.ConvertClipboard));
        rows.Add(Link(PaletteActionKind.OpenRecentConversions, texts.RecentConversions));
        rows.Add(Link(PaletteActionKind.OpenAlerts, texts.RateAlerts));
        rows.Add(Link(PaletteActionKind.OpenFees, texts.Fees));
        return rows;
    }

    private static PaletteRow Link(PaletteActionKind kind, string title) =>
        new(PaletteRowKind.Link, title, string.Empty, null, new PaletteAction(kind, title), [], []);
}
