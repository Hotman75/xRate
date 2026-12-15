using System.Globalization;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Presentation.Board;
using xRate.Presentation.Formatting;
using xRate.Presentation.Tests.Board;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;
using static xRate.Presentation.Tests.Fakes.BoardStates;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>
/// Source card: currency (name, symbol), "from USD" driver, source change,
/// and a clear error for "10/0" with rows cleared (v1.1 bug).
/// </summary>
public class SourceCardInfoTests
{
    /// <summary>Source card on test doubles, with catalog; projects the controller state on each publication.</summary>
    private sealed class Context : IDisposable
    {
        private readonly IDisposable _culture;

        public Context(BoardState? initial = null, ICurrencyCatalog? catalog = null)
        {
            _culture = UserCulture.Override(CultureInfo.GetCultureInfo("en-US"));
            Board = new FakeBoardController(initial ?? Default(selected: "USD"));
            var clock = new TimerTimeProvider(new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero));
            Copy = new CopyFeedbackViewModel(new FakeClipboard(), EnglishAppTexts.Instance, new FakeAnnouncer(), new ImmediateDispatcher(), clock);
            Vm = new SourceCardViewModel(Board, Copy, EnglishAppTexts.Instance, catalog ?? new FakeCurrencyCatalog());
            Vm.Apply(Board.State);
            Board.StateChanged += (_, _) => Vm.Apply(Board.State);
        }

        public FakeBoardController Board { get; }

        public CopyFeedbackViewModel Copy { get; }

        public SourceCardViewModel Vm { get; }

