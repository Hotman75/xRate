using xRate.Presentation.Launch;

namespace xRate.Presentation.Tests.Launch;

public class ProcessModeParserTests
{
    [Theory]
    [InlineData("-RegisterProcessAsComServer", ProcessMode.WidgetProvider)]
    [InlineData("-registerprocessascomserver", ProcessMode.WidgetProvider)]
    [InlineData("  -RegisterProcessAsComServer ", ProcessMode.WidgetProvider)]
    [InlineData("-RegisterBackgroundTaskServer", ProcessMode.BackgroundTask)]
    [InlineData("-REGISTERBACKGROUNDTASKSERVER", ProcessMode.BackgroundTask)]
    [InlineData("----AppNotificationActivated:", ProcessMode.Gui)]
    [InlineData("-Embedding", ProcessMode.Gui)]
    [InlineData("--demo", ProcessMode.Gui)]
    [InlineData("xrate://pair?base=EUR&quote=USD", ProcessMode.Gui)]
    [InlineData("-RegisterProcessAsComServerX", ProcessMode.Gui)]
    [InlineData("", ProcessMode.Gui)]
    public void Parse_SingleArgument(string arg, ProcessMode expected) =>
        Assert.Equal(expected, ProcessModeParser.Parse([arg]));

    [Fact]
    public void Parse_NullOrEmpty_IsGui()
    {
        Assert.Equal(ProcessMode.Gui, ProcessModeParser.Parse(null));
        Assert.Equal(ProcessMode.Gui, ProcessModeParser.Parse([]));
    }

    [Fact]
    public void Parse_ComArgumentAfterOthers_IsFound() =>
        Assert.Equal(ProcessMode.BackgroundTask, ProcessModeParser.Parse(["-Embedding", "-RegisterBackgroundTaskServer"]));

    [Fact]
    public void Parse_NotificationActivation_IsGui() =>
        Assert.Equal(ProcessMode.Gui, ProcessModeParser.Parse(["----AppNotificationActivated:", "-Embedding"]));
}
