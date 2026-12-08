namespace xRate.Core.Currencies;

/// <summary>Look of the round token drawn for an asset without a country flag (see <see cref="FlagTokenTable"/>).</summary>
public enum CurrencyTokenKind
{
    /// <summary>Neutral grey token (XDR, unknown codes).</summary>
    Neutral,
    Gold,
    Silver,
    Platinum,
    Palladium,
    Bitcoin,
    Ether,

    /// <summary>Any other crypto asset.</summary>
    Crypto,
}
