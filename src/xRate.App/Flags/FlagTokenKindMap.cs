using xRate.Core.Currencies;

namespace xRate.App.Flags;

/// <summary>Conversion between the app's <see cref="FlagTokenKind"/> and the shared <see cref="CurrencyTokenKind"/> (same members).</summary>
internal static class FlagTokenKindMap
{
    public static FlagTokenKind FromShared(CurrencyTokenKind kind) => kind switch
    {
        CurrencyTokenKind.Gold => FlagTokenKind.Gold,
        CurrencyTokenKind.Silver => FlagTokenKind.Silver,
        CurrencyTokenKind.Platinum => FlagTokenKind.Platinum,
        CurrencyTokenKind.Palladium => FlagTokenKind.Palladium,
        CurrencyTokenKind.Bitcoin => FlagTokenKind.Bitcoin,
        CurrencyTokenKind.Ether => FlagTokenKind.Ether,
        CurrencyTokenKind.Crypto => FlagTokenKind.Crypto,
        _ => FlagTokenKind.Neutral,
    };

    public static CurrencyTokenKind ToShared(FlagTokenKind kind) => kind switch
    {
        FlagTokenKind.Gold => CurrencyTokenKind.Gold,
        FlagTokenKind.Silver => CurrencyTokenKind.Silver,
        FlagTokenKind.Platinum => CurrencyTokenKind.Platinum,
        FlagTokenKind.Palladium => CurrencyTokenKind.Palladium,
        FlagTokenKind.Bitcoin => CurrencyTokenKind.Bitcoin,
        FlagTokenKind.Ether => CurrencyTokenKind.Ether,
        FlagTokenKind.Crypto => CurrencyTokenKind.Crypto,
        _ => CurrencyTokenKind.Neutral,
    };
}
