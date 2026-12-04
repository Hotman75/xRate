using xRate.Presentation.Palette.Search;
using xRate.Presentation.Tests.Fakes;

namespace xRate.Presentation.Tests.Palette.Search;

public class PaletteSearchSessionTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Begin_IncrementsGenerationAndKeepsText()
    {
        using var session = new PaletteSearchSession();
        Assert.Equal(0, session.CurrentGeneration);

        var first = session.Begin("100");
        var second = session.Begin(null);

        Assert.Equal(1, first.Generation);
        Assert.Equal(2, second.Generation);
        Assert.Equal(2, session.CurrentGeneration);
        Assert.Equal(string.Empty, session.CurrentText);
        Assert.True(session.IsCurrent(2));
        Assert.False(session.IsCurrent(1));
    }

    [Fact]
    public void Begin_CancelsPreviousSearchOnly()
    {
        using var session = new PaletteSearchSession();
        var first = session.Begin("100 usd");
        var second = session.Begin("100 usd eur");

        Assert.True(first.Token.IsCancellationRequested);
        Assert.False(second.Token.IsCancellationRequested);
    }

    [Fact]
    public void Current_ReusesGenerationAndToken()
    {
        using var session = new PaletteSearchSession();
        var ticket = session.Begin("1 btc");

        var current = session.Current();

        Assert.Equal(ticket.Generation, current.Generation);
        Assert.Equal(ticket.Token, current.Token);
        Assert.Equal(1, session.CurrentGeneration);
    }

    [Fact]
    public async Task DebounceAsync_TrueAfterDelay()
    {
        var time = new TimerTimeProvider(Start);
        using var session = new PaletteSearchSession(time: time);
        var ticket = session.Begin("100 usd");

        Task<bool> wait = session.DebounceAsync(ticket);
        Assert.False(wait.IsCompleted);

        time.Advance(TimeSpan.FromMilliseconds(399));
        Assert.False(wait.IsCompleted);

        time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.True(await wait.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task DebounceAsync_FalseWhenSuperseded()
    {
        var time = new TimerTimeProvider(Start);
        using var session = new PaletteSearchSession(time: time);
        var ticket = session.Begin("100 us");
        Task<bool> wait = session.DebounceAsync(ticket);

        session.Begin("100 usd");

        Assert.False(await wait.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task DebounceAsync_FalseAfterDispose()
    {
        var time = new TimerTimeProvider(Start);
        var session = new PaletteSearchSession(time: time);
        var ticket = session.Begin("100 usd");
        Task<bool> wait = session.DebounceAsync(ticket);

        session.Dispose();

        Assert.False(await wait.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        Assert.True(session.Begin("later").Token.IsCancellationRequested);
    }

    [Fact]
    public void DefaultDebounce_Is400Milliseconds()
    {
        Assert.Equal(TimeSpan.FromMilliseconds(400), PaletteSearchSession.DefaultDebounce);
    }

    [Fact]
    public void TryPublish_RunsOnlyForCurrentGeneration()
    {
        using var session = new PaletteSearchSession();
        var stale = session.Begin("100 usd");
        var current = session.Begin("100 usd eur");
        var published = new List<int>();

        Assert.False(session.TryPublish(stale.Generation, () => published.Add(stale.Generation)));
        Assert.True(session.TryPublish(current.Generation, () => published.Add(current.Generation)));

        Assert.Equal([current.Generation], published);
    }
}
