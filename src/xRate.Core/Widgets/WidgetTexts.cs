using xRate.Core.Text;

namespace xRate.Core.Widgets;

/// <summary>
/// Localized texts of the widget card: word after the source amount, message without favorites, tooltip of
/// the refresh button and footer texts. Built by the app from its <c>IAppTexts</c>; English by default.
/// </summary>
/// <param name="EqualsText">"equals" ("1 EUR equals").</param>
/// <param name="EmptyText">"Add favorites in xRate".</param>
/// <param name="RefreshText">"Refresh".</param>
/// <param name="Sync">Footer texts (sync row).</param>
public sealed record WidgetTexts(string EqualsText, string EmptyText, string RefreshText, ISyncTexts Sync)
{
    /// <summary>English texts, identical to the <see cref="WidgetCardInput"/> defaults.</summary>
    public static WidgetTexts English { get; } =
        new("equals", "Add favorites in xRate", "Refresh", EnglishSyncTexts.Instance);

    /// <summary>
    /// Language of the currency names on the card ("fr-FR", see <see cref="Currencies.LocalizedCurrencyCatalog"/>);
    /// null = catalog names (English). Read time only: currencies.json and the caches are unchanged.
    /// </summary>
    public string? CurrencyNamesLanguage { get; init; }

    /// <summary>Tooltip of the "Swap" button of the small card ("Swap").</summary>
    public string SwapText { get; init; } = "Swap";

    /// <summary>Tooltip of the "Next" button of the small card ("Next favorite").</summary>
    public string NextText { get; init; } = "Next favorite";
}
