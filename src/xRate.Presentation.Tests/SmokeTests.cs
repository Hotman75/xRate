using xRate.Core.Currencies;
using xRate.Core.Models;
using xRate.Core.Tests.TestUtilities;
using xRate.Presentation.Board;
using xRate.Presentation.Tests.Fakes;

namespace xRate.Presentation.Tests;

/// <summary>Test témoin : le projet compile, les doublures sont utilisables.</summary>
public class SmokeTests
{
    [Fact]
    public async Task Fakes_BasicUse_Work()
    {
        var rates = new FakeRatesService { RatesFromEur = { ["USD"] = 1.1 } };
        var cached = rates.GetCachedRates("EUR", ["USD", "XYZ"]);
        Assert.Equal(1.1, cached["USD"], 10);
        Assert.False(cached.ContainsKey("XYZ"));
        Assert.Equal(SyncStatus.Ok, await rates.ForceRefreshAsync(TestContext.Current.CancellationToken));

        var dispatcher = new ImmediateDispatcher();
        var ran = false;
        dispatcher.Post(() => ran = true);
        Assert.True(ran);

        var clipboard = new FakeClipboard();
        clipboard.SetText("42");
        Assert.Equal("42", clipboard.LastText);

        var board = new FakeBoardController();
        var changed = 0;
        board.StateChanged += (_, _) => changed++;
        board.Publish(board.State with { Driver = AmountDriver.Row(CurrencyCode.Parse("USD"), 5) });
        Assert.Equal(1, changed);
        Assert.False(board.State.Driver.IsSource);

        var clock = new ManualTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        clock.Advance(TimeSpan.FromHours(1));
        Assert.Equal(1, clock.GetUtcNow().Hour);
    }
}
