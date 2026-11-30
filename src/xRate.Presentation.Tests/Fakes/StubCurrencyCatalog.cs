using xRate.Core.Currencies;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>Catalogue de devises en mémoire, liste fournie par le test.</summary>
internal sealed class StubCurrencyCatalog(IReadOnlyList<CurrencyInfo> all) : ICurrencyCatalog
{
    public IReadOnlyList<CurrencyInfo> All { get; set; } = all;

    public bool TryGet(string code, out CurrencyInfo info)
    {
        info = All.FirstOrDefault(c => string.Equals(c.Code.Value, code, StringComparison.OrdinalIgnoreCase))!;
        return info is not null;
    }

    public Task RefreshAsync(CancellationToken ct) => Task.CompletedTask;

    public static CurrencyInfo Info(string code, string name, CurrencyKind kind = CurrencyKind.Fiat, string? symbol = null) =>
        new(CurrencyCode.Parse(code), name, kind, symbol);
}
