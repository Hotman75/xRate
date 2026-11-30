using xRate.Core.Currencies;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>Catalogue en mémoire (quelques devises courantes).</summary>
internal sealed class FakeCurrencyCatalog : ICurrencyCatalog
{
    private readonly List<CurrencyInfo> _all =
    [
        new(CurrencyCode.Parse("EUR"), "Euro", CurrencyKind.Fiat, "€"),
        new(CurrencyCode.Parse("USD"), "US dollar", CurrencyKind.Fiat, "$"),
        new(CurrencyCode.Parse("GBP"), "British pound", CurrencyKind.Fiat, "£"),
        new(CurrencyCode.Parse("JPY"), "Japanese yen", CurrencyKind.Fiat, "¥"),
        new(CurrencyCode.Parse("CHF"), "Swiss franc", CurrencyKind.Fiat, "CHF"),
    ];

    public IReadOnlyList<CurrencyInfo> All => _all;

    public bool TryGet(string code, out CurrencyInfo info)
    {
        info = _all.Find(c => string.Equals(c.Code.Value, code, StringComparison.OrdinalIgnoreCase))!;
        return info is not null;
    }

    public Task RefreshAsync(CancellationToken ct) => Task.CompletedTask;
}
