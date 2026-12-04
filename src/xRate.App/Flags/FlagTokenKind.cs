namespace xRate.App.Flags;

/// <summary>Look of a drawn token (assets without a country flag).</summary>
public enum FlagTokenKind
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
