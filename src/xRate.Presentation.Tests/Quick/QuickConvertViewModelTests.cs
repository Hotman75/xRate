using System.Globalization;
using xRate.Core.Conversions;
using xRate.Presentation.Quick;
using xRate.Presentation.Tests.Conversions;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.Quick;

/// <summary>Phase 7b §2.4 : mini-convertisseur de la zone de notification.</summary>
public sealed class QuickConvertViewModelTests : IDisposable
{
    private readonly ConversionTestContext _ctx = new();
    private readonly FakeClipboard _clipboard = new();
    private readonly FakeBoardController _board = new(BoardStates.Default("USD"));
    private readonly CopyFeedbackViewModel _copy;
    private readonly ConversionHistoryRecorderHolder _recorder;
    private readonly QuickConvertViewModel _vm;

    public QuickConvertViewModelTests()
    {
        _copy = new CopyFeedbackViewModel(_clipboard, EnglishAppTexts.Instance, new FakeAnnouncer(), new ImmediateDispatcher(), _ctx.Clock);
        _recorder = new ConversionHistoryRecorderHolder(_board, _ctx);
        _vm = new QuickConvertViewModel(_ctx.Engine, _copy, EnglishAppTexts.Instance, _recorder.Recorder);
    }

    public void Dispose()
    {
        _vm.Dispose();
        _recorder.Dispose();
        _copy.Dispose();
    }

    private async Task TypeAsync(string text)
    {
        _vm.Text = text;
        await _vm.Conversion;
    }

    [Fact]
    public async Task Text_ShowsTheResultAndTheRate()
    {
        await TypeAsync("100 usd to eur");

        Assert.True(_vm.HasResult);
        Assert.False(_vm.HasError);
        Assert.Equal("92.00 EUR", _vm.ResultText);
        Assert.StartsWith("Rate 0.92", _vm.DetailsText, StringComparison.Ordinal);
        Assert.True(_vm.CopyCommand.CanExecute(null));
        Assert.Equal("Quick convert", _vm.Title);
    }

    [Fact]
    public async Task BadText_ShowsAnError()
    {
        await TypeAsync("100 usd to eur on 2030-01-01");

        Assert.False(_vm.HasResult);
        Assert.True(_vm.HasError);
        Assert.Equal(EnglishAppTexts.Instance.DateInFuture, _vm.ErrorText);
        Assert.Empty(_vm.ResultText);
        Assert.False(_vm.CopyCommand.CanExecute(null));
    }

    [Fact]
    public async Task EmptyText_ClearsEverything()
    {
        await TypeAsync("100");
        await TypeAsync("  ");

        Assert.False(_vm.HasResult);
        Assert.False(_vm.HasError);
        Assert.Empty(_vm.ResultText);
        Assert.Empty(_vm.DetailsText);
    }

    [Fact]
    public async Task Copy_CopiesAndRecords()
    {
        await TypeAsync("100");

        await _vm.CopyCommand.ExecuteAsync(null);

        Assert.Equal("92.00", _clipboard.LastText);
        Assert.True(_copy.IsVisible);
        Assert.Equal(ConversionOrigin.QuickConvert, Assert.Single(_ctx.History.Items).Origin);
    }

    [Fact]
    public async Task Submit_CopiesAndCloses()
    {
        int closed = 0;
        _vm.CloseRequested += (_, _) => closed++;
        await TypeAsync("100");

        await _vm.SubmitCommand.ExecuteAsync(null);

        Assert.Equal(1, closed);
        Assert.Equal("92.00", _clipboard.LastText);
    }

    [Fact]
    public async Task Submit_WithoutResult_StaysOpen()
    {
        int closed = 0;
        _vm.CloseRequested += (_, _) => closed++;
        await TypeAsync("hello world");

        await _vm.SubmitCommand.ExecuteAsync(null);

        Assert.Equal(0, closed);
        Assert.Empty(_clipboard.Texts);
    }

    [Fact]
    public async Task Submit_WaitsForTheConversionInProgress()
    {
        int closed = 0;
        _vm.CloseRequested += (_, _) => closed++;
        _ctx.Historical.Hold = true;
        _ctx.Historical.Rates[FakeHistoricalRates.Key("USD", "EUR", ConversionTestContext.March1)] = 0.9;
        _vm.Text = "100 usd to eur on 2024-03-01";
        Assert.True(_vm.IsBusy);

        Task submit = _vm.SubmitCommand.ExecuteAsync(null);
        _ctx.Historical.ReleaseAll();
        await submit;

        Assert.False(_vm.IsBusy);
        Assert.Equal(1, closed);
        Assert.Equal("90.00", _clipboard.LastText);
    }

    [Fact]
    public async Task LateResult_OfAnOldText_IsIgnored()
    {
        _ctx.Historical.Hold = true;
        _ctx.Historical.Rates[FakeHistoricalRates.Key("USD", "EUR", ConversionTestContext.March1)] = 0.9;
        _vm.Text = "100 usd to eur on 2024-03-01";
        Task old = _vm.Conversion;

        await TypeAsync("200");
        _ctx.Historical.ReleaseAll();
        await old;

        Assert.Equal("184.00 EUR", _vm.ResultText);
    }

    [Fact]
    public async Task Close_RequestsClosing_AndReset_EmptiesTheField()
    {
        int closed = 0;
        _vm.CloseRequested += (_, _) => closed++;
        await TypeAsync("100");

        _vm.CloseCommand.Execute(null);
        _vm.Reset();

        Assert.Equal(1, closed);
        Assert.Empty(_vm.Text);
        Assert.False(_vm.HasResult);
        Assert.Empty(_clipboard.Texts);
    }

    /// <summary>Enregistreur branché sur l'historique du contexte.</summary>
    private sealed class ConversionHistoryRecorderHolder : IDisposable
    {
        public ConversionHistoryRecorderHolder(FakeBoardController board, ConversionTestContext ctx)
        {
            Recorder = new xRate.Presentation.Conversions.ConversionHistoryRecorder(
                board, ctx.History, ctx.Preferences, ctx.Clock, () => CultureInfo.InvariantCulture);
        }

        public xRate.Presentation.Conversions.ConversionHistoryRecorder Recorder { get; }

        public void Dispose() => Recorder.Dispose();
    }
}
