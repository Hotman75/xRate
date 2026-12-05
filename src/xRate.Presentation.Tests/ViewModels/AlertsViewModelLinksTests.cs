using xRate.Core.Alerts;
using xRate.Presentation.Tests.Fakes;
using static xRate.Presentation.Tests.Fakes.BoardStates;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>Alert editor of <c>xrate://alert</c>: threshold prefilled with the rate of the link.</summary>
public sealed class AlertsViewModelLinksTests : IDisposable
{
    private readonly AlertsTestContext _ctx = new();

    public void Dispose() => _ctx.Dispose();

    [Fact]
    public void Threshold_PrefilledWithTheLinkRate()
    {
        var editor = _ctx.Vm.BeginCreate(Code("GBP"), 0.9);

        Assert.NotNull(editor);
        Assert.Equal("0.9", editor.ThresholdText);
        Assert.Equal(0.9, editor.Threshold);
        Assert.Equal(0.85, editor.CurrentRate);
        Assert.True(editor.CanSave);
        Assert.Same(editor, _ctx.Vm.Editor);
        Assert.Null(_ctx.Vm.InlineEditor);
    }

    [Fact]
    public void Threshold_KeepsTheLinkPrecision()
    {
        var editor = _ctx.Vm.BeginCreate(Code("USD"), 1.0812345);

        Assert.Equal(1.0812345, editor?.Threshold);
    }

    [Fact]
    public void Threshold_AlreadyCrossed_ShowsTheHint()
    {
        var editor = _ctx.Vm.BeginCreate(Code("GBP"), 0.8);

        Assert.NotNull(editor);
        Assert.True(editor.HasHint);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void NoOrInvalidRate_CurrentRateKept(double? threshold)
    {
        var editor = _ctx.Vm.BeginCreate(Code("GBP"), threshold);

        Assert.NotNull(editor);
        Assert.Equal("0.8500", editor.ThresholdText);
    }

    [Fact]
    public void Source_Null() => Assert.Null(_ctx.Vm.BeginCreate(Code("EUR"), 1.08));

    [Fact]
    public async Task ListFull_Null()
    {
        for (int i = 0; i < AlertValidator.MaxAlerts; i++) _ctx.Store.Alerts.Add(TestAlerts.Create(threshold: 1 + i / 100.0));
        await _ctx.Vm.LoadAsync(TestContext.Current.CancellationToken);

        Assert.Null(_ctx.Vm.BeginCreate(Code("USD"), 1.08));
    }
}
