using xRate.Core.Charting;
using xRate.Presentation.Board;
using static xRate.Presentation.Tests.Fakes.BoardStates;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>Projection de BoardState : carte source, lignes, synchro, désabonnement.</summary>
public class ProjectionTests
{
    [Fact]
    public void Rows_ProjectQuotes()
    {
        using var f = new MainViewModelFixture();

        Assert.Equal(["USD", "GBP", "JPY"], f.Favorites.Rows.Select(r => r.Code.Value));
        Assert.Equal(3, f.Favorites.Count);

        var usd = f.Row("USD");
        Assert.Equal("110.00", usd.AmountText);
        Assert.Equal("1.1000", usd.RateText);
        Assert.Equal(TrendDirection.Up, usd.Trend);
        Assert.Equal(TrendDirection.Down, f.Row("GBP").Trend);
        Assert.True(usd.IsEditable);

        var jpy = f.Row("JPY");
        Assert.Equal("—", jpy.AmountText);
        Assert.Equal("—", jpy.RateText);
        Assert.Equal(string.Empty, jpy.ChangeText);
        Assert.False(jpy.IsEditable);
    }

    [Fact]
    public void Rows_ReusedByCode_ReorderedAndRemoved()
    {
        using var f = new MainViewModelFixture();
        var usd = f.Row("USD");

        f.Board.Publish(f.Board.State with { Quotes = [Quote("GBP", 85, 0.85), Quote("USD", 120, 1.2), Quote("CHF", 95, 0.95)] });

        Assert.Equal(["GBP", "USD", "CHF"], f.Favorites.Rows.Select(r => r.Code.Value));
        Assert.Same(usd, f.Row("USD"));
        Assert.Equal("120.00", usd.AmountText);
        Assert.Equal(3, f.Favorites.Count);
    }

    [Fact]
    public void Rows_FrenchCulture_FormatsAmounts()
    {
        using var f = new MainViewModelFixture(Default() with { Quotes = [Quote("IRR", 2142851.37, 42851.0274)] }, "fr-FR");
        string group = System.Globalization.CultureInfo.GetCultureInfo("fr-FR").NumberFormat.NumberGroupSeparator;

        Assert.Equal($"2{group}142{group}851,37", f.Row("IRR").AmountText);
    }

    [Fact]
    public void Source_ProjectsState()
    {
        using var f = new MainViewModelFixture(Default() with { SourceText = "100+5%", Amount = 105, Error = null });

        Assert.Equal("EUR", f.Vm.Source.Code.Value);
        Assert.Equal("100+5%", f.Vm.Source.Text);
        Assert.Equal(105, f.Vm.Source.Amount);
        Assert.Equal("Amount in EUR", f.Vm.Source.AmountLabel);
        Assert.False(f.Vm.Source.HasError);
        Assert.False(f.Vm.Source.IsDrivenByRow);

        f.Board.Publish(f.Board.State with { SourceText = "1e99", Amount = null, Error = "Amount too high" });

        Assert.Equal("Amount too high", f.Vm.Source.ErrorText);
        Assert.True(f.Vm.Source.HasError);
        Assert.Null(f.Vm.Source.Amount);
    }

    [Fact]
    public void Source_PinnedRow_ShowsFormattedCalculatedAmount()
    {
        using var f = new MainViewModelFixture();

        f.Board.Publish(f.Board.State with { SourceText = "181.818", Amount = 181.818, Driver = AmountDriver.Row(Code("USD"), 200) });

        Assert.Equal("181.82", f.Vm.Source.Text);
        Assert.True(f.Vm.Source.IsDrivenByRow);
    }

    [Fact]
    public void Source_UpdateText_SetsSourceText()
    {
        using var f = new MainViewModelFixture();

        f.Vm.Source.UpdateText("250");

        Assert.Equal("250", f.Vm.Source.Text);
        Assert.Equal(["SetSourceText:250"], f.Board.Calls);
    }

    [Fact]
    public void Source_Swap_CallsController()
    {
        using var f = new MainViewModelFixture();

        f.Vm.Source.SwapCommand.Execute(null);

        Assert.Equal(["Swap"], f.Board.Calls);
    }

    [Fact]
    public async Task Sync_Refresh_CallsControllerRefresh()
    {
        using var f = new MainViewModelFixture();

        await f.Vm.Sync.RefreshCommand.ExecuteAsync(null);

        Assert.Equal(["RefreshAsync"], f.Board.Calls);
    }

    [Fact]
    public void Sync_HasRatesFromBoard_EvenWithoutCacheDates()
    {
        using var f = new MainViewModelFixture();
        Assert.NotEqual("No rates available offline", f.Vm.Sync.Text);

        f.Board.Publish(f.Board.State with { Quotes = [Quote("JPY", null, null)] });
        Assert.Equal("No rates available offline", f.Vm.Sync.Text);
    }

    [Fact]
    public void Dispose_StopsFollowingBoard()
    {
        using var f = new MainViewModelFixture();
        f.Vm.Dispose();

        f.Board.Publish(f.Board.State with { Quotes = [] });

        Assert.Equal(3, f.Favorites.Count);
    }
}
