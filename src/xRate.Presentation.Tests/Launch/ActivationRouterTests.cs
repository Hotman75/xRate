using xRate.Presentation.Launch;

namespace xRate.Presentation.Tests.Launch;

public class ActivationRouterTests
{
    private static readonly ActivationRequest Pair = new("EUR", "USD");

    private static ActivationRequest Command(ActivationCommand command) => ActivationRequest.None with { Command = command };

    [Theory]
    [InlineData(false, ActivationRoute.OpenPair)]
    [InlineData(true, ActivationRoute.OpenPair)]
    public void Pair_OpensIt(bool isInitial, ActivationRoute expected)
    {
        Assert.Equal(expected, ActivationRouter.Route(Pair, isInitial, isDemo: false));
    }

    [Fact]
    public void NoPair_AtLaunch_Nothing_Otherwise_MainWindow()
    {
        Assert.Equal(ActivationRoute.None, ActivationRouter.Route(ActivationRequest.None, isInitial: true, isDemo: false));
        Assert.Equal(ActivationRoute.OpenPair, ActivationRouter.Route(ActivationRequest.None, isInitial: false, isDemo: false));
        Assert.Equal(ActivationRoute.None, ActivationRouter.Route(null, isInitial: true, isDemo: false));
        Assert.Equal(ActivationRoute.OpenPair, ActivationRouter.Route(null, isInitial: false, isDemo: false));
    }

    [Theory]
    [InlineData(ActivationCommand.CompactWindow, false, ActivationRoute.CompactWindow)]
    [InlineData(ActivationCommand.CompactWindow, true, ActivationRoute.None)]   // already the start window
    [InlineData(ActivationCommand.QuickConvert, false, ActivationRoute.QuickConvert)]
    [InlineData(ActivationCommand.QuickConvert, true, ActivationRoute.QuickConvert)]
    [InlineData(ActivationCommand.ConvertClipboard, false, ActivationRoute.ConvertClipboard)]
    [InlineData(ActivationCommand.ConvertClipboard, true, ActivationRoute.ConvertClipboard)]
    public void Command_Routes(ActivationCommand command, bool isInitial, ActivationRoute expected)
    {
        Assert.Equal(expected, ActivationRouter.Route(Command(command), isInitial, isDemo: false));
    }

    [Theory]
    [InlineData(ActivationCommand.CompactWindow)]
    [InlineData(ActivationCommand.QuickConvert)]
    [InlineData(ActivationCommand.ConvertClipboard)]
    public void Demo_IgnoresCommands(ActivationCommand command)
    {
        Assert.Equal(ActivationRoute.None, ActivationRouter.Route(Command(command), isInitial: true, isDemo: true));
        Assert.Equal(ActivationRoute.OpenPair, ActivationRouter.Route(Command(command), isInitial: false, isDemo: true));
        Assert.Equal(ActivationCommand.None, ActivationRouter.StartCommandOf(Command(command), isDemo: true));
    }

    [Fact]
    public void Demo_PairStillOpened()
    {
        Assert.Equal(ActivationRoute.OpenPair, ActivationRouter.Route(Pair, isInitial: false, isDemo: true));
    }

    [Theory]
    [InlineData(ActivationCommand.None, ActivationCommand.None)]
    [InlineData(ActivationCommand.CompactWindow, ActivationCommand.CompactWindow)]
    [InlineData(ActivationCommand.QuickConvert, ActivationCommand.None)]
    [InlineData(ActivationCommand.ConvertClipboard, ActivationCommand.None)]
    public void StartCommand_OnlyCompactChangesTheStartWindow(ActivationCommand command, ActivationCommand expected)
    {
        Assert.Equal(expected, ActivationRouter.StartCommandOf(Command(command), isDemo: false));
    }

    [Fact]
    public void StartCommand_NullRequest_None()
    {
        Assert.Equal(ActivationCommand.None, ActivationRouter.StartCommandOf(null, isDemo: false));
    }
}