        public void Dispose()
        {
            Copy.Dispose();
            _culture.Dispose();
        }
    }

    // ---------- Devise ----------

    [Fact]
    public void Currency_FromCatalog_NameAndSymbol()
    {
        using var c = new Context();

        Assert.NotNull(c.Vm.Currency);
        Assert.Equal(Code("EUR"), c.Vm.Currency!.Code);
        Assert.Equal("Euro", c.Vm.Currency.Name);
        Assert.Equal("€", c.Vm.Currency.Symbol);
    }

    [Fact]
    public void Currency_FollowsSourceChange()
    {
        using var c = new Context();

        c.Board.Publish(c.Board.State with { Source = Code("GBP") });

        Assert.Equal("British pound", c.Vm.Currency!.Name);
        Assert.Equal("£", c.Vm.Currency.Symbol);
        Assert.Equal(Code("GBP"), c.Vm.Code);
    }

    [Fact]
    public void Currency_UnknownToCatalog_CodeStandsForName()
    {
        using var c = new Context(Default() with { Source = Code("XAU") });

        Assert.Equal(Code("XAU"), c.Vm.Currency!.Code);
        Assert.Equal("XAU", c.Vm.Currency.Name);
        Assert.Null(c.Vm.Currency.Symbol);
    }

    [Fact]
    public void Currency_WithoutCatalog_CodeStandsForName()
    {
        using var f = new MainViewModelFixture();

        Assert.Equal("EUR", f.Vm.Source.Currency!.Name);
    }

    [Fact]
    public void Currency_SameSource_NotReassigned()
    {
        using var c = new Context();
        var changed = new List<string?>();
        c.Vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        c.Board.Publish(c.Board.State with { SourceText = "200", Amount = 200 });

        Assert.DoesNotContain(nameof(SourceCardViewModel.Currency), changed);
    }

    // ---------- Pilote ----------

    [Fact]
    public void Driver_SourceDrives_Empty()
    {
        using var c = new Context();

        Assert.Null(c.Vm.DriverCode);
        Assert.Equal(string.Empty, c.Vm.DriverText);
        Assert.False(c.Vm.IsDrivenByRow);
    }

    [Fact]
    public void Driver_PinnedRow_FromCode_ThenBackToSource()
    {
        using var c = new Context();

        c.Board.Publish(c.Board.State with { Driver = AmountDriver.Row(Code("USD"), 220), Amount = 200 });

        Assert.Equal(Code("USD"), c.Vm.DriverCode);
        Assert.Equal("from USD", c.Vm.DriverText);
        Assert.True(c.Vm.IsDrivenByRow);

        c.Board.Publish(c.Board.State with { Driver = AmountDriver.Source });

        Assert.Null(c.Vm.DriverCode);
        Assert.Equal(string.Empty, c.Vm.DriverText);
    }

    // ---------- Clear ----------

    [Fact]
    public void ClearText_RealController_EmptyWithoutError_SourceKept()
    {
        using var ctx = new BoardTestContext();
        using var board = ctx.Create();
        using var copy = new CopyFeedbackViewModel(
            new FakeClipboard(), EnglishAppTexts.Instance, new FakeAnnouncer(), new ImmediateDispatcher(),
            new TimerTimeProvider(new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero)));
        var source = new SourceCardViewModel(board, copy, EnglishAppTexts.Instance, ctx.Catalog);
        board.StateChanged += (_, _) => source.Apply(board.State);
        source.Apply(board.State);
        var code = source.Code;
        source.UpdateText("10/0");
        Assert.True(source.HasText);
        Assert.True(source.HasError);

        source.ClearText();

        Assert.Equal(string.Empty, source.Text);
        Assert.False(source.HasText);
        Assert.False(source.HasError);
        Assert.Null(source.Amount);
        Assert.Equal(code, source.Code);
        Assert.False(source.IsDrivenByRow);
    }

    // ---------- Source change ----------

    [Fact]
    public void ChangeSource_CallsBoard()
    {
        using var c = new Context();

        c.Vm.ChangeSourceCommand.Execute(Code("JPY"));

        Assert.Equal(["SetSource:JPY"], c.Board.Calls);
    }

    [Fact]
    public void ChangeSource_CurrentSource_Ignored()
    {
        using var c = new Context();

        c.Vm.ChangeSource(Code("EUR"));

        Assert.Empty(c.Board.Calls);
    }

    // ---------- Errors (v1.1 "10/0" bug) ----------

    [Theory]
    [InlineData("10/0")]
    [InlineData("0/0")]
    [InlineData("$10/0")]
    [InlineData("10/0 usd")]
    [InlineData("5+10/(2-2)")]
    public void DivisionByZero_ClearMessage(string text)
    {
        using var c = new Context();

        c.Board.Publish(c.Board.State with
        {
            SourceText = text, Amount = null, Error = "Can't divide by zero", ErrorKind = BoardInputError.DivisionByZero,
        });

        Assert.Equal("Can't divide by zero", c.Vm.ErrorText);
        Assert.True(c.Vm.HasError);
        Assert.Null(c.Vm.Amount);
    }

    [Fact]
    public void AmountTooHigh_MessageKept()
    {
        using var c = new Context();

        c.Board.Publish(c.Board.State with
        {
            SourceText = "99999999999999999999", Amount = null, Error = "Amount too high", ErrorKind = BoardInputError.AmountTooHigh,
        });
        Assert.Equal("Amount too high", c.Vm.ErrorText);
    }

    [Fact]
    public void AmountTooHigh_LocalizedMessage()
    {
        using var c = new Context();

        c.Board.Publish(c.Board.State with
        {
            SourceText = "1e99", Amount = null, Error = "x", ErrorKind = BoardInputError.AmountTooHigh,
        });

        Assert.Equal("Amount too high", c.Vm.ErrorText); // IAppTexts.AmountTooHigh, not the controller text
    }

    [Fact]
    public void InvalidExpression_LocalizedMessage()
    {
        using var c = new Context();

        c.Board.Publish(c.Board.State with
        {
            SourceText = "(", Amount = null, Error = "x", ErrorKind = BoardInputError.InvalidExpression,
        });

        Assert.Equal("Invalid expression", c.Vm.ErrorText);
    }

    [Fact]
    public void Error_ClearedWhenInputValidAgain()
    {
        using var c = new Context();
        c.Board.Publish(c.Board.State with { SourceText = "10/0", Amount = null, Error = "Amount too high" });

        c.Board.Publish(c.Board.State with { SourceText = "10/2", Amount = 5, Error = null });

        Assert.Null(c.Vm.ErrorText);
        Assert.False(c.Vm.HasError);
    }

    [Fact]
    public void DivisionByZero_RealController_ErrorShownAndRowsEmptied()
    {
        using var ctx = new BoardTestContext();
        using var board = ctx.Create();
        var clock = new TimerTimeProvider(new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero));
        using var copy = new CopyFeedbackViewModel(new FakeClipboard(), EnglishAppTexts.Instance, new FakeAnnouncer(), new ImmediateDispatcher(), clock);
        var source = new SourceCardViewModel(board, copy, EnglishAppTexts.Instance, ctx.Catalog);
        using var favorites = new FavoritesViewModel(board, copy, new FakeAnnouncer(), EnglishAppTexts.Instance);
        board.StateChanged += (_, _) =>
        {
            source.Apply(board.State);
            favorites.Apply(board.State);
        };
        source.Apply(board.State);
        favorites.Apply(board.State);
        Assert.Contains(favorites.Rows, r => r.AmountText != AmountFormatter.Unknown);

        source.UpdateText("10/0");

        Assert.Equal("Can't divide by zero", source.ErrorText);
        Assert.Null(source.Amount);
        Assert.All(favorites.Rows, r =>
        {
            Assert.Null(r.Amount);
            Assert.Equal(AmountFormatter.Unknown, r.AmountText);
        });

        source.UpdateText("10/4");

        Assert.Null(source.ErrorText);
        Assert.Equal(2.5, source.Amount);
        Assert.Contains(favorites.Rows, r => r.AmountText != AmountFormatter.Unknown);
    }
}
