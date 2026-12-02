namespace xRate.Core.Currencies;

/// <summary>A currency of the catalog.</summary>
/// <param name="Code">Currency code.</param>
/// <param name="Name">Display name (localized when Windows provides it, otherwise English).</param>
/// <param name="Kind">Fiat, metal or crypto.</param>
/// <param name="Symbol">Symbol ("$", "€"), or null when unknown.</param>
public sealed record CurrencyInfo(CurrencyCode Code, string Name, CurrencyKind Kind, string? Symbol)
{
    /// <summary>
    /// English name of the catalog when <see cref="Name"/> was localized at read time
    /// (<see cref="LocalizedCurrencyCatalog"/>); null when <see cref="Name"/> is already the English name.
    /// Kept so the English name stays searchable.
    /// </summary>
    public string? EnglishName { get; init; }
}
