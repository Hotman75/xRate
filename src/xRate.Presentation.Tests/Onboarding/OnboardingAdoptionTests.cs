using xRate.Core.Settings;
using xRate.Presentation.Launch;
using xRate.Presentation.Onboarding;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.Onboarding;

/// <summary>
/// First launch of the app on a preferences.json created by the Command Palette extension (favorites and fee edited
/// before the app ever ran, welcome not completed): the welcome is offered, prefilled with that file, and finishing it
/// never overwrites what the extension wrote.
/// </summary>
public class OnboardingAdoptionTests
{
    private readonly StubPreferences _preferences = new();
    private readonly FakeBoardController _board = new();
    private readonly FakeCurrencyCatalog _catalog = new();

    public OnboardingAdoptionTests()
    {
        // As SharedFavoritesEditor / SharedFeeEditor create it: initial preferences plus the extension edits.
        var p = _preferences.Current;
        p.SourceCurrency = "EUR";
        p.Favorites = ["USD", "GBP", "JPY"];
        p.SelectedFavorite = null;
        p.Fees = new FeePreferences { Enabled = true, Percent = 2.5, Preset = FeePreset.Bank };
        p.Onboarding = new OnboardingState { Completed = false };
    }

    private OnboardingViewModel Create() =>
        new(_preferences, _preferences.UpdateAsync, _board, _catalog, new EnglishAppTexts());

    [Fact]
    public void Welcome_IsOffered_PrefilledWithTheExtensionFavorites()
    {
        Assert.True(OnboardingViewModel.ShouldShow(_preferences.Current, LaunchOptions.Default));

        using var vm = Create();

        Assert.Equal("EUR", vm.Source.Code.Value);
        Assert.Equal(["USD", "GBP", "JPY"], vm.Favorites.Select(f => f.Code.Value));
        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public async Task CompleteUnchanged_KeepsFavoritesFeesAndSource()
    {
        using var vm = Create();

        await vm.CompleteCommand.ExecuteAsync(null);

        var p = _preferences.Current;
        Assert.True(p.Onboarding.Completed);
        Assert.Equal("EUR", p.SourceCurrency);
        Assert.Equal(["USD", "GBP", "JPY"], p.Favorites);
        Assert.Null(p.SelectedFavorite);
        Assert.Equal(2.5, p.Fees.Percent);
        Assert.Equal(FeePreset.Bank, p.Fees.Preset);
        Assert.True(p.Fees.Enabled);
        Assert.Empty(_board.Calls);
    }

    [Fact]
    public async Task CompleteUnchanged_KeepsAnExtensionEditMadeWhileTheDialogWasOpen()
    {
        using var vm = Create();

        // The extension adds a favorite and changes the fee while the welcome is shown.
        _preferences.ChangeExternally(p =>
        {
            p.Favorites = [.. p.Favorites, "CHF"];
            p.Fees = new FeePreferences { Enabled = true, Percent = 0.4, Preset = FeePreset.Visa };
        });
        await vm.CompleteCommand.ExecuteAsync(null);

        var p = _preferences.Current;
        Assert.True(p.Onboarding.Completed);
        Assert.Equal(["USD", "GBP", "JPY", "CHF"], p.Favorites);
        Assert.Equal(FeePreset.Visa, p.Fees.Preset);
    }

    [Fact]
    public async Task CompleteWithAChange_WritesTheChoices_AndKeepsTheFee()
    {
        using var vm = Create();
        vm.RemoveFavorite(vm.Favorites[1]);

        await vm.CompleteCommand.ExecuteAsync(null);

        var p = _preferences.Current;
        Assert.Equal(["USD", "JPY"], p.Favorites);
        Assert.Equal("USD", p.SelectedFavorite);
        Assert.Equal(FeePreset.Bank, p.Fees.Preset);
        Assert.Equal(2.5, p.Fees.Percent);
    }

    [Fact]
    public async Task Skip_KeepsEverythingTheExtensionWrote()
    {
        using var vm = Create();

        await vm.SkipCommand.ExecuteAsync(null);

        var p = _preferences.Current;
        Assert.True(p.Onboarding.Completed);
        Assert.Equal(["USD", "GBP", "JPY"], p.Favorites);
        Assert.Equal(FeePreset.Bank, p.Fees.Preset);
    }

    [Fact]
    public void FeesPanel_ShowsTheExtensionFee_WithoutWriting()
    {
        using var fees = new FeesViewModel(_preferences, _preferences.UpdateAsync, new ImmediateDispatcher(), EnglishAppTexts.Instance);

        Assert.Equal(FeePreset.Bank, fees.Preset);
        Assert.Equal(2.5, fees.FeePercent);
        Assert.True(fees.IsEnabled);
        Assert.Equal(0, _preferences.UpdateCount);
    }
}
