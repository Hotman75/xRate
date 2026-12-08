using xRate.Presentation.Launch;
using xRate.Presentation.Text;

namespace xRate.Presentation.Tests.Launch;

public class JumpListEntriesTests
{
    [Fact]
    public void Build_ThreeTasksInOrder_WithEnglishLabels()
    {
        var entries = JumpListEntries.Build(EnglishAppTexts.Instance);

        Assert.Equal(
            [
                new JumpListEntry(ActivationCommand.CompactWindow, "xrate://compact", "Compact window"),
                new JumpListEntry(ActivationCommand.QuickConvert, "xrate://quick", "Quick convert"),
                new JumpListEntry(ActivationCommand.ConvertClipboard, "xrate://clipboard", "Convert clipboard"),
            ],
            entries);
    }

    [Fact]
    public void Build_ArgumentsReadBackAsTheirCommand()
    {
        foreach (var entry in JumpListEntries.Build(EnglishAppTexts.Instance))
        {
            Assert.Equal(entry.Command, ActivationParser.FromLaunchArguments(entry.Arguments).Command);
        }
    }

    [Fact]
    public void Build_NullTexts_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => JumpListEntries.Build(null!));
    }
}
