using xRate.Core.Services;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Services;

/// <summary><see cref="SettingsService.HasStoredSettings"/>: a pair read from settings.json, not the EUR / USD defaults.</summary>
public class SettingsServiceStoredTests
{
    [Fact]
    public void BeforeFirstRead_False()
    {
        using var temp = new TempDirectory();

        Assert.False(new SettingsService(temp.File("settings.json")).HasStoredSettings);
    }

    [Fact]
    public void MissingFile_False()
    {
        using var temp = new TempDirectory();
        var service = new SettingsService(temp.File("settings.json"));

        var settings = service.GetSettings(forceReload: true);

        Assert.Equal(("EUR", "USD"), (settings.DefaultFrom, settings.DefaultTo));
        Assert.False(service.HasStoredSettings);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("")]
    [InlineData("{ \"DefaultFrom\": ")]
    [InlineData("[1, 2]")]
    public void NullOrCorruptFile_False(string content)
    {
        using var temp = new TempDirectory();
        string path = temp.File("settings.json");
        File.WriteAllText(path, content);
        var service = new SettingsService(path);

        service.GetSettings(forceReload: true);

        Assert.False(service.HasStoredSettings);
    }

    [Fact]
    public void ReadableFile_True_EvenWithUnknownCodesReplaced()
    {
        using var temp = new TempDirectory();
        string path = temp.File("settings.json");
        File.WriteAllText(path, """{ "DefaultFrom": "GBP", "DefaultTo": "ZZZ" }""");
        var service = new SettingsService(path);

        var settings = service.GetSettings(forceReload: true);

        Assert.Equal(("GBP", "USD"), (settings.DefaultFrom, settings.DefaultTo));
        Assert.True(service.HasStoredSettings);
    }

    [Fact]
    public async Task AfterSuccessfulSave_True_ThenFalseWhenFileDeleted()
    {
        using var temp = new TempDirectory();
        string path = temp.File("settings.json");
        var service = new SettingsService(path);
        service.GetSettings(forceReload: true);
        Assert.False(service.HasStoredSettings);

        Assert.True(await service.SaveSettingsAsync(new UserSettings { DefaultFrom = "CHF", DefaultTo = "JPY" }));
        Assert.True(service.HasStoredSettings);

        File.Delete(path);
        service.GetSettings(forceReload: true);
        Assert.False(service.HasStoredSettings);
    }
}
