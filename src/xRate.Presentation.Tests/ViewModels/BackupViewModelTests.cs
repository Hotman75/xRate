using xRate.Core.Alerts;
using xRate.Core.Backup;
using xRate.Core.Settings;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>Export / import of the settings (xrate-backup.json), with the real Core format.</summary>
public class BackupViewModelTests
{
    private readonly StubPreferences _preferences = new();
    private readonly FakeFileDialogs _files = new();
    private readonly FakeAlertStore _store = new();
    private readonly FakeAlertManager _alerts;
    private readonly SettingsBackup _backup = new();

    public BackupViewModelTests()
    {
        _alerts = new FakeAlertManager(_store);
    }

    private BackupViewModel Create(bool isDemo = false) =>
        new(_preferences, _preferences.UpdateAsync, _backup, _files, _alerts, isDemo, EnglishAppTexts.Instance);

    private static RateAlert Alert(string quote, double threshold, bool enabled = true) =>
        new(Guid.NewGuid(), "EUR", quote, AlertDirection.Above, threshold, enabled, false, null, null);

    [Fact]
    public async Task Export_SavesTheBackup()
    {
        _preferences.Current.Favorites = ["USD", "JPY"];
        _store.Alerts.Add(Alert("USD", 1.2));
        var vm = Create();

        await vm.ExportCommand.ExecuteAsync(null);

        var (name, ext, content) = Assert.Single(_files.Saved);
        Assert.Equal("xrate-backup.json", name);
        Assert.Equal(".json", ext);
        var document = _backup.Import(content);
        Assert.NotNull(document);
        Assert.Equal(["USD", "JPY"], document!.Preferences.Favorites);
        Assert.Single(document.Alerts);
        Assert.Equal("Saved", vm.StatusText);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task Import_AppliesTheBackedUpFields_AndAddsTheMissingAlerts()
    {
        var source = new AppPreferences
        {
            SourceCurrency = "GBP",
            Favorites = ["USD", "CHF"],
            Theme = AppTheme.Dark,
            CopyDecimalSeparator = CopyDecimalSeparator.Comma,
            Fees = new FeePreferences { Enabled = true, Percent = 2.5, Preset = FeePreset.Bank },
            CustomRates = [new CustomRatePreference { Base = "GBP", Quote = "USD", Rate = 1.3 }],
        };
        _files.OpenContent = _backup.Export(source, [Alert("USD", 1.2), Alert("CHF", 0.9, enabled: false)]);
        _store.Alerts.Add(Alert("USD", 1.2)); // already there
        _preferences.Current.StayInTray = true;
        _preferences.Current.Compact.HotkeyKey = 'Z';
        _preferences.Current.QuickConvertHotkey.Enabled = true;
        _preferences.Current.QuickConvertHotkey.Key = 'Q';
        var vm = Create();

        await vm.ImportCommand.ExecuteAsync(null);

        var p = _preferences.Current;
        Assert.Equal("GBP", p.SourceCurrency);
        Assert.Equal(["USD", "CHF"], p.Favorites);
        Assert.Equal(AppTheme.Dark, p.Theme);
        Assert.Equal(CopyDecimalSeparator.Comma, p.CopyDecimalSeparator);
        Assert.Equal(2.5, p.Fees.Percent);
        Assert.Single(p.CustomRates);
        Assert.True(p.StayInTray);              // outside the backup
        Assert.Equal('Z', p.Compact.HotkeyKey); // shortcuts never imported
        Assert.True(p.QuickConvertHotkey.Enabled);
        Assert.Equal('Q', p.QuickConvertHotkey.Key);
        Assert.Equal(2, _store.Alerts.Count);
        var chf = Assert.Single(_store.Alerts, a => a.Quote == "CHF");
        Assert.False(chf.IsEnabled);
        Assert.Equal("Settings imported", vm.StatusText);
        Assert.False(vm.HasError);
    }

    [Fact]
    public async Task Import_InvalidFile_ShowsTheError()
    {
        _files.OpenContent = "{ not a backup }";
        var vm = Create();

        await vm.ImportCommand.ExecuteAsync(null);

        Assert.Equal("This file can't be imported.", vm.StatusText);
        Assert.True(vm.HasError);
        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public async Task Import_Cancelled_ChangesNothing()
    {
        var vm = Create();

        await vm.ImportCommand.ExecuteAsync(null);

        Assert.Empty(vm.StatusText);
        Assert.Equal(0, _preferences.UpdateCount);
        Assert.Equal([".json"], _files.OpenRequests);
    }

    [Fact]
    public async Task Import_WriteFailure_ShowsTheError()
    {
        _files.OpenContent = _backup.Export(new AppPreferences(), []);
        _preferences.UpdateFailure = new IOException("locked");
        var vm = Create();

        await vm.ImportCommand.ExecuteAsync(null);

        Assert.True(vm.HasError);
    }

    [Fact]
    public async Task Import_UnexpectedWriteException_ShowsTheError_WithoutThrowing()
    {
        _files.OpenContent = _backup.Export(new AppPreferences(), []);
        _preferences.UpdateFailure = new InvalidOperationException("closed");
        var vm = Create();

        Assert.False(await RunImport(vm));

        Assert.Equal("This file can't be imported.", vm.StatusText);
        Assert.True(vm.HasError);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task Import_OpenDialogThrows_ShowsTheError()
    {
        _files.OpenFailure = new UnauthorizedAccessException("denied");
        var vm = Create();

        Assert.False(await RunImport(vm));

        Assert.True(vm.HasError);
        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public async Task Import_AlertsFailAfterPreferences_IsReportedAsPartial()
    {
        _files.OpenContent = _backup.Export(new AppPreferences { SourceCurrency = "GBP" }, [Alert("USD", 1.2)]);
        _alerts.WriteFailure = new IOException("locked");
        var vm = Create();

        Assert.False(await RunImport(vm));

        Assert.Equal("GBP", _preferences.Current.SourceCurrency);
        Assert.Equal("Settings imported, but some alerts couldn't be added.", vm.StatusText);
        Assert.True(vm.HasError);
    }

    [Fact]
    public async Task Import_AlertRefused_IsReportedAsPartial()
    {
        _files.OpenContent = _backup.Export(new AppPreferences(), [Alert("USD", 1.2)]);
        _alerts.ForcedError = AlertValidationError.SaveFailed;
        var vm = Create();

        Assert.False(await RunImport(vm));

        Assert.Equal("Settings imported, but some alerts couldn't be added.", vm.StatusText);
    }

    [Fact]
    public void Validate_RejectsAnIncompleteDocument_BeforeAnyWrite()
    {
        Assert.Null(BackupViewModel.Validate(null));
        Assert.Null(BackupViewModel.Validate(new BackupDocument(null!, [])));
        Assert.Null(BackupViewModel.Validate(new BackupDocument(new AppPreferences(), null!)));
        Assert.NotNull(BackupViewModel.Validate(new BackupDocument(new AppPreferences(), [])));
    }

    [Fact]
    public async Task Export_SaveThrows_ShowsTheError_WithoutThrowing()
    {
        _files.SaveFailure = new IOException("disk full");
        var vm = Create();

        await vm.ExportCommand.ExecuteAsync(null);

        Assert.Equal("The settings couldn't be exported.", vm.StatusText);
        Assert.True(vm.HasError);
        Assert.False(vm.IsBusy);
    }

    private static async Task<bool> RunImport(BackupViewModel vm)
    {
        await vm.ImportCommand.ExecuteAsync(null);
        return vm.StatusText == "Settings imported";
    }

    [Fact]
    public void DemoMode_Unavailable()
    {
        var vm = Create(isDemo: true);

        Assert.False(vm.IsAvailable);
        Assert.False(vm.ExportCommand.CanExecute(null));
        Assert.False(vm.ImportCommand.CanExecute(null));
    }
}
