namespace xRate.Core.Currencies;

/// <summary>
/// Catalog of supported currencies, loaded from the API (cached in currencies.json)
/// with a fallback on the built-in list.
/// </summary>
public interface ICurrencyCatalog
{
    /// <summary>All known currencies.</summary>
    IReadOnlyList<CurrencyInfo> All { get; }

    /// <summary>Finds a currency by code (case-insensitive).</summary>
    bool TryGet(string code, out CurrencyInfo info);

    /// <summary>Reloads the list from the API; keeps the current list on failure.</summary>
    Task RefreshAsync(CancellationToken ct);
}
