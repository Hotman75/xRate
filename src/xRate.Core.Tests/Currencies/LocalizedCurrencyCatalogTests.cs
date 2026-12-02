using xRate.Core.Currencies;

namespace xRate.Core.Tests.Currencies;

/// <summary>Vue localisée du catalogue, à la lecture seulement (PHASE8 T10).</summary>
public class LocalizedCurrencyCatalogTests
{
    private static CurrencyInfo Info(string code, string name, CurrencyKind kind = CurrencyKind.Fiat) =>
        new(CurrencyCode.Parse(code), name, kind, null);

    /// <summary>Catalogue en mémoire ; <see cref="All"/> remplaçable (rafraîchissement).</summary>
    private sealed class MemoryCatalog(IReadOnlyList<CurrencyInfo> all) : ICurrencyCatalog
    {
        public IReadOnlyList<CurrencyInfo> All { get; set; } = all;

        public int Refreshes { get; private set; }

        public bool TryGet(string code, out CurrencyInfo info)
        {
            info = All.FirstOrDefault(c => string.Equals(c.Code.Value, code, StringComparison.OrdinalIgnoreCase))!;
            return info is not null;
        }

        public Task RefreshAsync(CancellationToken ct)
        {
            Refreshes++;
            return Task.CompletedTask;
        }
    }

    private readonly MemoryCatalog _inner = new(
    [
        Info("EUR", "Euro"),
        Info("USD", "United States Dollar"),
        Info("XAU", "Gold", CurrencyKind.Metal),
        Info("BTC", "Bitcoin", CurrencyKind.Crypto),
    ]);

    [Fact]
    public void French_LocalizedNames_EnglishKept_InnerUntouched()
    {
        var catalog = new LocalizedCurrencyCatalog(_inner, "fr-FR", new IcuCurrencyNameLocalizer());

        var usd = catalog.All.Single(c => c.Code.Value == "USD");
        Assert.Equal("Dollar des États-Unis", usd.Name);
        Assert.Equal("United States Dollar", usd.EnglishName);
        Assert.Equal("Or", catalog.All.Single(c => c.Code.Value == "XAU").Name);

        // Same name in both languages (Euro) and no ICU name (BTC): the inner instance, no English copy.
        Assert.Same(_inner.All[0], catalog.All[0]);
        var btc = catalog.All.Single(c => c.Code.Value == "BTC");
        Assert.Equal("Bitcoin", btc.Name);
        Assert.Null(btc.EnglishName);

        Assert.Equal("United States Dollar", _inner.All[1].Name);
        Assert.Null(_inner.All[1].EnglishName);
    }

    [Fact]
    public void TryGet_LocalizedAndSameInstanceAsAll()
    {
        var catalog = new LocalizedCurrencyCatalog(_inner, "ja-JP", new IcuCurrencyNameLocalizer());

        Assert.True(catalog.TryGet("usd", out var usd));
        Assert.Equal("米ドル", usd.Name);
        Assert.Same(catalog.All[1], usd);
        Assert.False(catalog.TryGet("ZZZ", out _));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("en-US")]
    public void English_NamesUnchanged(string? language)
    {
        var catalog = new LocalizedCurrencyCatalog(_inner, language, new IcuCurrencyNameLocalizer());

        Assert.Equal(_inner.All, catalog.All);
        Assert.True(catalog.TryGet("USD", out var usd));
        Assert.Same(_inner.All[1], usd);
    }

    [Fact]
    public void All_StableUntilInnerChanges()
    {
        var catalog = new LocalizedCurrencyCatalog(_inner, "de-DE", new IcuCurrencyNameLocalizer());

        var first = catalog.All;
        Assert.Same(first, catalog.All);

        _inner.All = [Info("JPY", "Japanese Yen")];

        Assert.NotSame(first, catalog.All);
        Assert.Equal("Japanischer Yen", Assert.Single(catalog.All).Name);
    }

    [Fact]
    public async Task Refresh_GoesToInner()
    {
        var catalog = new LocalizedCurrencyCatalog(_inner, "fr-FR", NeutralCurrencyNameLocalizer.Instance);

        await catalog.RefreshAsync(CancellationToken.None);

        Assert.Equal(1, _inner.Refreshes);
        Assert.Same(_inner, catalog.Inner);
        Assert.Equal("fr-FR", catalog.LanguageTag);
    }

    [Fact]
    public void NeutralLocalizer_EnglishEverywhere()
    {
        var catalog = new LocalizedCurrencyCatalog(_inner, "fr-FR", NeutralCurrencyNameLocalizer.Instance);

        Assert.Equal(_inner.All, catalog.All);
    }
}
