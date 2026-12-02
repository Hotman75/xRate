using System.Globalization;
using xRate.Core.Models;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Shell;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.Tray;
using static xRate.Presentation.Tests.Fakes.BoardStates;

namespace xRate.Presentation.Tests.Tray;

/// <summary>Phase 7b : infobulle vivante et entrée « Quick convert ».</summary>
public sealed class TrayViewModelLiveTests : IDisposable
{
    private readonly FakeShellWindows _windows = new() { IsMainVisible = true };
    private readonly StubPreferences _preferences = new();
    private readonly FakeTrayIcon _icon = new();
    private readonly FakeTrayMenuPresenter _menu = new();
    private readonly FakeBoardController _board = new(Default());
    private readonly ScriptedRatesService _rates = new() { RatesDate = new DateOnly(2026, 12, 1) };
    private readonly RecordingPopup _popup = new();
    private readonly ShellCoordinator _shell;

    public TrayViewModelLiveTests()
    {
        _shell = new ShellCoordinator(_windows, _preferences, new ImmediateDispatcher(), false);
    }

    public void Dispose() => _shell.Dispose();

    private TrayViewModel Create(ITrayPopup? popup) => new(
        _icon, _menu, _shell, EnglishAppTexts.Instance, _board, _rates, new ImmediateDispatcher(), popup, () => CultureInfo.InvariantCulture);

    [Fact]
    public void ToolTip_ShowsTheBoardRates()
    {
        using var tray = Create(null);

        Assert.StartsWith("xRate\n1 EUR = 1.1000 USD\n1 EUR = 0.8500 GBP\nRates from ", _icon.ToolTip, StringComparison.Ordinal);
        Assert.Equal(tray.ToolTip, _icon.ToolTip);
    }

    [Fact]
    public void ToolTip_FollowsTheBoardAndTheSyncState()
    {
        using var tray = Create(null);

        _board.Publish(Default() with { Quotes = [Quote("USD", 120, 1.2)] });
        Assert.Contains("1 EUR = 1.2000 USD", _icon.ToolTip, StringComparison.Ordinal);
        Assert.DoesNotContain("GBP", _icon.ToolTip, StringComparison.Ordinal);

        _rates.LastSyncStatus = SyncStatus.Offline;
        _rates.RaiseSyncStateChanged();
        Assert.Contains("Offline · rates from", _icon.ToolTip, StringComparison.Ordinal);
    }

    [Fact]
    public void ToolTip_StopsAfterDispose()
    {
        var tray = Create(null);
        string before = _icon.ToolTip!;
        tray.Dispose();

        _board.Publish(Default() with { Quotes = [Quote("USD", 120, 1.2)] });

        Assert.Equal(before, _icon.ToolTip);
    }

    [Fact]
    public void WithoutPopup_MenuUnchanged()
    {
        using var tray = Create(null);

        Assert.DoesNotContain(tray.MenuItems, i => i.Id == TrayViewModel.QuickConvertId);
        Assert.False(tray.OnMenuItemChosen(TrayViewModel.QuickConvertId));
    }

    [Fact]
    public void WithPopup_QuickConvertOpensItAtTheMenuAnchor()
    {
        using var tray = Create(_popup);

        Assert.Collection(
            tray.MenuItems,
            i => Assert.Equal(TrayViewModel.OpenId, i.Id),
            i => Assert.Equal(TrayViewModel.CompactModeId, i.Id),
            i => Assert.Equal(new TrayMenuItem(TrayViewModel.QuickConvertId, "Quick convert"), i),
            i => Assert.True(i.IsSeparator),
            i => Assert.Equal(TrayViewModel.QuitId, i.Id));

        _icon.RequestMenu(new ScreenPoint(1800, 1060));
        Assert.True(tray.OnMenuItemChosen(TrayViewModel.QuickConvertId));

        Assert.Equal([new ScreenPoint(1800, 1060)], _popup.Shown);
    }

    [Fact]
    public void Dispose_HidesThePopup()
    {
        var tray = Create(_popup);

        tray.Dispose();

        Assert.Equal(1, _popup.HideCount);
    }

    private sealed class RecordingPopup : ITrayPopup
    {
        public List<ScreenPoint> Shown { get; } = [];

        public int HideCount { get; private set; }

        public void Show(ScreenPoint anchor) => Shown.Add(anchor);

        public void Hide() => HideCount++;
    }
}
