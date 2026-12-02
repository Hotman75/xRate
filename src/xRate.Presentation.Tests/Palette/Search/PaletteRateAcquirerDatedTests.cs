using xRate.Core.Models;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Search;
using xRate.Presentation.Tests.Fakes;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette.Search;

/// <summary>Phase 7b §2.2 : requêtes datées de la palette ; jamais le taux du jour, jamais remplacé par le cache.</summary>
public class PaletteRateAcquirerDatedTests
{
    private static readonly DateTime Now = new(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly March1 = new(2024, 3, 1);

    private readonly ScriptedRatesService _rates = new();
    private readonly FakeHistoricalRates _dated = new();

    private PaletteRateAcquirer Acquirer(bool withDated = true) =>
        new(_rates, _ => Task.FromResult(SyncStatus.Ok), () => Now, withDated ? _dated : null);

    private static PaletteIntent Intent(string query) => PaletteInterpreter.Interpret(query, Context(), new DateOnly(2026, 11, 30));

    [Fact]
    public void AsOfOf_ReadsTheQueryDate()
    {
        Assert.Equal(March1, PaletteRateAcquirer.AsOfOf(Intent("100 usd to eur on 2024-03-01")));
        Assert.Null(PaletteRateAcquirer.AsOfOf(Intent("100 usd to eur")));
    }

    [Fact]
    public async Task AcquireAsync_Dated_UsesHistoricalRatesOnly()
    {
        _rates.Cache[ScriptedRatesService.Key("USD", "EUR")] = (0.91, Now);
        _dated.Rates[FakeHistoricalRates.Key("USD", "EUR", March1)] = 0.92;

        PaletteRateSet set = await Acquirer().AcquireAsync(Intent("100 usd to eur on 2024-03-01"), Context(), TestContext.Current.CancellationToken);

        Assert.Equal(March1, set.AsOf);
        Assert.Equal(0.92, set.Rate("USD", "EUR"));
        Assert.True(set.IsComplete);
        Assert.Null(set.Sync);
        Assert.Empty(set.Results);
        Assert.Empty(_rates.NetworkCalls);
    }

    [Fact]
    public async Task AcquireAsync_DatedMissing_NeverFallsBackToTodaysRate()
    {
        _rates.Cache[ScriptedRatesService.Key("USD", "EUR")] = (0.91, Now);

        PaletteRateSet set = await Acquirer().AcquireAsync(Intent("100 usd to eur on 2024-03-01"), Context(), TestContext.Current.CancellationToken);
        PaletteRateSet noSource = await Acquirer(withDated: false).AcquireAsync(Intent("100 usd to eur on 2024-03-01"), Context(), TestContext.Current.CancellationToken);

        Assert.Null(set.Rate("USD", "EUR"));
        Assert.False(set.IsComplete);
        Assert.Null(noSource.Rate("USD", "EUR"));
    }

    [Fact]
    public async Task AcquireAsync_DatedLoadFails_CountsAsAMissingRate()
    {
        _dated.Rates[FakeHistoricalRates.Key("USD", "EUR", March1)] = 0.92;
        _dated.Failures[FakeHistoricalRates.Key("GBP", "EUR", March1)] = new HttpRequestException("offline");

        PaletteRateSet set = await Acquirer().AcquireAsync(Intent("100 usd + 50 gbp to eur on 2024-03-01"), Context(), TestContext.Current.CancellationToken);

        Assert.Equal(0.92, set.Rate("USD", "EUR"));
        Assert.Null(set.Rate("GBP", "EUR"));
        Assert.False(set.IsComplete);
    }

    [Fact]
    public void TryFresh_Dated_OnlyFromHistoricalMemory()
    {
        var acquirer = Acquirer();
        Assert.Null(acquirer.TryFresh(Intent("100 usd to eur on 2024-03-01"), Context()));

        _dated.Cached[FakeHistoricalRates.Key("USD", "EUR", March1)] = 0.92;
        PaletteRateSet? set = acquirer.TryFresh(Intent("100 usd to eur on 2024-03-01"), Context());

        Assert.NotNull(set);
        Assert.Equal(0.92, set.Rate("USD", "EUR"));
        Assert.Empty(_dated.Requests);
    }

    [Fact]
    public void FromCache_Dated_SkipsUnknownPairs_IdentityIsOne()
    {
        _dated.Cached[FakeHistoricalRates.Key("USD", "GBP", March1)] = 0.79;

        PaletteRateSet set = Acquirer().FromCache(Intent("100 usd + 50 gbp to gbp on 2024-03-01"), Context());

        Assert.Equal(0.79, set.Rate("USD", "GBP"));
        Assert.Equal(1, set.Rate("GBP", "GBP"));
        Assert.True(set.IsComplete);
        Assert.Empty(_dated.Requests);
    }

    [Fact]
    public async Task RefreshFromCache_NeverReplacesADatedRate()
    {
        _dated.Rates[FakeHistoricalRates.Key("USD", "EUR", March1)] = 0.92;
        var acquirer = Acquirer();
        PaletteRateSet shown = await acquirer.AcquireAsync(Intent("100 usd to eur on 2024-03-01"), Context(), TestContext.Current.CancellationToken);
        _rates.Cache[ScriptedRatesService.Key("USD", "EUR")] = (0.91, Now);

        PaletteRateSet redrawn = acquirer.RefreshFromCache(shown);

        Assert.Same(shown, redrawn);
        Assert.Equal(0.92, redrawn.Rate("USD", "EUR"));
    }

    [Fact]
    public async Task EffectiveDate_EarlierRate_IsReported()
    {
        _dated.Rates[FakeHistoricalRates.Key("USD", "EUR", March1)] = 0.92;
        _dated.Effective = new DateOnly(2024, 2, 29);

        PaletteRateSet set = await Acquirer().AcquireAsync(Intent("100 usd to eur on 2024-03-01"), Context(), TestContext.Current.CancellationToken);

        Assert.Equal(new DateOnly(2024, 2, 29), set.EffectiveDate);
    }
}
