using xRate.Core.Currencies;
using xRate.Core.Settings;
using xRate.Presentation.Launch;
using xRate.Presentation.Onboarding;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.Onboarding;

public class OnboardingViewModelTests
{
    private readonly StubPreferences _preferences = new();
    private readonly FakeBoardController _board = new();
    private readonly FakeCurrencyCatalog _catalog = new();

    public OnboardingViewModelTests()
    {
        _preferences.Current.SourceCurrency = "EUR";
        _preferences.Current.Favorites = ["USD", "GBP"];
        _preferences.Current.SelectedFavorite = "GBP";
    }

    private OnboardingViewModel Create() =>
        new(_preferences, _preferences.UpdateAsync, _board, _catalog, new EnglishAppTexts());

    private CurrencyInfo Info(string code)
    {
        Assert.True(_catalog.TryGet(code, out var info));
        return info;
    }

    private static string[] Codes(OnboardingViewModel vm) => [.. vm.Favorites.Select(f => f.Code.Value)];

    [Fact]
    public void Ctor_PrefillsFromPreferencesWithoutWriting()
    {
        _preferences.Current.StayInTray = true;
        _preferences.Current.Favorites = ["USD", "ZZZ", "EUR", "USD", "GBP"];

        using var vm = Create();

        Assert.Equal("EUR", vm.Source.Code.Value);
        Assert.Equal(["USD", "GBP"], Codes(vm));
        Assert.True(vm.StayInTray);
        Assert.False(vm.IsFinished);
        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public void SetSource_FavoriteBecomesSource_OldSourceTakesItsPlace()
    {
        using var vm = Create();

        vm.SetSource(Info("GBP"));

        Assert.Equal("GBP", vm.Source.Code.Value);
        Assert.Equal(["USD", "EUR"], Codes(vm));
    }

    [Fact]
    public void AddFavorite_RejectsSourceDuplicatesAndLimit()
    {
        using var vm = Create();

        Assert.False(vm.AddFavorite(Info("EUR")));
        Assert.False(vm.AddFavorite(Info("USD")));
        Assert.True(vm.AddFavorite(Info("JPY")));
        Assert.Equal(["USD", "GBP", "JPY"], Codes(vm));

        while (vm.Favorites.Count < AppPreferences.MaxFavorites)
        {
            vm.Favorites.Add(new CurrencyInfo(CurrencyCode.Parse("QQ" + (char)('A' + vm.Favorites.Count)), "Test", CurrencyKind.Fiat, null));
        }
        Assert.False(vm.CanAddFavorite);
        Assert.False(vm.AddFavorite(Info("CHF")));
    }

    [Fact]
    public void RemoveFavorite_RemovesIt()
    {
        using var vm = Create();

        vm.RemoveFavoriteCommand.Execute(Info("USD"));

        Assert.Equal(["GBP"], Codes(vm));
    }

    [Fact]
    public void Picker_AddMode_ExcludesSourceAndFavorites_AndAddsChoice()
    {
        using var vm = Create();

        vm.OpenAddFavoritePicker();
        Assert.True(vm.IsPickerOpen);
        Assert.Equal(CurrencyPickerMode.AddFavorite, vm.PickerMode);
        Assert.Equal(["CHF", "JPY"], vm.Picker.Results.Select(r => r.Code.Value).Order());

        vm.Picker.ChooseCommand.Execute(Info("JPY"));

        Assert.False(vm.IsPickerOpen);
        Assert.Equal(["USD", "GBP", "JPY"], Codes(vm));
    }

    [Fact]
    public void Picker_SourceMode_ChangesSource()
    {
        using var vm = Create();

        vm.OpenSourcePicker();
        vm.Picker.ChooseCommand.Execute(Info("CHF"));

        Assert.Equal("CHF", vm.Source.Code.Value);
        Assert.False(vm.IsPickerOpen);
    }

    [Fact]
    public async Task Complete_WritesChoicesAndCompletedInOneWrite_AndAppliesSourceToBoard()
    {
        using var vm = Create();
        int finished = 0;
        vm.Finished += (_, _) => finished++;
        vm.SetSource(Info("USD"));
        vm.AddFavorite(Info("JPY"));
        vm.RemoveFavorite(Info("GBP"));
        vm.StayInTray = true;

        await vm.CompleteCommand.ExecuteAsync(null);

        var p = _preferences.Current;
        Assert.Equal(1, _preferences.UpdateCount);
        Assert.Equal("USD", p.SourceCurrency);
        Assert.Equal(["EUR", "JPY"], p.Favorites);
        Assert.Equal("EUR", p.SelectedFavorite);
        Assert.True(p.StayInTray);
        Assert.True(p.Onboarding.Completed);
        Assert.Contains("SetSource:USD", _board.Calls);
        Assert.True(vm.IsFinished);
        Assert.Equal(1, finished);
    }

    [Fact]
    public async Task Complete_SameSource_DoesNotTouchBoard()
    {
        using var vm = Create();

        await vm.CompleteCommand.ExecuteAsync(null);

        Assert.DoesNotContain(_board.Calls, c => c.StartsWith("SetSource", StringComparison.Ordinal));
        Assert.Equal("GBP", _preferences.Current.SelectedFavorite);
        Assert.True(_preferences.Current.Onboarding.Completed);
    }

    [Fact]
    public async Task Complete_SourceLeftAsPrefilled_DoesNotChangeTheBoard_EvenWhenItsSourceDiffers()
    {
        _board.Publish(_board.State with { Source = CurrencyCode.Parse("CHF") });
        using var vm = Create();

        await vm.CompleteCommand.ExecuteAsync(null);

        Assert.DoesNotContain(_board.Calls, c => c.StartsWith("SetSource", StringComparison.Ordinal));
        Assert.Equal("EUR", _preferences.Current.SourceCurrency);
    }

    [Fact]
    public async Task CompleteUnchanged_StoredFavoritesNeedingCleaning_WritesTheCleanedList()
    {
        _preferences.Current.Favorites = ["USD", "ZZZ", "EUR", "USD", "GBP"];
        _preferences.Current.SelectedFavorite = "ZZZ";
        using var vm = Create();

        await vm.CompleteCommand.ExecuteAsync(null);

        var p = _preferences.Current;
        Assert.Equal(["USD", "GBP"], p.Favorites);
        Assert.Equal("USD", p.SelectedFavorite);
        Assert.Equal("EUR", p.SourceCurrency);
        Assert.DoesNotContain(_board.Calls, c => c.StartsWith("SetSource", StringComparison.Ordinal));
    }

    [Fact]
    public async Task CompleteUnchanged_CleanStoredFavorites_AreNotRewritten()
    {
        using var vm = Create();

        await vm.CompleteCommand.ExecuteAsync(null);

        Assert.Equal(["USD", "GBP"], _preferences.Current.Favorites);
        Assert.Equal("GBP", _preferences.Current.SelectedFavorite);
    }

    [Fact]
    public async Task CompleteUnchanged_StoredFavoritesRewrittenMeanwhile_AreKept()
    {
        _preferences.Current.Favorites = ["USD", "USD", "GBP"];
        using var vm = Create();
        _preferences.ChangeExternally(p => p.Favorites = ["USD", "USD", "GBP", "CHF"]);

        await vm.CompleteCommand.ExecuteAsync(null);

        Assert.Equal(["USD", "USD", "GBP", "CHF"], _preferences.Current.Favorites);
    }

    [Fact]
    public async Task Skip_OnlyMarksCompleted()
    {
        using var vm = Create();
        vm.SetSource(Info("CHF"));
        vm.StayInTray = true;

        await vm.SkipCommand.ExecuteAsync(null);

        var p = _preferences.Current;
        Assert.True(p.Onboarding.Completed);
        Assert.Equal("EUR", p.SourceCurrency);
        Assert.Equal(["USD", "GBP"], p.Favorites);
        Assert.False(p.StayInTray);
        Assert.Empty(_board.Calls);
        Assert.True(vm.IsFinished);
    }

    [Fact]
    public async Task FinishedTwice_WritesOnce()
    {
        using var vm = Create();

        await vm.CompleteCommand.ExecuteAsync(null);
        await vm.SkipCommand.ExecuteAsync(null);

        Assert.Equal(1, _preferences.UpdateCount);
    }

    [Fact]
    public async Task WriteFailure_StillFinishes()
    {
        _preferences.UpdateFailure = new IOException("locked");
        using var vm = Create();

        await vm.CompleteCommand.ExecuteAsync(null);

        Assert.True(vm.IsFinished);
    }

    [Theory]
    [InlineData(false, false, DemoScreen.Main, true)]
    [InlineData(true, false, DemoScreen.Main, false)]
    [InlineData(false, true, DemoScreen.Main, false)]
    [InlineData(false, true, DemoScreen.Compact, false)]
    [InlineData(true, true, DemoScreen.Welcome, true)]
    [InlineData(true, false, DemoScreen.Welcome, false)]
    public void ShouldShow_FollowsCompletedOrDemoScreen(bool completed, bool demo, DemoScreen screen, bool expected)
    {
        var p = new AppPreferences { Onboarding = new OnboardingState { Completed = completed } };
        var launch = LaunchOptions.Default with { Demo = demo, Screen = screen };

        Assert.Equal(expected, OnboardingViewModel.ShouldShow(p, launch));
    }
}
