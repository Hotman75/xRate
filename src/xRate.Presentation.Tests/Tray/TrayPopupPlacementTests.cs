using xRate.Presentation.Abstractions;
using xRate.Presentation.Tray;

namespace xRate.Presentation.Tests.Tray;

/// <summary>Phase 7b §2.4 : position de la fenêtre Quick convert pour les 4 bords de la barre des tâches.</summary>
public class TrayPopupPlacementTests
{
    private static readonly ScreenRect Monitor = new(0, 0, 1920, 1080);
    private const int W = 300;
    private const int H = 200;
    private const int M = TrayPopupPlacement.DefaultMargin;

    [Fact]
    public void Bottom_AboveTheTaskbar_CenteredOnTheIcon()
    {
        var work = new ScreenRect(0, 0, 1920, 1032);

        ScreenPoint at = TrayPopupPlacement.Place(new ScreenPoint(1000, 1056), W, H, Monitor, work);

        Assert.Equal(TrayEdge.Bottom, TrayPopupPlacement.EdgeOf(Monitor, work, new ScreenPoint(1000, 1056)));
        Assert.Equal(new ScreenPoint(1000 - (W / 2), 1032 - H - M), at);
    }

    [Fact]
    public void Bottom_IconInTheCorner_StaysInsideTheWorkArea()
    {
        var work = new ScreenRect(0, 0, 1920, 1032);

        ScreenPoint at = TrayPopupPlacement.Place(new ScreenPoint(1900, 1056), W, H, Monitor, work);

        Assert.Equal(1920 - W - M, at.X);
    }

    [Fact]
    public void Top_BelowTheTaskbar()
    {
        var work = new ScreenRect(0, 48, 1920, 1032);

        ScreenPoint at = TrayPopupPlacement.Place(new ScreenPoint(1800, 24), W, H, Monitor, work);

        Assert.Equal(TrayEdge.Top, TrayPopupPlacement.EdgeOf(Monitor, work, new ScreenPoint(1800, 24)));
        Assert.Equal(new ScreenPoint(1920 - W - M, 48 + M), at);
    }

    [Fact]
    public void Left_RightOfTheTaskbar_CenteredVertically()
    {
        var work = new ScreenRect(62, 0, 1858, 1080);

        ScreenPoint at = TrayPopupPlacement.Place(new ScreenPoint(31, 600), W, H, Monitor, work);

        Assert.Equal(TrayEdge.Left, TrayPopupPlacement.EdgeOf(Monitor, work, new ScreenPoint(31, 600)));
        Assert.Equal(new ScreenPoint(62 + M, 600 - (H / 2)), at);
    }

    [Fact]
    public void Right_LeftOfTheTaskbar_ClampedAtTheBottom()
    {
        var work = new ScreenRect(0, 0, 1858, 1080);

        ScreenPoint at = TrayPopupPlacement.Place(new ScreenPoint(1890, 1060), W, H, Monitor, work);

        Assert.Equal(TrayEdge.Right, TrayPopupPlacement.EdgeOf(Monitor, work, new ScreenPoint(1890, 1060)));
        Assert.Equal(new ScreenPoint(1858 - W - M, 1080 - H - M), at);
    }

    [Theory]
    [InlineData(1000, 1075, TrayEdge.Bottom)]
    [InlineData(1000, 3, TrayEdge.Top)]
    [InlineData(2, 500, TrayEdge.Left)]
    [InlineData(1917, 500, TrayEdge.Right)]
    public void AutoHiddenTaskbar_ClosestEdgeToTheIcon(int x, int y, TrayEdge expected) =>
        Assert.Equal(expected, TrayPopupPlacement.EdgeOf(Monitor, Monitor, new ScreenPoint(x, y)));

    [Fact]
    public void SecondMonitor_WithNegativeCoordinates()
    {
        var monitor = new ScreenRect(-1280, 0, 1280, 1024);
        var work = new ScreenRect(-1280, 0, 1280, 984);

        ScreenPoint at = TrayPopupPlacement.Place(new ScreenPoint(-20, 1004), W, H, monitor, work);

        Assert.Equal(new ScreenPoint(-W - M, 984 - H - M), at);
    }

    [Fact]
    public void WindowLargerThanTheArea_SticksToItsStart()
    {
        var work = new ScreenRect(0, 0, 250, 1032);

        ScreenPoint at = TrayPopupPlacement.Place(new ScreenPoint(100, 1056), W, H, new ScreenRect(0, 0, 250, 1080), work);

        Assert.Equal(0, at.X);
    }
}
