using xRate.Presentation.Board;
using xRate.Presentation.Rating;
using xRate.Presentation.Tests.Fakes;
using static xRate.Presentation.Tests.Fakes.BoardStates;

namespace xRate.Presentation.Tests.Rating;

public class ConversionTrackerTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    private readonly StubPreferences _preferences = new();
    private readonly TimerTimeProvider _time = new(Start);
    private readonly FakeBoardController _board = new(Default());

    private ConversionTracker Create(bool isDemo = false) =>
        new(_board, _preferences, _preferences.UpdateAsync, _time, isDemo);

    private static BoardState WithAmount(double? amount, string text) =>
        Default() with { SourceText = text, Amount = amount };

    [Fact]
    public void InitialState_IsNotCounted()
    {
        using var tracker = Create();

        _time.Advance(TimeSpan.FromSeconds(10));

        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public void RatesArrivingAfterConstruction_AreTheReference_NotAConversion()
    {
        // Stored amount at launch, rates not loaded yet: no converted amount, so no reference at construction.
        _board.Publish(WithAmount(100, "100") with { Quotes = [Quote("USD", null, null)] });
        using var tracker = Create();

        _board.Publish(WithAmount(100, "100"));
        _time.Advance(TimeSpan.FromSeconds(10));
        Assert.Equal(0, _preferences.UpdateCount);

        _board.Publish(WithAmount(250, "250"));
        _time.Advance(TimeSpan.FromSeconds(2));
        Assert.Equal(1, _preferences.Current.Rating.ConversionCount);
    }

    [Fact]
    public void StableAmount_CountsOnceAfterTwoSeconds()
    {
        using var tracker = Create();

        _board.Publish(WithAmount(250, "250"));
        _time.Advance(TimeSpan.FromMilliseconds(1999));
        Assert.Equal(0, _preferences.UpdateCount);

        _time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Equal(1, _preferences.UpdateCount);
        Assert.Equal(1, _preferences.Current.Rating.ConversionCount);
        Assert.Equal(1, _preferences.Current.Rating.ActiveDays);
    }

    [Fact]
    public void Typing_IsDebounced()
    {
        using var tracker = Create();

        _board.Publish(WithAmount(2, "2"));
        _time.Advance(TimeSpan.FromSeconds(1));
        _board.Publish(WithAmount(25, "25"));
        _time.Advance(TimeSpan.FromSeconds(1));
        _board.Publish(WithAmount(250, "250"));
        _time.Advance(TimeSpan.FromSeconds(1.5));
        Assert.Equal(0, _preferences.UpdateCount);

        _time.Advance(TimeSpan.FromSeconds(0.5));
        Assert.Equal(1, _preferences.Current.Rating.ConversionCount);
    }

    [Fact]
    public void RefreshOfSameConversion_DoesNotRestartNorCountTwice()
    {
        using var tracker = Create();

        _board.Publish(WithAmount(250, "250"));
        _time.Advance(TimeSpan.FromSeconds(1));
        _board.Publish(WithAmount(250, "250") with { Selected = Code("USD") }); // taux / sélection : même conversion
        _time.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(1, _preferences.UpdateCount);

        _board.Publish(WithAmount(250, "250"));
        _time.Advance(TimeSpan.FromSeconds(5));
        Assert.Equal(1, _preferences.UpdateCount);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0.0)]
    public void EmptyOrZeroAmount_IsNotCounted(double? amount)
    {
        using var tracker = Create();

        _board.Publish(WithAmount(amount, amount is null ? "" : "0"));
        _time.Advance(TimeSpan.FromSeconds(5));

        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public void InputError_CancelsPendingConversion()
    {
        using var tracker = Create();

        _board.Publish(WithAmount(250, "250"));
        _time.Advance(TimeSpan.FromSeconds(1));
        _board.Publish(WithAmount(null, "10/0") with { Error = "Can't divide by zero", ErrorKind = BoardInputError.DivisionByZero });
        _time.Advance(TimeSpan.FromSeconds(5));

        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public void NoConvertedAmount_IsNotCounted()
    {
        using var tracker = Create();

        _board.Publish(WithAmount(250, "250") with { Quotes = [Quote("JPY", null, null)] });
        _time.Advance(TimeSpan.FromSeconds(5));

        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public void DemoMode_CountsNothing()
    {
        using var tracker = Create(isDemo: true);

        _board.Publish(WithAmount(250, "250"));
        _time.Advance(TimeSpan.FromSeconds(5));

        Assert.Equal(0, _preferences.UpdateCount);
        Assert.Equal(0, _time.ActiveTimerCount);
    }

    [Fact]
    public void AlreadyPrompted_CountsNothing()
    {
        _preferences.Current.Rating.PromptedUtc = Start.UtcDateTime;
        using var tracker = Create();

        _board.Publish(WithAmount(250, "250"));
        _time.Advance(TimeSpan.FromSeconds(5));

        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public void Dispose_StopsCounting()
    {
        var tracker = Create();
        _board.Publish(WithAmount(250, "250"));

        tracker.Dispose();
        _time.Advance(TimeSpan.FromSeconds(5));
        _board.Publish(WithAmount(300, "300"));
        _time.Advance(TimeSpan.FromSeconds(5));

        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public void DistinctConversionsOverDays_ReachPolicyThreshold_PromptShownOnce()
    {
        using var tracker = Create();
        var prompt = new RatingPromptViewModel(_preferences, _preferences.UpdateAsync, new FakeStoreReview(), _time, false, new xRate.Presentation.Text.EnglishAppTexts());

        for (int i = 1; i <= 10; i++)
        {
            _board.Publish(WithAmount(100 + i, (100 + i).ToString(System.Globalization.CultureInfo.InvariantCulture)));
            _time.Advance(TimeSpan.FromSeconds(3));
            if (i % 4 == 0) _time.Advance(TimeSpan.FromDays(1));
        }

        Assert.Equal(10, _preferences.Current.Rating.ConversionCount);
        Assert.True(_preferences.Current.Rating.ActiveDays >= 3);
        Assert.True(prompt.TryShowOnActivation(isEditing: false, isWelcomeOpen: false));
        prompt.LaterCommand.Execute(null);
        Assert.False(prompt.TryShowOnActivation(isEditing: false, isWelcomeOpen: false));

        // Une fois demandée, plus aucune conversion n'est comptée.
        int count = _preferences.UpdateCount;
        _board.Publish(WithAmount(999, "999"));
        _time.Advance(TimeSpan.FromSeconds(3));
        Assert.Equal(count, _preferences.UpdateCount);
    }
}
