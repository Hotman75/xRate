using xRate.Core.Models;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Search;
using xRate.Presentation.Tests.Fakes;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette.Search;

public class PaletteRateAcquirerTests
{
    private static readonly DateTime Now = new(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Fresh = Now.AddMinutes(-10);
    private static readonly DateTime Old = Now.AddHours(-3);

    private readonly ScriptedRatesService _rates = new();
    private int _refreshCount;

    private PaletteRateAcquirer Acquirer(Func<CancellationToken, Task<SyncStatus>>? refresh = null) =>
        new(_rates, refresh ?? (_ =>
        {
            _refreshCount++;
            return Task.FromResult(SyncStatus.Ok);
        }), () => Now);

    private static PaletteIntent Intent(string query) => PaletteInterpreter.Interpret(query, Context());

    private static string Key(string from, string to) => ScriptedRatesService.Key(from, to);

    [Fact]
    public void PairsOf_DistinctPairsWithDefaults()
    {
        var pairs = PaletteRateAcquirer.PairsOf(Intent("100 usd + 50 eur + 20 usd in gbp"), Context());
        Assert.Equal([new PaletteRatePair(Usd, Gbp), new PaletteRatePair(Eur, Gbp)], pairs);

        var defaults = PaletteRateAcquirer.PairsOf(Intent("100"), Context());
        Assert.Equal([new PaletteRatePair(Eur, Usd)], defaults);
    }

    [Fact]
    public void PairsOf_EmptyForNonConvertIntent()
    {
        Assert.Empty(PaletteRateAcquirer.PairsOf(Intent(""), Context()));
    }

    [Fact]
    public void TryFresh_AllPairsFresh_ReturnsRatesWithoutNetwork()
    {
        _rates.Cache[Key("USD", "EUR")] = (0.91, Fresh);

        PaletteRateSet? set = Acquirer().TryFresh(Intent("100 usd eur"), Context());

        Assert.NotNull(set);
        Assert.True(set.IsComplete);
        Assert.Equal(0.91, set.Rate(Usd, Eur));
        Assert.Empty(_rates.NetworkCalls);
    }

    [Fact]
    public void TryFresh_StaleOrMissingPair_ReturnsNull()
    {
        _rates.Cache[Key("USD", "EUR")] = (0.91, Old);
        Assert.Null(Acquirer().TryFresh(Intent("100 usd eur"), Context()));

        _rates.Cache[Key("USD", "GBP")] = (0.78, Fresh);
        Assert.Null(Acquirer().TryFresh(Intent("100 usd + 50 eur in gbp"), Context()));
    }

    [Fact]
    public void FromCache_UsesStaleRatesAndSkipsMissingPairs()
    {
        _rates.Cache[Key("USD", "GBP")] = (0.78, Old);

        PaletteRateSet set = Acquirer().FromCache(Intent("100 usd + 50 eur in gbp"), Context());

        Assert.Equal(0.78, set.Rate(Usd, Gbp));
        Assert.Null(set.Rate(Eur, Gbp));
        Assert.False(set.IsComplete);
        Assert.Empty(_rates.NetworkCalls);
        Assert.Equal(0, _refreshCount);
    }

    [Fact]
    public async Task AcquireAsync_SingleSource_GoesThroughGetConversion()
    {
        _rates.Cache[Key("USD", "EUR")] = (0.90, Old);
        _rates.Network[Key("USD", "EUR")] = (0.92, Now);

        PaletteRateSet set = await Acquirer().AcquireAsync(Intent("100 usd + 20 usd in eur"), Context(), TestContext.Current.CancellationToken);

        Assert.Equal([Key("USD", "EUR")], _rates.NetworkCalls);
        Assert.Equal(0, _refreshCount);
        Assert.Equal(0.92, set.Rate(Usd, Eur));
        Assert.Equal(RateSource.Live, set.Sync!.Source);
    }

    [Fact]
    public async Task AcquireAsync_SingleSourceOffline_FallsBackToCache()
    {
        _rates.Cache[Key("USD", "EUR")] = (0.90, Old);

        PaletteRateSet set = await Acquirer().AcquireAsync(Intent("100 usd eur"), Context(), TestContext.Current.CancellationToken);

        Assert.Equal(0.90, set.Rate(Usd, Eur));
        Assert.Equal(RateSource.Cache, set.Sync!.Source);
    }

    [Fact]
    public async Task AcquireAsync_Mixed_RefreshesIfStaleThenReadsCache()
    {
        _rates.Cache[Key("USD", "GBP")] = (0.78, Fresh);
        _rates.Cache[Key("EUR", "GBP")] = (0.85, Fresh);

        PaletteRateSet set = await Acquirer().AcquireAsync(Intent("100 usd + 50 eur in gbp"), Context(), TestContext.Current.CancellationToken);

        Assert.Equal(1, _refreshCount);
        Assert.Empty(_rates.NetworkCalls);
        Assert.True(set.IsComplete);
        Assert.Equal(0.78, set.Rate(Usd, Gbp));
        Assert.Equal(0.85, set.Rate(Eur, Gbp));
    }

    [Fact]
    public async Task AcquireAsync_Mixed_MissingPairFallsBackToGetConversion()
    {
        _rates.Cache[Key("EUR", "USD")] = (1.09, Fresh);
        _rates.Network[Key("BTC", "USD")] = (60000, Now);

        PaletteRateSet set = await Acquirer().AcquireAsync(Intent("1 btc + 100 eur in usd"), Context(), TestContext.Current.CancellationToken);

        Assert.Equal([Key("BTC", "USD")], _rates.NetworkCalls);
        Assert.Equal(60000, set.Rate(Btc, Usd));
        Assert.Equal(1.09, set.Rate(Eur, Usd));
    }

    [Fact]
    public async Task AcquireAsync_Mixed_RefreshFailureKeepsCache()
    {
        _rates.Cache[Key("USD", "GBP")] = (0.78, Old);
        _rates.Cache[Key("EUR", "GBP")] = (0.85, Old);

        PaletteRateSet set = await Acquirer(_ => throw new HttpRequestException("offline"))
            .AcquireAsync(Intent("100 usd + 50 eur in gbp"), Context(), TestContext.Current.CancellationToken);

        Assert.True(set.IsComplete);
        Assert.Equal(0.78, set.Rate(Usd, Gbp));
    }

    [Fact]
    public async Task AcquireAsync_UnknownRate_PairAbsent()
    {
        PaletteRateSet set = await Acquirer().AcquireAsync(Intent("100 usd eur"), Context(), TestContext.Current.CancellationToken);

        Assert.False(set.IsComplete);
        Assert.Null(set.Rate(Usd, Eur));
    }

    [Fact]
    public async Task AcquireAsync_Cancelled_Throws()
    {
        var gate = new TaskCompletionSource();
        _rates.NetworkGate = gate.Task;
        using var cts = new CancellationTokenSource();

        Task<PaletteRateSet> pending = Acquirer().AcquireAsync(Intent("100 usd eur"), Context(), cts.Token);
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        gate.SetResult();
    }

    [Fact]
    public async Task RefreshFromCache_TakesNewerCacheOnly()
    {
        _rates.Network[Key("USD", "EUR")] = (0.92, Fresh);
        var acquirer = Acquirer();
        PaletteRateSet shown = await acquirer.AcquireAsync(Intent("100 usd eur"), Context(), TestContext.Current.CancellationToken);

        _rates.Cache[Key("USD", "EUR")] = (0.80, Old);
        Assert.Equal(0.92, acquirer.RefreshFromCache(shown).Rate(Usd, Eur));

        _rates.Cache[Key("USD", "EUR")] = (0.95, Now);
        Assert.Equal(0.95, acquirer.RefreshFromCache(shown).Rate(Usd, Eur));
    }

    [Fact]
    public void RefreshFromCache_FillsPairNotShown()
    {
        var acquirer = Acquirer();
        PaletteRateSet shown = acquirer.FromCache(Intent("100 usd eur"), Context());
        Assert.Null(shown.Rate(Usd, Eur));

        _rates.Cache[Key("USD", "EUR")] = (0.91, Fresh);

        Assert.Equal(0.91, acquirer.RefreshFromCache(shown).Rate(Usd, Eur));
    }
}
