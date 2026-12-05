using System.Globalization;
using xRate.Core.Settings;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.ViewModels;
using static xRate.Presentation.Tests.Fakes.BoardStates;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>
/// "Decimal separator in copies": settings list (load, write, index) and its effect on the app copies (formatted copies
/// only, the display keeps the culture).
/// </summary>
public class CopySeparatorTests
{
    private readonly StubPreferences _preferences = new();

    private SettingsViewModel CreateSettings() => new(_preferences, _preferences.UpdateAsync, new ImmediateDispatcher());

    private static MainViewModelFixture Board(string culture, CopyDecimalSeparator separator)
    {
        var f = new MainViewModelFixture(
            Default(selected: "USD") with { Quotes = [Quote("USD", 1371.13, 1.0969), Quote("IRR", 2142851.37, 42851.0274)] },
            culture,
            composed: true);
        f.Preferences.Current.CopyDecimalSeparator = separator;
        return f;
    }

    [Fact]
    public void Settings_DefaultIsAutomatic_WithoutWriting()
    {
        using var vm = CreateSettings();

        Assert.Equal(CopyDecimalSeparator.Automatic, vm.CopyDecimalSeparator);
        Assert.Equal(0, vm.CopyDecimalSeparatorIndex);
        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public void Settings_LoadsTheStoredValue()
    {
        _preferences.Current.CopyDecimalSeparator = CopyDecimalSeparator.Comma;

        using var vm = CreateSettings();

        Assert.Equal(CopyDecimalSeparator.Comma, vm.CopyDecimalSeparator);
        Assert.Equal(2, vm.CopyDecimalSeparatorIndex);
        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public void Settings_UndefinedStoredValue_ShownAsAutomatic()
    {
        _preferences.Current.CopyDecimalSeparator = (CopyDecimalSeparator)9;

        using var vm = CreateSettings();

        Assert.Equal(CopyDecimalSeparator.Automatic, vm.CopyDecimalSeparator);
    }

    [Fact]
    public void Settings_IndexChange_WritesThePreference()
    {
        using var vm = CreateSettings();

        vm.CopyDecimalSeparatorIndex = 1;

        Assert.Equal(CopyDecimalSeparator.Period, vm.CopyDecimalSeparator);
        Assert.Equal(CopyDecimalSeparator.Period, _preferences.Current.CopyDecimalSeparator);
        Assert.Equal(1, _preferences.UpdateCount);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public void Settings_OutOfRangeIndex_Ignored(int index)
    {
        _preferences.Current.CopyDecimalSeparator = CopyDecimalSeparator.Comma;
        using var vm = CreateSettings();

        vm.CopyDecimalSeparatorIndex = index;

        Assert.Equal(CopyDecimalSeparator.Comma, vm.CopyDecimalSeparator);
        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public void Settings_ExternalChange_Reloaded_WithoutWriting()
    {
        using var vm = CreateSettings();

        _preferences.ChangeExternally(p => p.CopyDecimalSeparator = CopyDecimalSeparator.Period);

        Assert.Equal(CopyDecimalSeparator.Period, vm.CopyDecimalSeparator);
        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public void RowCopies_Comma_InAnEnglishBoard()
    {
        using var f = Board("en-US", CopyDecimalSeparator.Comma);

        f.Row("USD").CopyAmountCommand.Execute(null);
        Assert.Equal("1371,13", f.Clipboard.LastText);

        f.Row("IRR").CopyAmountWithCodeCommand.Execute(null);
        Assert.Equal("2142851,37 IRR", f.Clipboard.LastText);

        f.Row("IRR").CopyRateCommand.Execute(null);
        Assert.Equal("42851,0274", f.Clipboard.LastText);
    }

    [Fact]
    public void RowCopies_Period_InAFrenchBoard()
    {
        using var f = Board("fr-FR", CopyDecimalSeparator.Period);

        f.Row("USD").CopyAmountCommand.Execute(null);
        Assert.Equal("1371.13", f.Clipboard.LastText);

        f.Vm.Source.CopyRateCommand.Execute(null);
        Assert.Equal("1.0969", f.Clipboard.LastText);
    }

    [Fact]
    public void RowCopies_Automatic_KeepTheCulture()
    {
        using var f = Board("fr-FR", CopyDecimalSeparator.Automatic);

        f.Row("USD").CopyAmountCommand.Execute(null);

        Assert.Equal("1371,13", f.Clipboard.LastText);
    }

    [Fact]
    public void ChangedSetting_AppliesToTheNextCopy()
    {
        using var f = Board("en-US", CopyDecimalSeparator.Automatic);
        f.Row("USD").CopyAmountCommand.Execute(null);
        Assert.Equal("1371.13", f.Clipboard.LastText);

        f.Preferences.ChangeExternally(p => p.CopyDecimalSeparator = CopyDecimalSeparator.Comma);
        f.Row("USD").CopyAmountCommand.Execute(null);

        Assert.Equal("1371,13", f.Clipboard.LastText);
    }

    [Fact]
    public void CopyFeedback_CultureFor_ResolvesWithThePreferences()
    {
        var clipboard = new FakeClipboard();
        _preferences.Current.CopyDecimalSeparator = CopyDecimalSeparator.Comma;
        using var copy = new CopyFeedbackViewModel(
            clipboard, xRate.Presentation.Text.EnglishAppTexts.Instance, new FakeAnnouncer(), new ImmediateDispatcher(), TimeProvider.System, _preferences);

        CultureInfo culture = copy.CultureFor(CultureInfo.GetCultureInfo("en-US"));

        Assert.Equal(",", culture.NumberFormat.NumberDecimalSeparator);
    }

    [Fact]
    public void CopyFeedback_WithoutPreferences_KeepsTheDisplayCulture()
    {
        CultureInfo en = CultureInfo.GetCultureInfo("en-US");
        using var copy = new CopyFeedbackViewModel(
            new FakeClipboard(), xRate.Presentation.Text.EnglishAppTexts.Instance, new FakeAnnouncer(), new ImmediateDispatcher(), TimeProvider.System);

        Assert.Same(en, copy.CultureFor(en));
    }
}
