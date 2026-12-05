namespace xRate.Presentation.Palette;

/// <summary>
/// Empty states of the extension pages: a sentence, a hint and one action (D4). The rows replace the former
/// one-line "No … yet" rows (same title and kind) and serve as the page <c>EmptyContent</c>, shown by the Command Palette
/// when the list or its search result is empty. Pure.
/// </summary>
public static class PaletteEmptyStates
{
    /// <summary>"No favorites yet" / "Add currencies from the catalog…", Enter opens the catalog; v1 menu kept.</summary>
    public static PaletteRow Favorites(IPaletteTexts texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        return new PaletteRow(
            PaletteRowKind.Info, texts.FavoritesEmpty, texts.FavoritesEmptyHint, null,
            new PaletteAction(PaletteActionKind.OpenCatalog, texts.SupportedCurrencies), PaletteActions.V1Menu(texts, false), []);
    }

    /// <summary>"No alerts yet" / "Get notified when a rate crosses a threshold", Enter opens the app to create one.</summary>
    public static PaletteRow Alerts(IPaletteTexts texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        return new PaletteRow(
            PaletteRowKind.Info, texts.NoAlerts, texts.AlertsEmptyHint, null,
            new PaletteAction(PaletteActionKind.LaunchApp, texts.CreateAlertInXRate), [], []);
    }

    /// <summary>"No conversions yet" / "Your conversions … appear here", Enter opens the main page ("Convert an amount").</summary>
    public static PaletteRow Conversions(IPaletteTexts texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        return new PaletteRow(
            PaletteRowKind.Info, texts.NoConversionsYet, texts.ConversionsEmptyHint, null,
            new PaletteAction(PaletteActionKind.OpenMain, texts.StartConverting), [], []);
    }

    /// <summary>"History unavailable" / "Check your connection, then refresh the rates", Enter refreshes the rates.</summary>
    public static PaletteRow History(IPaletteTexts texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        return new PaletteRow(
            PaletteRowKind.Info, texts.HistoryUnavailable, texts.HistoryEmptyHint, null,
            new PaletteAction(PaletteActionKind.RefreshRates, texts.RefreshRates), [], []);
    }
}
