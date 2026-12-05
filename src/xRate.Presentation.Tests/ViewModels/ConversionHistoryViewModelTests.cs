using System.Globalization;
using xRate.Core.Conversions;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>"History" pane.</summary>
public sealed class ConversionHistoryViewModelTests : IDisposable
{
    private static readonly CultureInfo EnUs = CultureInfo.GetCultureInfo("en-US");
    private static readonly DateTimeOffset At = new(2026, 12, 1, 14, 32, 0, TimeSpan.Zero);

    private readonly FakeConversionHistory _history = new();
    private readonly FakeBoardController _board = new(BoardStates.Default("USD"));
    private readonly FakeClipboard _clipboard = new();
    private readonly TimerTimeProvider _clock = new(At);
    private readonly CopyFeedbackViewModel _copy;

    public ConversionHistoryViewModelTests()
    {
        _copy = new CopyFeedbackViewModel(_clipboard, EnglishAppTexts.Instance, new FakeAnnouncer(), new ImmediateDispatcher(), _clock);
    }

    public void Dispose() => _copy.Dispose();

    private ConversionHistoryViewModel Create() =>
        new(_history, _board, _copy, EnglishAppTexts.Instance, new ImmediateDispatcher(), () => EnUs, TimeZoneInfo.Utc);

    private static ConversionRecord Record(double amount = 100, double? fee = null, DateOnly? asOf = null, string expression = "100") =>
        new(At, expression, "USD", "EUR", amount, amount * 0.9241, 0.9241, asOf, fee, ConversionOrigin.Board);

    [Fact]
    public async Task HistoryChangedOffTheUiThread_TouchesTheItemsOnlyOnTheUiThread()
    {
        var dispatcher = new QueuedDispatcher { HasThreadAccess = true };
        using var vm = new ConversionHistoryViewModel(_history, _board, _copy, EnglishAppTexts.Instance, dispatcher, () => EnUs, TimeZoneInfo.Utc);
        dispatcher.HasThreadAccess = false;

        await _history.AddAsync(Record(), TestContext.Current.CancellationToken);

        Assert.Empty(vm.Items);
        Assert.Equal(1, dispatcher.Pending);
        dispatcher.RunAll();
        Assert.Single(vm.Items);
    }

    [Fact]
    public void Empty_ShowsTheEmptyState()
    {
        using var vm = Create();

        Assert.True(vm.IsEmpty);
        Assert.Empty(vm.Items);
        Assert.Equal("No conversions yet", vm.EmptyText);
        Assert.False(vm.ClearCommand.CanExecute(null));
    }

    [Fact]
    public async Task Items_ShowTitleAndDetails()
    {
        await _history.AddAsync(Record(fee: 2.5));
        using var vm = Create();

        var item = Assert.Single(vm.Items);
        Assert.Equal("100.00 USD → 92.41 EUR", item.Title);
        Assert.Equal("Dec 1, 2:32 PM · rate 0.9241 · incl. 2.5% fee", item.Details);
        Assert.False(vm.IsEmpty);
        Assert.True(vm.ClearCommand.CanExecute(null));
    }

    [Fact]
    public void DatedItem_MentionsTheDate()
    {
        var item = new ConversionHistoryItemViewModel(Record(asOf: new DateOnly(2024, 3, 1)), EnglishAppTexts.Instance, EnUs, TimeZoneInfo.Utc);

        Assert.EndsWith(" · rate of Mar 1, 2024", item.Details, StringComparison.Ordinal);
    }

    [Fact]
    public void MixedItem_ShowsTheExpression_WithoutRate()
    {
        var record = new ConversionRecord(At, "100 usd + 50 gbp", "EUR", "EUR", 150, 150, 1, null, null, ConversionOrigin.QuickConvert);

        var item = new ConversionHistoryItemViewModel(record, EnglishAppTexts.Instance, EnUs, TimeZoneInfo.Utc);

        Assert.Equal("100 usd + 50 gbp → 150.00 EUR", item.Title);
        Assert.Equal("Dec 1, 2:32 PM", item.Details);
    }

    [Fact]
    public async Task HistoryChange_RefreshesTheList()
    {
        using var vm = Create();

        await _history.AddAsync(Record(100));
        await _history.AddAsync(Record(200));

        Assert.Equal(2, vm.Items.Count);
        Assert.StartsWith("200.00 USD", vm.Items[0].Title, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Reload_SetsDateSourceTextAndTarget()
    {
        await _history.AddAsync(Record(asOf: new DateOnly(2024, 3, 1), expression: "100"));
        using var vm = Create();
        int done = 0;
        vm.ReloadDone += (_, _) => done++;

        vm.ReloadCommand.Execute(vm.Items[0]);

        Assert.Equal(["SetAsOf:2024-03-01", "SetSource:USD", "SetSourceText:100", "Select:EUR"], _board.Calls);
        Assert.Equal(1, done);
    }

    [Fact]
    public async Task CopyResult_CopiesTheResult()
    {
        await _history.AddAsync(Record());
        using var vm = Create();

        vm.CopyResultCommand.Execute(vm.Items[0]);

        Assert.Equal("92.41", _clipboard.LastText);
        Assert.True(_copy.IsVisible);
    }

    [Fact]
    public async Task CopyReceipt_CopiesTheDatedReceipt()
    {
        await _history.AddAsync(Record(fee: 2.5), TestContext.Current.CancellationToken);
        using var vm = Create();

        Assert.Equal("Copy receipt", vm.CopyReceiptText);
        vm.CopyReceiptCommand.Execute(vm.Items[0]);

        string[] lines = Assert.IsType<string>(_clipboard.LastText).Split(Environment.NewLine);
        Assert.StartsWith(Presentation.Conversions.ConversionDateFormatter.LongDate(DateOnly.FromDateTime(At.UtcDateTime), EnUs), lines[0]);
        Assert.Equal("100.00 USD = 92.41 EUR", lines[1]);
        Assert.Equal("1 USD = 0.9241 EUR · incl. 2.5% fee", lines[2]);
        Assert.True(_copy.IsVisible);
    }

    [Fact]
    public async Task RemoveAndClear_WriteTheHistory()
    {
        await _history.AddAsync(Record(100));
        await _history.AddAsync(Record(200));
        using var vm = Create();

        await vm.RemoveCommand.ExecuteAsync(vm.Items[0]);
        Assert.Single(vm.Items);

        await vm.ClearCommand.ExecuteAsync(null);
        Assert.True(vm.IsEmpty);
        Assert.Equal(1, _history.ClearCount);
    }
}
