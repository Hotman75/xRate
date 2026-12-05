using xRate.Core.Models;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Search;
using xRate.Presentation.Tests.Fakes;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette.Search;

/// <summary>
/// <see cref="PaletteRateAcquirer.TryCached"/>: a stale but complete cache is shown at once (main page) while the
/// rates are refreshed; no network, never for a dated query.
/// </summary>
public class PaletteRateAcquirerCachedTests
{
    private static readonly DateTime Now = new(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Fresh = Now.AddMinutes(-10);
    private static readonly DateTime Old = Now.AddHours(-3);

    private readonly ScriptedRatesService _rates = new();
    private int _refreshCount;

    private PaletteRateAcquirer Acquirer() =>
        new(_rates, _ =>
        {
            _refreshCount++;
            return Task.FromResult(SyncStatus.Ok);
        }, () => Now);

    private static PaletteIntent Intent(string query) => PaletteInterpreter.Interpret(query, Context());

    private static string Key(string from, string to) => ScriptedRatesService.Key(from, to);

    [Fact]
    public void StalePair_IsReturned_WithoutNetwork()
    {
        _rates.Cache[Key("USD", "EUR")] = (0.91, Old);

        PaletteRateSet? set = Acquirer().TryCached(Intent("100 usd eur"), Context());

        Assert.NotNull(set);
        Assert.True(set.IsComplete);
        Assert.Equal(0.91, set.Rate(Usd, Eur));
        Assert.True(set.Sync!.IsStaleAt(Now));
        Assert.Empty(_rates.NetworkCalls);
        Assert.Equal(0, _refreshCount);
    }

    [Fact]
    public void MixedAges_AllPairsKnown_AreReturned()
    {
        _rates.Cache[Key("USD", "GBP")] = (0.78, Old);
        _rates.Cache[Key("EUR", "GBP")] = (0.85, Fresh);

        PaletteRateSet? set = Acquirer().TryCached(Intent("100 usd + 50 eur in gbp"), Context());

        Assert.NotNull(set);
        Assert.True(set.IsComplete);
    }

    [Fact]
    public void MissingPair_ReturnsNull()
    {
        _rates.Cache[Key("USD", "GBP")] = (0.78, Old);

        Assert.Null(Acquirer().TryCached(Intent("100 usd + 50 eur in gbp"), Context()));
        Assert.Empty(_rates.NetworkCalls);
    }

    [Fact]
    public void EmptyCache_ReturnsNull()
    {
        Assert.Null(Acquirer().TryCached(Intent("100 usd eur"), Context()));
    }

    [Fact]
    public void DatedQuery_ReturnsNull_NeverTodaysRate()
    {
        _rates.Cache[Key("USD", "EUR")] = (0.91, Old);

        Assert.Null(Acquirer().TryCached(Intent("100 usd to eur on 2024-03-01"), Context()));
    }

    [Fact]
    public void NonConvertIntent_ReturnsNull()
    {
        Assert.Null(Acquirer().TryCached(Intent(""), Context()));
    }
}
