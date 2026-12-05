using xRate.Presentation.Launch;

namespace xRate.Presentation.Tests.Launch;

/// <summary>Jump List task commands: <c>xrate://compact|quick|clipboard</c>, as protocol or launch arguments.</summary>
public class ActivationParserCommandTests
{
    [Theory]
    [InlineData("xrate://compact", ActivationCommand.CompactWindow)]
    [InlineData("xrate://quick", ActivationCommand.QuickConvert)]
    [InlineData("xrate://clipboard", ActivationCommand.ConvertClipboard)]
    [InlineData("XRATE://QUICK", ActivationCommand.QuickConvert)]
    [InlineData("xrate://compact/", ActivationCommand.CompactWindow)]
    [InlineData("xrate:clipboard", ActivationCommand.ConvertClipboard)]
    [InlineData("xrate://quick?base=EUR&quote=USD", ActivationCommand.QuickConvert)]
    public void FromProtocol_Command(string uri, ActivationCommand command)
    {
        var request = ActivationParser.FromProtocol(new Uri(uri));

        Assert.Equal(command, request.Command);
        Assert.True(request.HasCommand);
        Assert.False(request.HasPair);
        Assert.False(request.CreateAlert);
    }

    [Theory]
    [InlineData("xrate://pair?base=EUR&quote=USD")]
    [InlineData("xrate://alert?from=EUR&to=USD")]
    [InlineData("xrate://open")]
    [InlineData("xrate://compacts")]
    [InlineData("https://quick")]
    public void FromProtocol_OtherTargets_NoCommand(string uri)
    {
        Assert.Equal(ActivationCommand.None, ActivationParser.FromProtocol(new Uri(uri)).Command);
    }

    [Theory]
    [InlineData(ActivationCommand.CompactWindow, "xrate://compact")]
    [InlineData(ActivationCommand.QuickConvert, "xrate://quick")]
    [InlineData(ActivationCommand.ConvertClipboard, "xrate://clipboard")]
    public void ToProtocolUri_Command_RoundTrip(ActivationCommand command, string expected)
    {
        var uri = ActivationParser.ToProtocolUri(command);

        Assert.Equal(expected, uri.OriginalString);
        Assert.Equal(command, ActivationParser.FromProtocol(uri).Command);
        Assert.Equal(command, ActivationParser.FromLaunchArguments(uri.OriginalString).Command);
    }

    [Fact]
    public void ToProtocolUri_None_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ActivationParser.ToProtocolUri(ActivationCommand.None));
    }

    [Theory]
    [InlineData("xrate://quick", ActivationCommand.QuickConvert)]
    [InlineData("  xrate://compact  ", ActivationCommand.CompactWindow)]
    [InlineData("\"xrate://clipboard\"", ActivationCommand.ConvertClipboard)]
    [InlineData("\"C:\\Program Files\\WindowsApps\\xRate\\xRate.exe\" xrate://quick", ActivationCommand.QuickConvert)]
    [InlineData("xRate.exe --lang fr xrate://compact", ActivationCommand.CompactWindow)]
    [InlineData("xrate://open xrate://clipboard", ActivationCommand.ConvertClipboard)]
    public void FromLaunchArguments_Command(string arguments, ActivationCommand command)
    {
        var request = ActivationParser.FromLaunchArguments(arguments);

        Assert.Equal(command, request.Command);
        Assert.False(request.HasPair);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("--demo")]
    [InlineData("C:\\xRate\\xRate.exe")]
    [InlineData("xrate://pair?base=EUR&quote=USD")]
    [InlineData("xrate://alert?from=EUR&to=USD")]
    [InlineData("xrate://open")]
    [InlineData("quick")]
    [InlineData("https://quick")]
    public void FromLaunchArguments_NoCommand_IsNone(string? arguments)
    {
        Assert.Equal(ActivationRequest.None, ActivationParser.FromLaunchArguments(arguments));
    }

    [Fact]
    public void FromLaunchArguments_TooLong_IsNone()
    {
        string arguments = new string('a', 3000) + " xrate://quick";

        Assert.Equal(ActivationRequest.None, ActivationParser.FromLaunchArguments(arguments));
    }

    [Fact]
    public void CommandUri_NeverEnablesTheDemo()
    {
        // The task argument is a URI: the launch options ignore the whole command line (no demo, no option).
        var options = LaunchOptionsParser.Parse(["xrate://quick", "--demo"], null);

        Assert.False(options.Demo);
    }
}
