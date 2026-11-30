namespace xRate.Core.Currencies;

/// <summary>A currency of the catalog.</summary>
/// <param name="Code">Currency code.</param>
/// <param name="Name">Display name (localized when Windows provides it, otherwise English).</param>
/// <param name="Kind">Fiat, metal or crypto.</param>
/// <param name="Symbol">Symbol ("$", "€"), or null when unknown.</param>
public sealed record CurrencyInfo(CurrencyCode Code, string Name, CurrencyKind Kind, string? Symbol);
