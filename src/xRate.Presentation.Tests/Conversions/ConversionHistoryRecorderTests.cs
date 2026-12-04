using System.Globalization;
using xRate.Core.Conversions;
using xRate.Presentation.Board;
using xRate.Presentation.Conversions;
using xRate.Presentation.Tests.Fakes;
using static xRate.Presentation.Tests.Fakes.BoardStates;

namespace xRate.Presentation.Tests.Conversions;

/// <summary>Phase 7b §2.5 : historique des conversions, règle des 2 s, « Garder l'historique ».</summary>
public sealed class ConversionHistoryRecorderTests : IDisposable
{
    private static readonly TimeSpan Stable = TimeSpan.FromSeconds(2);

    private readonly FakeBoardController _board = new(Default("USD"));
    private readonly FakeConversionHistory _history = new();
    private readonly StubPreferences _preferences = new();
    private readonly TimerTimeProvider _clock = new(new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));
    private readonly ConversionHistoryRecorder _recorder;

    public ConversionHistoryRecorderTests()
    {
        _recorder = new ConversionHistoryRecorder(_board, _history, _preferences, _clock, () => CultureInfo.InvariantCulture);
    }

    public void Dispose() => _recorder.Dispose();

    private static BoardState Typed(double amount) => Default("USD") with
    {
        SourceText = amount.ToString(CultureInfo.InvariantCulture),
        Amount = amount,
        Quotes = [Quote("USD", amount * 1.1, 1.1), Quote("GBP", amount * 0.85, 0.85)],
    };

    [Fact]
    public void StableTimer_ReadsTheBoardOnTheUiThread()
    {
        var dispatcher = new QueuedDispatcher { HasThreadAccess = false };
        // Tableau et historique propres : le recorder du constructeur (sans dispatcher) ne doit pas les voir.
        var board = new FakeBoardController(Default("USD"));
        var history = new FakeConversionHistory();
        using var recorder = new ConversionHistoryRecorder(board, history, _preferences, _clock, () => CultureInfo.InvariantCulture, dispatcher);
        board.Publish(Typed(250));

        _clock.Advance(Stable);

        // Le minuteur ne lit pas l'état du tableau hors du thread UI.
        Assert.Empty(history.Items);
        Assert.Equal(1, dispatcher.Pending);
        dispatcher.RunAll();
        Assert.Equal(250, Assert.Single(history.Items).Amount);
    }

    [Fact]
    public void StableTimer_UiQueueClosed_RecordsNothing_WithoutThrowing()
    {
        var dispatcher = new QueuedDispatcher { HasThreadAccess = false, IsShutDown = true };
        // Tableau et historique propres : le recorder du constructeur (sans dispatcher) ne doit pas les voir.
        var board = new FakeBoardController(Default("USD"));
        var history = new FakeConversionHistory();
        using var recorder = new ConversionHistoryRecorder(board, history, _preferences, _clock, () => CultureInfo.InvariantCulture, dispatcher);
        board.Publish(Typed(250));

        _clock.Advance(Stable);

        Assert.Empty(history.Items);
    }

    [Fact]
    public void StateAtLaunch_IsNeverRecorded()
    {
        _clock.Advance(Stable * 3);

        Assert.Empty(_history.Items);
    }

    [Fact]
    public void Amount_IsRecordedAfterTwoStableSeconds()
    {
        _board.Publish(Typed(250));
        _clock.Advance(TimeSpan.FromSeconds(1.9));
        Assert.Empty(_history.Items);

        _clock.Advance(TimeSpan.FromSeconds(0.2));

        ConversionRecord record = Assert.Single(_history.Items);
        Assert.Equal("250", record.Expression);
        Assert.Equal("EUR", record.From);
        Assert.Equal("USD", record.To);
        Assert.Equal(250, record.Amount);
        Assert.Equal(275, record.Result, 9);
        Assert.Equal(1.1, record.Rate);
        Assert.Equal(ConversionOrigin.Board, record.Origin);
    }

    [Fact]
    public void Typing_RestartsTheWait()
    {
        _board.Publish(Typed(2));
        _clock.Advance(TimeSpan.FromSeconds(1));
        _board.Publish(Typed(25));
        _clock.Advance(TimeSpan.FromSeconds(1));
        _board.Publish(Typed(250));
        _clock.Advance(Stable);

        Assert.Equal("250", Assert.Single(_history.Items).Expression);
    }

    [Fact]
    public void RatesRefresh_DoesNotRecordAgain()
    {
        _board.Publish(Typed(250));
        _clock.Advance(Stable);
        _board.Publish(Typed(250) with { Quotes = [Quote("USD", 300, 1.2)] });
        _clock.Advance(Stable);

        Assert.Single(_history.Items);
    }

    [Fact]
    public void BackToTheRecordedAmount_CancelsThePendingRecord()
    {
        _board.Publish(Typed(250));
        _clock.Advance(Stable);
        _board.Publish(Typed(300));
        _board.Publish(Typed(250));
        _clock.Advance(Stable);

        Assert.Single(_history.Items);
    }

    [Fact]
    public void ErrorOrZero_IsNotRecorded()
    {
        _board.Publish(Typed(0));
        _clock.Advance(Stable);
        _board.Publish(Typed(250) with { Error = "Invalid expression" });
        _clock.Advance(Stable);

        Assert.Empty(_history.Items);
    }

    [Fact]
    public void HistoryOff_RecordsNothing()
    {
        _preferences.Current.KeepConversionHistory = false;

        _board.Publish(Typed(250));
        _clock.Advance(Stable);

        Assert.False(_recorder.IsEnabled);
        Assert.Empty(_history.Items);
    }

    [Fact]
    public async Task RecordAsync_StoresAFreeTextConversion()
    {
        var ctx = new ConversionTestContext();
        ConversionOutcome outcome = await ctx.ConvertAsync("100 usd to eur");

        Assert.True(await _recorder.RecordAsync(outcome, ConversionOrigin.Clipboard));

        ConversionRecord record = Assert.Single(_history.Items);
        Assert.Equal(("USD", "EUR", 100d), (record.From, record.To, record.Amount));
        Assert.Equal(ConversionOrigin.Clipboard, record.Origin);
        Assert.Equal("100 usd to eur", record.Expression);
    }

    [Fact]
    public async Task RecordAsync_MixedCurrencies_StoresTheTotal()
    {
        var ctx = new ConversionTestContext();
        ConversionOutcome outcome = await ctx.ConvertAsync("100 usd + 50 gbp to eur");

        await _recorder.RecordAsync(outcome, ConversionOrigin.QuickConvert);

        ConversionRecord record = Assert.Single(_history.Items);
        Assert.Equal(("EUR", "EUR", 1d), (record.From, record.To, record.Rate));
        Assert.Equal(record.Result, record.Amount);
    }

    [Fact]
    public async Task RecordAsync_FailureOrHistoryOff_ReturnsFalse()
    {
        var ctx = new ConversionTestContext();
        ConversionOutcome failed = await ctx.ConvertAsync("hello world");
        Assert.False(await _recorder.RecordAsync(failed, ConversionOrigin.Clipboard));

        _preferences.Current.KeepConversionHistory = false;
        ConversionOutcome ok = await ctx.ConvertAsync("100");
        Assert.False(await _recorder.RecordAsync(ok, ConversionOrigin.Clipboard));
        Assert.Empty(_history.Items);
    }

    [Fact]
    public async Task RecordAsync_WriteFailure_ReturnsFalse()
    {
        _history.AddFailure = new IOException("disk full");
        var ctx = new ConversionTestContext();

        Assert.False(await _recorder.RecordAsync(await ctx.ConvertAsync("100"), ConversionOrigin.Clipboard));
    }

    [Fact]
    public void Dispose_StopsListening()
    {
        _recorder.Dispose();
        _board.Publish(Typed(250));
        _clock.Advance(Stable);

        Assert.Empty(_history.Items);
    }
}
