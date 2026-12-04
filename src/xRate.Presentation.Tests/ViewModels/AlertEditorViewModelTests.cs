using System.Globalization;
using xRate.Core.Alerts;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;
using static xRate.Presentation.Tests.Fakes.BoardStates;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>Alert editor: prefill, culture-aware threshold, hint, errors, Cancel / Delete.</summary>
public sealed class AlertEditorViewModelTests : IDisposable
{
    private readonly AlertsTestContext _ctx = new();

    public void Dispose() => _ctx.Dispose();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private AlertEditorViewModel CreateFor(string quote) => _ctx.Vm.BeginCreate(Code(quote))!;

    [Fact]
    public void Create_PrefilledWithCurrentRate()
    {
        var editor = CreateFor("USD");

        Assert.Equal(Code("EUR"), editor.Base);
        Assert.Equal("Current rate: 1 EUR = 1.1000 USD", editor.CurrentRateText);
        Assert.True(editor.HasCurrentRate);
        Assert.True(editor.IsAbove);
        Assert.False(editor.IsBelow);
        Assert.False(editor.Rearm);
        Assert.Equal(1.1, editor.Threshold);
        Assert.True(editor.CanSave);
        Assert.False(editor.DeleteCommand.CanExecute(null));
    }

    [Fact]
    public void Create_UnknownRate_EmptyThreshold()
    {
        var editor = CreateFor("JPY");

        Assert.Null(editor.CurrentRate);
        Assert.False(editor.HasCurrentRate);
        Assert.Equal(string.Empty, editor.ThresholdText);
        Assert.False(editor.HasError);
        Assert.False(editor.CanSave);
        Assert.False(editor.SaveCommand.CanExecute(null));
    }

    [Fact]
    public void PrefilledThreshold_EqualsRate_HintShown()
    {
        var editor = CreateFor("USD");

        Assert.Equal(EnglishAppTexts.Instance.AlertHintAlreadyAbove, editor.HintText);
        Assert.True(editor.HasHint);
    }

    [Fact]
    public void Hint_FollowsDirectionAndThreshold()
    {
        var editor = CreateFor("USD");

        editor.ThresholdText = "1.2";
        Assert.False(editor.HasHint);

        editor.IsBelow = true;
        Assert.Equal(EnglishAppTexts.Instance.AlertHintAlreadyBelow, editor.HintText);

        editor.ThresholdText = "1";
        Assert.False(editor.HasHint);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("-1")]
    public void InvalidThreshold_ErrorAndCannotSave(string text)
    {
        var editor = CreateFor("USD");

        editor.ThresholdText = text;

        Assert.Equal(EnglishAppTexts.Instance.AlertErrorThreshold, editor.ErrorText);
        Assert.True(editor.HasError);
        Assert.Null(editor.Threshold);
        Assert.False(editor.SaveCommand.CanExecute(null));
    }

    [Fact]
    public void EmptyThreshold_NoErrorButCannotSave()
    {
        var editor = CreateFor("USD");

        editor.ThresholdText = "  ";

        Assert.False(editor.HasError);
        Assert.False(editor.CanSave);
    }

    [Fact]
    public void French_PrefillAndParsing()
    {
        using var _ = UserCulture.Override(CultureInfo.GetCultureInfo("fr-FR"));
        var editor = CreateFor("GBP");

        Assert.Equal("0,8500", editor.ThresholdText);
        Assert.Equal(0.85, editor.Threshold);

        editor.ThresholdText = "0,9";
        Assert.Equal(0.9, editor.Threshold);
    }

    [Theory]
    [InlineData("1.25", 1.25)]
    [InlineData("1,000.5", 1000.5)]
    [InlineData("", null)]
    [InlineData("0", null)]
    [InlineData("x", null)]
    public void ParseThreshold_Invariant(string text, double? expected) =>
        Assert.Equal(expected, AlertEditorViewModel.ParseThreshold(text, CultureInfo.InvariantCulture));

    [Fact]
    public void ParseThreshold_German() =>
        Assert.Equal(1.25, AlertEditorViewModel.ParseThreshold("1,25", CultureInfo.GetCultureInfo("de-DE")));

    [Fact]
    public void Cancel_ClosesWithoutWriting()
    {
        var editor = CreateFor("USD");
        int closed = 0;
        editor.Closed += (_, _) => closed++;

        editor.CancelCommand.Execute(null);
        editor.CancelCommand.Execute(null);

        Assert.Equal(1, closed);
        Assert.Empty(_ctx.Manager.Calls);
        Assert.Null(_ctx.Vm.Editor);
        Assert.False(editor.SaveCommand.CanExecute(null));
    }

    [Fact]
    public async Task Save_SameCurrencyError()
    {
        var editor = CreateFor("USD");
        _ctx.Manager.ForcedError = AlertValidationError.SameCurrency;

        await editor.SaveCommand.ExecuteAsync(null);

        Assert.Equal(EnglishAppTexts.Instance.AlertErrorSameCurrency, editor.ErrorText);
    }

    [Fact]
    public async Task Delete_WhenEditing_DeletesAndCloses()
    {
        var alert = TestAlerts.Create();
        _ctx.Store.Alerts.Add(alert);
        await _ctx.Vm.LoadAsync(Ct);
        var editor = _ctx.Vm.BeginEdit(_ctx.Vm.Items[0])!;
        bool closed = false;
        editor.Closed += (_, _) => closed = true;

        Assert.True(editor.DeleteCommand.CanExecute(null));
        await editor.DeleteCommand.ExecuteAsync(null);

        Assert.Equal([$"Delete:{alert.Id}"], _ctx.Manager.Calls);
        Assert.True(closed);
        Assert.Empty(_ctx.Vm.Items);
    }

    [Fact]
    public async Task Delete_Failure_ErrorShown()
    {
        _ctx.Store.Alerts.Add(TestAlerts.Create());
        await _ctx.Vm.LoadAsync(Ct);
        var editor = _ctx.Vm.BeginEdit(_ctx.Vm.Items[0])!;
        _ctx.Manager.WriteFailure = new IOException("disk");

        await editor.DeleteCommand.ExecuteAsync(null);

        Assert.Equal(EnglishAppTexts.Instance.AlertErrorSaveFailed, editor.ErrorText);
        Assert.Same(editor, _ctx.Vm.Editor);
    }

    [Fact]
    public async Task Edit_RoundTripThreshold()
    {
        _ctx.Store.Alerts.Add(TestAlerts.Create(threshold: 1.23456789));
        await _ctx.Vm.LoadAsync(Ct);

        var editor = _ctx.Vm.BeginEdit(_ctx.Vm.Items[0])!;

        Assert.Equal(1.23456789, editor.Threshold);
    }
}
