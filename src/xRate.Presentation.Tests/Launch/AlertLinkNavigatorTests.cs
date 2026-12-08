using xRate.Core.Settings;
using xRate.Presentation.Launch;
using xRate.Presentation.Tests.Fakes;

namespace xRate.Presentation.Tests.Launch;

/// <summary>Pair of <c>xrate://alert</c>: catalog check, then opened like <c>xrate://pair</c>.</summary>
public sealed class AlertLinkNavigatorTests
{
    private readonly FakeBoardController _board = new(BoardStates.Default());

    private readonly StubCurrencyCatalog _catalog = new(
    [
        StubCurrencyCatalog.Info("EUR", "Euro"),
        StubCurrencyCatalog.Info("USD", "US Dollar"),
        StubCurrencyCatalog.Info("GBP", "Pound sterling"),
        StubCurrencyCatalog.Info("CHF", "Swiss franc"),
        StubCurrencyCatalog.Info("CAD", "Canadian dollar"),
    ]);

    private static ActivationRequest Alert(string from, string to) => new(from, to) { CreateAlert = true };

    [Fact]
    public void KnownPair_OpensThePair()
    {
        var result = AlertLinkNavigator.Open(_board, _catalog, Alert("CHF", "CAD"));

        Assert.Equal(PairNavigationResult.Opened, result);
        Assert.Equal(["SetSource:CHF", "AddFavorite:CAD", "Select:CAD"], _board.Calls);
    }

    [Fact]
    public void QuoteAlreadyFavorite_Selects()
    {
        Assert.Equal(PairNavigationResult.Opened, AlertLinkNavigator.Open(_board, _catalog, Alert("EUR", "GBP")));
        Assert.Equal(["Select:GBP"], _board.Calls);
    }

    [Fact]
    public void FavoritesFull_SourceOnly()
    {
        _board.AddFavoriteResult = AddFavoriteResult.LimitReached;

        Assert.Equal(PairNavigationResult.OpenedWithoutFavorite, AlertLinkNavigator.Open(_board, _catalog, Alert("CHF", "CAD")));
    }

    [Theory]
    [InlineData("XYZ", "USD")]
    [InlineData("EUR", "XYZ")]
    [InlineData("QQQ", "ZZZ")]
    public void CodeNotInCatalog_MainOnly_BoardUntouched(string from, string to)
    {
        Assert.Equal(PairNavigationResult.MainOnly, AlertLinkNavigator.Open(_board, _catalog, Alert(from, to)));
        Assert.Empty(_board.Calls);
    }

    [Fact]
    public void NotAnAlertRequest_MainOnly()
    {
        Assert.Equal(PairNavigationResult.MainOnly, AlertLinkNavigator.Open(_board, _catalog, new ActivationRequest("CHF", "CAD")));
        Assert.Empty(_board.Calls);
    }

    [Fact]
    public void NoPair_MainOnly() =>
        Assert.Equal(PairNavigationResult.MainOnly,
            AlertLinkNavigator.Open(_board, _catalog, ActivationRequest.None with { CreateAlert = true }));

    [Fact]
    public void ParsedLink_EndToEnd()
    {
        var request = ActivationParser.FromProtocol(new Uri("xrate://alert?from=chf&to=cad&rate=0.65"));

        Assert.Equal(PairNavigationResult.Opened, AlertLinkNavigator.Open(_board, _catalog, request));
        Assert.Equal("CAD", request.Quote);
        Assert.Equal(0.65, request.AlertRate);
    }

    [Fact]
    public void TryGetPair_KnownPair_CodesWithoutTouchingTheBoard()
    {
        Assert.True(AlertLinkNavigator.TryGetPair(_catalog, Alert("CHF", "CAD"), out var @base, out var quote));

        Assert.Equal("CHF", @base.Value);
        Assert.Equal("CAD", quote.Value);
        Assert.Empty(_board.Calls);
    }

    [Theory]
    [InlineData("XYZ", "USD")]
    [InlineData("EUR", "XYZ")]
    [InlineData("EUR", "EUR")]
    public void TryGetPair_UnknownOrSameCodes_False(string from, string to)
    {
        Assert.False(AlertLinkNavigator.TryGetPair(_catalog, Alert(from, to), out var @base, out var quote));
        Assert.True(@base.IsEmpty);
        Assert.True(quote.IsEmpty);
    }

    [Fact]
    public void TryGetPair_NotAnAlertOrNoPair_False()
    {
        Assert.False(AlertLinkNavigator.TryGetPair(_catalog, new ActivationRequest("CHF", "CAD"), out _, out _));
        Assert.False(AlertLinkNavigator.TryGetPair(_catalog, ActivationRequest.None with { CreateAlert = true }, out _, out _));
    }

    [Fact]
    public void TryGetPair_ParsedLink_EndToEnd()
    {
        var request = ActivationParser.FromProtocol(new Uri("xrate://alert?from=chf&to=cad&rate=0.65"));

        Assert.True(AlertLinkNavigator.TryGetPair(_catalog, request, out var @base, out var quote));
        Assert.Equal("CHF", @base.Value);
        Assert.Equal("CAD", quote.Value);
    }

    [Fact]
    public void TryGetPair_NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => AlertLinkNavigator.TryGetPair(null!, Alert("EUR", "USD"), out _, out _));
        Assert.Throws<ArgumentNullException>(() => AlertLinkNavigator.TryGetPair(_catalog, null!, out _, out _));
    }

    [Fact]
    public void NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => AlertLinkNavigator.Open(null!, _catalog, Alert("EUR", "USD")));
        Assert.Throws<ArgumentNullException>(() => AlertLinkNavigator.Open(_board, null!, Alert("EUR", "USD")));
        Assert.Throws<ArgumentNullException>(() => AlertLinkNavigator.Open(_board, _catalog, null!));
    }
}
