using System.Globalization;
using xRate.Core.Conversions;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Clipboard;
using xRate.Presentation.Conversions;
using xRate.Presentation.Launch;
using xRate.Presentation.Tests.Conversions;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;

namespace xRate.Presentation.Tests.Clipboard;

/// <summary>"Convert clipboard" shortcut.</summary>
public sealed class ClipboardConversionControllerTests : IDisposable
{
    private readonly ConversionTestContext _ctx = new();
    private readonly FakeClipboardReader _reader = new();
    private readonly FakeConversionNotifier _notifier = new();
    private readonly FakeClipboard _clipboard = new();
    private readonly FakeBoardController _board = new(BoardStates.Default("USD"));
    private readonly ConversionHistoryRecorder _recorder;
    private readonly ClipboardConversionController _controller;

    public ClipboardConversionControllerTests()
    {
        _recorder = new ConversionHistoryRecorder(_board, _ctx.History, _ctx.Preferences, _ctx.Clock, () => CultureInfo.InvariantCulture);
        _controller = new ClipboardConversionController(
            _reader, _notifier, _ctx.Engine, _clipboard, _ctx.Preferences, EnglishAppTexts.Instance, _recorder);
    }

    public void Dispose() => _recorder.Dispose();

    private Task<ConversionOutcome?> ConvertAsync() => _controller.ConvertAsync(TestContext.Current.CancellationToken);

    [Fact]
    public async Task Amount_IsConvertedAndNotified()
    {
        _reader.Text = "  100 usd to eur \t";

        ConversionOutcome? outcome = await ConvertAsync();

        Assert.True(outcome!.IsSuccess);
        var shown = Assert.Single(_notifier.Shown);
        Assert.Equal("100.00 USD = 92.00 EUR", shown.Title);
        Assert.StartsWith("Rate 0.92", shown.Body, StringComparison.Ordinal);
        Assert.Equal(new ActivationRequest("USD", "EUR"), shown.Target);
        Assert.Empty(_clipboard.Texts);
    }

    [Fact]
    public async Task Success_IsRecordedWithTheClipboardOrigin()
    {
        _reader.Text = "100";

        await ConvertAsync();

        Assert.Equal(ConversionOrigin.Clipboard, Assert.Single(_ctx.History.Items).Origin);
    }

    [Fact]
    public async Task CopyResult_PutsTheAmountInTheClipboard()
    {
        _ctx.Preferences.Current.ClipboardHotkey.CopyResult = true;
        _reader.Text = "100";

        await ConvertAsync();

        Assert.Equal("92.00", _clipboard.LastText);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("hello world")]
    [InlineData("100\r\n200")]
    public async Task NoAmount_NotifiesNothingToConvert(string? text)
    {
        _reader.Text = text;

        await ConvertAsync();

        var shown = Assert.Single(_notifier.Shown);
        Assert.Equal(EnglishAppTexts.Instance.NothingToConvert, shown.Title);
        Assert.Equal(EnglishAppTexts.Instance.ClipboardNoAmount, shown.Body);
        Assert.Null(shown.Target);
        Assert.Empty(_ctx.History.Items);
    }

    [Fact]
    public async Task TooLongText_IsNothingToConvert()
    {
        _reader.Text = "100" + new string(' ', ClipboardConversionController.MaxTextLength) + "usd";

        ConversionOutcome? outcome = await ConvertAsync();

        Assert.True(outcome!.IsEmpty);
        Assert.Equal(EnglishAppTexts.Instance.NothingToConvert, _notifier.Last!.Title);
    }

    [Fact]
    public async Task UnavailableClipboard_IsNothingToConvert()
    {
        _reader.ReadFailure = new InvalidOperationException("held");

        await ConvertAsync();

        Assert.Equal(EnglishAppTexts.Instance.NothingToConvert, _notifier.Last!.Title);
    }

    [Fact]
    public async Task DateError_HasItsOwnMessage()
    {
        _reader.Text = "100 usd to eur on 2030-01-01";

        await ConvertAsync();

        Assert.Equal(EnglishAppTexts.Instance.DateInFuture, _notifier.Last!.Body);
    }

    [Fact]
    public async Task UseSelection_CopiesTheSelectionFirst()
    {
        _ctx.Preferences.Current.ClipboardHotkey.UseSelection = true;
        _reader.Text = "1";
        _reader.Selection = "200";

        ConversionOutcome? outcome = await ConvertAsync();

        Assert.Equal(1, _reader.SelectionCopies);
        Assert.Equal(200, outcome!.Amount);
    }

    [Fact]
    public async Task ConvertClipboard_NeverCopiesTheSelection_EvenWithUseSelection()
    {
        _ctx.Preferences.Current.ClipboardHotkey.UseSelection = true;
        _reader.Text = "100";
        _reader.Selection = "200";

        ConversionOutcome? outcome = await _controller.ConvertClipboardAsync(TestContext.Current.CancellationToken);

        Assert.Equal(0, _reader.SelectionCopies);
        Assert.Equal(100, outcome!.Amount);
        Assert.Equal("100.00 USD = 92.00 EUR", Assert.Single(_notifier.Shown).Title);
        Assert.Equal(ConversionOrigin.Clipboard, Assert.Single(_ctx.History.Items).Origin);
    }

    [Fact]
    public async Task ConvertClipboard_NoAmount_NotifiesNothingToConvert()
    {
        _reader.Text = "hello";

        await _controller.ConvertClipboardAsync(TestContext.Current.CancellationToken);

        Assert.Equal(EnglishAppTexts.Instance.NothingToConvert, Assert.Single(_notifier.Shown).Title);
    }

    [Fact]
    public async Task WithoutUseSelection_TheSelectionIsNotCopied()
    {
        _reader.Text = "1";

        await ConvertAsync();

        Assert.Equal(0, _reader.SelectionCopies);
    }

    [Fact]
    public async Task PressDuringAConversion_IsIgnored()
    {
        _ctx.Historical.Hold = true;
        _ctx.Historical.Rates[FakeHistoricalRates.Key("USD", "EUR", ConversionTestContext.March1)] = 0.9;
        _reader.Text = "100 usd to eur on 2024-03-01";

        Task<ConversionOutcome?> first = ConvertAsync();
        ConversionOutcome? second = await ConvertAsync();
        _ctx.Historical.ReleaseAll();
        ConversionOutcome? done = await first;

        Assert.Null(second);
        Assert.True(done!.IsSuccess);
        Assert.Single(_notifier.Shown);
    }

    [Theory]
    [InlineData("  100  ", "100")]
    [InlineData("100\n", "100")]
    [InlineData("1\n2", null)]
    [InlineData(" ", null)]
    public void Normalize_KeepsOneTrimmedLine(string text, string? expected) =>
        Assert.Equal(expected, ClipboardConversionController.Normalize(text));
}
