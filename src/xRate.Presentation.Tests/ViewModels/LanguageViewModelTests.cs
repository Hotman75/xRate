using xRate.Presentation.Localization;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.ViewModels;

public class LanguageViewModelTests
{
    private readonly StubPreferences _preferences = new();

    private LanguageViewModel Create(bool isDemo = false) =>
        new(_preferences, _preferences.UpdateAsync, new ImmediateDispatcher(), EnglishAppTexts.Instance, isDemo);

    private LanguageViewModel Create(bool isDemo, string? languageInUse) =>
        new(_preferences, _preferences.UpdateAsync, new ImmediateDispatcher(), EnglishAppTexts.Instance, isDemo, languageInUse);

    [Fact]
    public void Options_SystemDefaultThenSevenNativeNames()
    {
        using var vm = Create();

        Assert.Equal(1 + LanguageCatalog.All.Count, vm.Options.Count);
        Assert.Null(vm.Options[0].Tag);
        Assert.True(vm.Options[0].IsSystemDefault);
        Assert.Equal("System default", vm.Options[0].DisplayName);
        Assert.Equal(
            LanguageCatalog.All.Select(l => (string?)l.Tag),
            vm.Options.Skip(1).Select(o => o.Tag));
        Assert.Equal("Français", vm.Options.Single(o => o.Tag == "fr-FR").DisplayName);
        Assert.Equal("日本語", vm.Options.Single(o => o.Tag == "ja-JP").DisplayName);
    }

    [Fact]
    public void Ctor_NoOverride_SystemDefaultWithoutMessageNorWrite()
    {
        using var vm = Create();

        Assert.True(vm.SelectedOption.IsSystemDefault);
        Assert.Equal(0, vm.SelectedIndex);
        Assert.False(vm.IsRestartRequired);
        Assert.Equal("Restart xRate to apply the language.", vm.RestartText);
        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Theory]
    [InlineData("fr-FR", "fr-FR")]
    [InlineData("fr", "fr-FR")]
    [InlineData("zh-Hans", "zh-Hans")]
    [InlineData("pt-br", "pt-BR")]
    public void Ctor_SavedOverride_SelectsCatalogLanguage(string saved, string expected)
    {
        _preferences.Current.LanguageOverride = saved;

        using var vm = Create();

        Assert.Equal(expected, vm.SelectedOption.Tag);
        Assert.False(vm.IsRestartRequired);
        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public void Ctor_UnknownOverride_SystemDefaultWithoutMessage()
    {
        _preferences.Current.LanguageOverride = "it-IT";

        using var vm = Create();

        Assert.True(vm.SelectedOption.IsSystemDefault);
        Assert.False(vm.IsRestartRequired);
        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public async Task Choose_WritesOverride_AndShowsRestartMessage()
    {
        using var vm = Create();
        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        vm.SelectedOption = vm.Options.Single(o => o.Tag == "de-DE");
        await vm.LastWrite;

        Assert.Equal("de-DE", _preferences.Current.LanguageOverride);
        Assert.Equal(1, _preferences.UpdateCount);
        Assert.True(vm.IsRestartRequired);
        Assert.Contains(nameof(LanguageViewModel.IsRestartRequired), changed);
        Assert.Contains(nameof(LanguageViewModel.SelectedIndex), changed);
    }

    [Fact]
    public async Task ChooseSystemDefault_WritesNull_AndBackToLanguageInUseHidesMessage()
    {
        _preferences.Current.LanguageOverride = "ja-JP";
        using var vm = Create();

        vm.SelectedOption = vm.Options[0];
        await vm.LastWrite;
        Assert.Null(_preferences.Current.LanguageOverride);
        Assert.True(vm.IsRestartRequired);

        vm.SelectedIndex = vm.Options.ToList().FindIndex(o => o.Tag == "ja-JP");
        await vm.LastWrite;
        Assert.Equal("ja-JP", _preferences.Current.LanguageOverride);
        Assert.False(vm.IsRestartRequired);
        Assert.Equal(2, _preferences.UpdateCount);
    }

    [Fact]
    public void SelectedIndex_OutOfRange_Ignored()
    {
        using var vm = Create();

        vm.SelectedIndex = -1;
        vm.SelectedIndex = vm.Options.Count;

        Assert.Equal(0, vm.SelectedIndex);
        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public void Demo_NothingWritten_ButMessageFollowsChoice()
    {
        using var vm = Create(isDemo: true, languageInUse: "fr");

        Assert.Equal("fr-FR", vm.SelectedOption.Tag);
        Assert.False(vm.IsRestartRequired);

        vm.SelectedOption = vm.Options.Single(o => o.Tag == "es-ES");

        Assert.Equal(0, _preferences.UpdateCount);
        Assert.Null(_preferences.Current.LanguageOverride);
        Assert.True(vm.IsRestartRequired);
    }

    [Fact]
    public void ExternalChange_ReselectsWithoutWriting()
    {
        using var vm = Create();

        _preferences.ChangeExternally(p => p.LanguageOverride = "es-ES");

        Assert.Equal("es-ES", vm.SelectedOption.Tag);
        Assert.True(vm.IsRestartRequired);   // language in use is still the system one
        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public async Task WriteFailure_ShowsSavedValue()
    {
        using var vm = Create();
        _preferences.UpdateFailure = new IOException("disk full");

        vm.SelectedOption = vm.Options.Single(o => o.Tag == "fr-FR");
        await vm.LastWrite;

        Assert.True(vm.SelectedOption.IsSystemDefault);
        Assert.False(vm.IsRestartRequired);
    }

    [Fact]
    public void Dispose_StopsListening()
    {
        var vm = Create();
        vm.Dispose();

        _preferences.ChangeExternally(p => p.LanguageOverride = "de-DE");

        Assert.True(vm.SelectedOption.IsSystemDefault);
    }
}
