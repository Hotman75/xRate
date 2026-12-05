namespace xRateExt;

/// <summary>
/// Identity constants of the extension, in one place.
/// Unchanged from v1 for the in-place upgrade: CLSID, ProviderId and the main command Id.
/// Variant B (new Store product) would only change the values below and the manifest.
/// Note: <c>[Guid]</c> on <c>xRateExt</c> and the manifest must keep matching <see cref="Clsid"/> (attributes need
/// literals; the Integration step points them here when it touches those files).
/// </summary>
internal static class ExtensionIdentity
{
    /// <summary>COM class id of the out-of-process server (manifest <c>com:Class Id</c>, <c>[Guid]</c> of <c>xRateExt</c>).</summary>
    public const string Clsid = "12b369dd-0fb9-43e0-a62a-41a414ffc0e7";

    /// <summary>Command provider id (v1 value, <c>xRateExtCommandsProvider.ProviderId</c>).</summary>
    public const string ProviderId = "com.hotman.xrate";

    /// <summary>
    /// Id of the main "xRate" command. v1 never set it, so it is the Toolkit default (empty string); keep it empty
    /// so pinned / ranked state of the existing command survives the upgrade.
    /// </summary>
    public const string MainCommandId = "";

    /// <summary>Id of the "xRate favorites" top-level command.</summary>
    public const string FavoritesCommandId = "com.hotman.xrate.favorites";

    /// <summary>
    /// Id of the conversion shown outside the page (<c>FallbackCommandItem</c>). Carried by the item and by each command
    /// it swaps in (copy, hidden), like the 2nd and 3rd target ids.
    /// </summary>
    public const string FallbackCommandId = "com.hotman.xrate.fallback";

    /// <summary>Id of the 2nd target of the conversion shown outside the page ("100 usd to eur, gbp").</summary>
    public const string FallbackSecondTargetCommandId = "com.hotman.xrate.fallback.2";

    /// <summary>Id of the 3rd target of the conversion shown outside the page.</summary>
    public const string FallbackThirdTargetCommandId = "com.hotman.xrate.fallback.3";

    // Ids of the context commands, so test tools find them whatever the language.

    /// <summary>Id of the "Refresh rates" context command.</summary>
    public const string RefreshRatesCommandId = "com.hotman.xrate.refresh";

    /// <summary>Id of the "Settings" context page.</summary>
    public const string SettingsCommandId = "com.hotman.xrate.settings";

    /// <summary>Id of the "Supported Currencies" context page.</summary>
    public const string CurrenciesCommandId = "com.hotman.xrate.currencies";

    /// <summary>Id of the "Desktop App" context command.</summary>
    public const string LaunchAppCommandId = "com.hotman.xrate.launch";

    // Pages opened from the home links and the row menus.

    /// <summary>
    /// Prefix of the ids of the "History" pages: one page per pair, id <c>{HistoryCommandId}.{base}.{quote}</c>
    /// ("com.hotman.xrate.history.EUR.USD", <c>HistoryPage</c>), so each pair is pinned and ranked on its own.
    /// </summary>
    public const string HistoryCommandId = "com.hotman.xrate.history";

    /// <summary>Id of the "Recent conversions" page.</summary>
    public const string RecentConversionsCommandId = "com.hotman.xrate.conversions";

    /// <summary>Id of the "Rate alerts" page.</summary>
    public const string AlertsCommandId = "com.hotman.xrate.alerts";

    /// <summary>Id of the "Convert clipboard" page.</summary>
    public const string ClipboardCommandId = "com.hotman.xrate.clipboard";

    /// <summary>Id of the "Fees" page.</summary>
    public const string FeesCommandId = "com.hotman.xrate.fees";

    // Dock (PowerToys 0.97+). Pinned pairs use DockPairIds ("com.hotman.xrate.pair.EUR-USD").

    /// <summary>Id of the favorites ticker band of the Dock.</summary>
    public const string DockBandId = "com.hotman.xrate.dock";
}
