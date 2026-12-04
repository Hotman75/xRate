using xRate.Core.Board;
using xRate.Core.Currencies;
using xRate.Presentation.Board;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>Board state factory for tests.</summary>
internal static class BoardStates
{
    public static CurrencyCode Code(string code) => CurrencyCode.Parse(code);

    public static FavoriteQuote Quote(string code, double? amount, double? rate, double? change = null) =>
        new(new CurrencyInfo(Code(code), code + " name", CurrencyKind.Fiat, null), amount, rate, change, null);

    /// <summary>EUR 100 -> USD 110 (1.1), GBP 85 (0.85), JPY without a rate; no selection.</summary>
    public static BoardState Default(string? selected = null) => new(
        Code("EUR"),
        "100",
        100,
        AmountDriver.Source,
        [Quote("USD", 110, 1.1, 0.4), Quote("GBP", 85, 0.85, -0.2), Quote("JPY", null, null)],
        selected is null ? null : Code(selected),
        null);
}
