using xRate.Presentation.Abstractions;
using xRate.Presentation.Shell;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.Tray;

namespace xRate.Presentation.Tests.Tray;

public class TrayViewModelTests
{
    private readonly FakeShellWindows _windows = new() { IsMainVisible = true };
    private readonly StubPreferences _preferences = new();
    private readonly FakeTrayIcon _icon = new();
    private readonly FakeTrayMenuPresenter _menu = new();

    private (TrayViewModel Tray, ShellCoordinator Shell) Create(bool stayInTray = false, bool demo = false)
    {
        _preferences.Current.StayInTray = stayInTray;
        var shell = new ShellCoordinator(_windows, _preferences, new ImmediateDispatcher(), demo);
        return (new TrayViewModel(_icon, _menu, shell, EnglishAppTexts.Instance), shell);
    }

    [Fact]
    public void Menu_OpenCompactSeparatorQuit()
    {
        var (tray, shell) = Create();
        using (shell)
        using (tray)
        {
            Assert.Collection(
                tray.MenuItems,
                i => Assert.Equal(new TrayMenuItem(TrayViewModel.OpenId, "Open xRate"), i),
                i => Assert.Equal(new TrayMenuItem(TrayViewModel.CompactModeId, "Compact mode"), i),
                i => Assert.True(i.IsSeparator),
                i => Assert.Equal(new TrayMenuItem(TrayViewModel.QuitId, "Quit xRate"), i));
            Assert.Equal("xRate", _icon.ToolTip);
        }
    }

    [Fact]
    public void Visibility_FollowsIconNeed()
    {
        var (tray, shell) = Create();
        using (shell)
        using (tray)
        {
            Assert.False(_icon.IsVisible);

            _preferences.ChangeExternally(p => p.StayInTray = true);
            Assert.True(_icon.IsVisible);

            _preferences.ChangeExternally(p => p.StayInTray = false);
            Assert.False(_icon.IsVisible);

            shell.ToggleCompact();
            shell.CloseWindow(ShellWindow.Main);
            shell.ToggleCompact(); // plus aucune fenêtre visible
            Assert.True(_icon.IsVisible);
        }
    }

    [Fact]
    public void Demo_NeverShowsIcon()
    {
        var (tray, shell) = Create(stayInTray: true, demo: true);
        using (shell)
        using (tray)
        {
            Assert.False(_icon.IsVisible);
        }
    }

    [Fact]
    public void Click_ActivatesMain()
    {
        _windows.IsMainVisible = false;
        var (tray, shell) = Create(stayInTray: true);
        using (shell)
        using (tray)
        {
            _icon.Activate();

            Assert.True(_windows.IsMainVisible);
        }
    }

    [Fact]
    public void MenuRequested_ShowsItemsAtPoint()
    {
        var (tray, shell) = Create(stayInTray: true);
        using (shell)
        using (tray)
        {
            _icon.RequestMenu(new ScreenPoint(10, 20));

            Assert.Same(tray.MenuItems, _menu.LastItems);
            Assert.Equal(new ScreenPoint(10, 20), _menu.LastPoint);
        }
    }

    [Fact]
    public void Choice_RoutesToShell()
    {
        var (tray, shell) = Create(stayInTray: true);
        using (shell)
        using (tray)
        {
            Assert.True(tray.OnMenuItemChosen(TrayViewModel.CompactModeId));
            Assert.True(_windows.IsCompactVisible);
            Assert.False(_windows.IsMainVisible);

            Assert.True(tray.OnMenuItemChosen(TrayViewModel.OpenId));
            Assert.True(_windows.IsMainVisible);

            Assert.False(tray.OnMenuItemChosen(0));

            Assert.True(tray.OnMenuItemChosen(TrayViewModel.QuitId));
            Assert.Equal(1, _windows.ExitCount);
            Assert.False(_icon.IsVisible);
        }
    }

    [Fact]
    public void Dispose_RemovesIcon_StopsListening()
    {
        var (tray, shell) = Create(stayInTray: true);
        using (shell)
        {
            Assert.True(_icon.IsVisible);
            tray.Dispose();
            Assert.False(_icon.IsVisible);

            _icon.RequestMenu(new ScreenPoint(1, 1));
            Assert.Equal(0, _menu.ShowCount);
        }
    }
}
