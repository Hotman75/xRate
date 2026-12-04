using xRate.Presentation.Shell;
using xRate.Presentation.Tests.Fakes;

namespace xRate.Presentation.Tests.Shell;

/// <summary>Window lifecycle table x StayInTray, and need for the icon.</summary>
public class ShellCoordinatorTests
{
    private readonly FakeShellWindows _windows = new() { IsMainVisible = true };
    private readonly StubPreferences _preferences = new();

    private ShellCoordinator Create(bool stayInTray = false, bool demo = false)
    {
        _preferences.Current.StayInTray = stayInTray;
        return new ShellCoordinator(_windows, _preferences, new ImmediateDispatcher(), demo);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompactMode_HidesMain_ShowsCompact(bool stayInTray)
    {
        using var shell = Create(stayInTray);

        shell.ShowCompactMode();

        Assert.False(_windows.IsMainVisible);
        Assert.True(_windows.IsCompactVisible);
        Assert.Equal(stayInTray, shell.IsTrayIconNeeded);
        Assert.Equal(0, _windows.ExitCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Expand_HidesCompact_ShowsMain(bool stayInTray)
    {
        _windows.IsMainVisible = false;
        _windows.IsCompactVisible = true;
        using var shell = Create(stayInTray);

        shell.Expand();

        Assert.True(_windows.IsMainVisible);
        Assert.False(_windows.IsCompactVisible);
        Assert.Equal(stayInTray, shell.IsTrayIconNeeded);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Hotkey_TogglesCompact_LeavesMainAlone(bool stayInTray)
    {
        using var shell = Create(stayInTray);

        shell.ToggleCompact();
        Assert.True(_windows.IsCompactVisible);
        Assert.True(_windows.IsMainVisible);

        shell.ToggleCompact();
        Assert.False(_windows.IsCompactVisible);
        Assert.True(_windows.IsMainVisible);
        Assert.Equal(0, _windows.ExitCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Hotkey_HidingLastWindow_NeverExits_IconShown(bool stayInTray)
    {
        _windows.IsMainVisible = false;
        _windows.IsCompactVisible = true;
        using var shell = Create(stayInTray);

        shell.ToggleCompact();

        Assert.Equal(0, _windows.ExitCount);
        Assert.True(shell.IsTrayIconNeeded);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void CloseLastWindow_ExitsOnlyWithoutStayInTray(bool stayInTray, bool exits)
    {
        using var shell = Create(stayInTray);

        bool result = shell.CloseWindow(ShellWindow.Main);

        Assert.False(_windows.IsMainVisible);
        Assert.Equal(exits, result);
        Assert.Equal(exits ? 1 : 0, _windows.ExitCount);
        Assert.Equal(exits, shell.HasExited);
        if (!exits) Assert.True(shell.IsTrayIconNeeded);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void CloseLastWindow_WithStayInTray_ExitsWhenTheIconIsUnavailable(bool trayAvailable, bool exits)
    {
        _preferences.Current.StayInTray = true;
        using var shell = new ShellCoordinator(
            _windows, _preferences, new ImmediateDispatcher(), demoMode: false, isTrayAvailable: () => trayAvailable);

        bool result = shell.CloseWindow(ShellWindow.Main);

        Assert.Equal(exits, result);
        Assert.Equal(exits ? 1 : 0, _windows.ExitCount);
    }

    [Fact]
    public void CloseLastWindow_WithStayInTray_ExitsWhenTheAvailabilityCheckThrows()
    {
        _preferences.Current.StayInTray = true;
        using var shell = new ShellCoordinator(
            _windows, _preferences, new ImmediateDispatcher(), isTrayAvailable: () => throw new InvalidOperationException());

        Assert.True(shell.CloseWindow(ShellWindow.Main));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void CloseCompact_WhenLast_ExitsOnlyWithoutStayInTray(bool stayInTray, bool exits)
    {
        _windows.IsMainVisible = false;
        _windows.IsCompactVisible = true;
        using var shell = Create(stayInTray);

        Assert.Equal(exits, shell.CloseWindow(ShellWindow.Compact));
        Assert.False(_windows.IsCompactVisible);
        Assert.Equal(exits ? 1 : 0, _windows.ExitCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CloseOneOfTwoWindows_HidesOnly(bool stayInTray)
    {
        _windows.IsCompactVisible = true;
        using var shell = Create(stayInTray);

        Assert.False(shell.CloseWindow(ShellWindow.Compact));

        Assert.True(_windows.IsMainVisible);
        Assert.False(_windows.IsCompactVisible);
        Assert.Equal(0, _windows.ExitCount);
        Assert.Equal(stayInTray, shell.IsTrayIconNeeded);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ActivateMain_ShowsMain_KeepsCompact(bool stayInTray)
    {
        _windows.IsMainVisible = false;
        _windows.IsCompactVisible = true;
        using var shell = Create(stayInTray);

        shell.ActivateMain();

        Assert.True(_windows.IsMainVisible);
        Assert.True(_windows.IsCompactVisible);
        Assert.Equal(["ShowMain"], _windows.Calls);
    }

    [Fact]
    public void ActivateMain_FromTray_HidesIconWithoutStayInTray()
    {
        _windows.IsMainVisible = false;
        using var shell = Create();
        Assert.True(shell.IsTrayIconNeeded);

        shell.ActivateMain();

        Assert.False(shell.IsTrayIconNeeded);
    }

    [Fact]
    public void Quit_ExitsOnce_ThenIgnoresCommands()
    {
        using var shell = Create(stayInTray: true);

        shell.Quit();
        shell.Quit();
        shell.ActivateMain();
        shell.ToggleCompact();

        Assert.Equal(1, _windows.ExitCount);
        Assert.Equal(["Exit"], _windows.Calls);
        Assert.False(shell.IsTrayIconNeeded);
    }

    [Fact]
    public void StayInTrayChange_UpdatesIconNeed_AndNotifies()
    {
        using var shell = Create();
        var changed = new List<string?>();
        shell.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        _preferences.ChangeExternally(p => p.StayInTray = true);
        Assert.True(shell.IsTrayIconNeeded);

        _preferences.ChangeExternally(p => p.StayInTray = false);
        Assert.False(shell.IsTrayIconNeeded);
        Assert.Equal([nameof(ShellCoordinator.IsTrayIconNeeded), nameof(ShellCoordinator.IsTrayIconNeeded)], changed);
    }

    [Fact]
    public void StayInTray_ReadAtCloseTime()
    {
        using var shell = Create();
        _preferences.ChangeExternally(p => p.StayInTray = true);

        Assert.False(shell.CloseWindow(ShellWindow.Main));
        Assert.Equal(0, _windows.ExitCount);
    }

    [Fact]
    public void Demo_NeverNeedsIcon_ExitsOnLastClose()
    {
        using var shell = Create(stayInTray: true, demo: true);
        Assert.False(shell.IsTrayIconNeeded);

        shell.ToggleCompact();
        shell.CloseWindow(ShellWindow.Compact);
        Assert.False(shell.IsTrayIconNeeded);

        Assert.True(shell.CloseWindow(ShellWindow.Main));
        Assert.Equal(1, _windows.ExitCount);
    }

    [Fact]
    public void Dispose_StopsFollowingPreferences()
    {
        var shell = Create();
        shell.Dispose();

        _preferences.ChangeExternally(p => p.StayInTray = true);

        Assert.False(shell.IsTrayIconNeeded);
        shell.Quit();
        Assert.Equal(0, _windows.ExitCount);
    }
}
