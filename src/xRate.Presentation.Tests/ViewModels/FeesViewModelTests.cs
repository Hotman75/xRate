using xRate.Core.Settings;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>Fees (percentage, presets).</summary>
public class FeesViewModelTests
{
    private readonly StubPreferences _preferences = new();

    private FeesViewModel Create() =>
        new(_preferences, _preferences.UpdateAsync, new ImmediateDispatcher(), EnglishAppTexts.Instance);

    [Fact]
    public void Default_NoFee()
    {
        using var vm = Create();

        Assert.Equal(0, vm.FeePercent);
        Assert.Equal(FeePreset.None, vm.Preset);
        Assert.False(vm.IsEnabled);
        Assert.Equal("Typical values. Check your bank's terms.", vm.HintText);
        Assert.Equal("Visa", vm.PresetName(FeePreset.Visa));
        Assert.Equal(5, FeesViewModel.Presets.Count);
        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public void Preset_SetsItsPercent()
    {
        using var vm = Create();

        vm.Preset = FeePreset.Bank;

        Assert.Equal(2.5, vm.FeePercent);
        Assert.True(vm.IsEnabled);
        Assert.True(_preferences.Current.Fees.Enabled);
        Assert.Equal(2.5, _preferences.Current.Fees.Percent);
        Assert.Equal(FeePreset.Bank, _preferences.Current.Fees.Preset);
    }

    [Fact]
    public void Percent_SelectsTheMatchingPreset_OrCustom()
    {
        using var vm = Create();

        vm.FeePercent = 0.4;
        Assert.Equal(FeePreset.Visa, vm.Preset);

        vm.FeePercent = 1.75;
        Assert.Equal(FeePreset.Custom, vm.Preset);
        Assert.Equal(1.75, _preferences.Current.Fees.Percent);
        Assert.Equal(FeePreset.Custom, _preferences.Current.Fees.Preset);
    }

    [Theory]
    [InlineData(40, 25)]
    [InlineData(-40, -25)]
    [InlineData(double.NaN, 0)]
    public void Percent_IsClamped(double typed, double expected)
    {
        using var vm = Create();

        vm.FeePercent = typed;

        Assert.Equal(expected, vm.FeePercent);
        Assert.Equal(expected, _preferences.Current.Fees.Percent);
    }

    [Fact]
    public void CustomPreset_StaysSelectedUntilAPercentIsTyped()
    {
        using var vm = Create();

        vm.Preset = FeePreset.Custom;
        Assert.Equal(FeePreset.Custom, vm.Preset);
        Assert.False(_preferences.Current.Fees.Enabled);

        vm.FeePercent = 1.2;
        Assert.Equal(FeePreset.Custom, vm.Preset);
        Assert.True(_preferences.Current.Fees.Enabled);
    }

    [Fact]
    public void Clear_TurnsTheFeeOff()
    {
        using var vm = Create();
        vm.Preset = FeePreset.Visa;

        vm.ClearCommand.Execute(null);

        Assert.Equal(0, vm.FeePercent);
        Assert.Equal(FeePreset.None, vm.Preset);
        Assert.False(_preferences.Current.Fees.Enabled);
        Assert.False(vm.ClearCommand.CanExecute(null));
    }

    [Fact]
    public void ExternalChange_IsReadBackWithoutWriting()
    {
        using var vm = Create();

        _preferences.ChangeExternally(p => p.Fees = new FeePreferences { Enabled = true, Percent = 3, Preset = FeePreset.Custom });

        Assert.Equal(3, vm.FeePercent);
        Assert.Equal(FeePreset.Custom, vm.Preset);
        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public void WriteFailure_ShowsTheSavedValues()
    {
        using var vm = Create();
        _preferences.UpdateFailure = new IOException("locked");

        vm.Preset = FeePreset.Bank;

        Assert.Equal(0, vm.FeePercent);
        Assert.Equal(FeePreset.None, vm.Preset);
    }

    [Fact]
    public void ApplyCustomPercent_SetsCustom_WrittenOnce()
    {
        using var vm = Create();

        vm.ApplyCustomPercent(2.3);

        Assert.Equal(2.3, vm.FeePercent);
        Assert.Equal(FeePreset.Custom, vm.Preset);
        Assert.Equal(1, _preferences.UpdateCount);
        Assert.True(_preferences.Current.Fees.Enabled);
        Assert.Equal(2.3, _preferences.Current.Fees.Percent);
        Assert.Equal(FeePreset.Custom, _preferences.Current.Fees.Preset);
    }

    [Theory]
    [InlineData(40, 25, FeePreset.Custom)]
    [InlineData(0, 0, FeePreset.None)]
    public void ApplyCustomPercent_ClampedOrOff(double percent, double expected, FeePreset preset)
    {
        using var vm = Create();

        vm.ApplyCustomPercent(percent);

        Assert.Equal(expected, vm.FeePercent);
        Assert.Equal(preset, vm.Preset);
    }

    [Fact]
    public void Dispose_DisposesTheBankCheck()
    {
        var board = new FakeBoardController(BoardStates.Default());
        var vm = Create();
        var check = new BankMarkupViewModel(board, (_, _) => null, vm.ApplyCustomPercent, EnglishAppTexts.Instance);
        vm.BankCheck = check;

        vm.Dispose();
        board.Publish(BoardStates.Default() with { Quotes = [] });

        Assert.Equal(4, check.Currencies.Count);
    }
}
