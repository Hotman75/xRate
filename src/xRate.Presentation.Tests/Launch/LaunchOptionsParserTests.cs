using xRate.Core.Settings;
using xRate.Presentation.Launch;

namespace xRate.Presentation.Tests.Launch;

public class LaunchOptionsParserTests
{
    [Fact]
    public void NoArgumentNoVariable_IsDefault()
    {
        Assert.Equal(LaunchOptions.Default, LaunchOptionsParser.Parse([], null));
        Assert.Equal(LaunchOptions.Default, LaunchOptionsParser.Parse(null, ""));
    }

    [Fact]
    public void AllOptions_AreParsed()
    {
        var options = LaunchOptionsParser.Parse(
            ["--demo", "--lang=pt-BR", "--theme=dark", "--size=440x744", "--screen=compact"], null);

        Assert.Equal(new LaunchOptions(true, "pt-BR", AppTheme.Dark, 440, 744, DemoScreen.Compact), options);
    }

    [Theory]
    [InlineData("--THEME=Light", AppTheme.Light)]
    [InlineData("-theme=system", AppTheme.System)]
    [InlineData("--theme=dark", AppTheme.Dark)]
    public void Theme_IsCaseInsensitive(string arg, AppTheme expected)
    {
        Assert.Equal(expected, LaunchOptionsParser.Parse([arg], null).Theme);
    }

    [Theory]
    [InlineData("--screen=main", DemoScreen.Main)]
    [InlineData("--screen=Compact", DemoScreen.Compact)]
    [InlineData("--screen=WELCOME", DemoScreen.Welcome)]
    public void Screen_IsParsed(string arg, DemoScreen expected)
    {
        Assert.Equal(expected, LaunchOptionsParser.Parse(["--demo", arg], null).Screen);
    }

    [Theory]
    [InlineData("--size=300X140", 300, 140)]
    [InlineData("--size=1920x1080", 1920, 1080)]
    public void Size_IsParsed(string arg, int width, int height)
    {
        var options = LaunchOptionsParser.Parse([arg], null);

        Assert.Equal(width, options.Width);
        Assert.Equal(height, options.Height);
    }

    [Theory]
    [InlineData("--size=440")]
    [InlineData("--size=x744")]
    [InlineData("--size=440x")]
    [InlineData("--size=-440x744")]
    [InlineData("--size=10x10")]
    [InlineData("--size=440x99999")]
    [InlineData("--size=abcxdef")]
    [InlineData("--theme=blue")]
    [InlineData("--screen=settings")]
    [InlineData("--lang=")]
    [InlineData("--lang=f")]
    [InlineData("--lang=fr_FR")]
    [InlineData("--lang=../../x")]
    [InlineData("--unknown=1")]
    [InlineData("--demo=yes")]
    [InlineData("demo")]
    [InlineData("C:\\path\\to\\file.txt")]
    public void InvalidOrUnknownArguments_AreIgnored(string arg)
    {
        Assert.Equal(LaunchOptions.Default, LaunchOptionsParser.Parse([arg], null));
    }

    [Theory]
    [InlineData("fr")]
    [InlineData("zh-Hans")]
    [InlineData("pt-BR")]
    [InlineData("ja")]
    public void Language_ValidTags_AreKept(string tag)
    {
        Assert.Equal(tag, LaunchOptionsParser.Parse(["--lang=" + tag], null).Language);
    }

    [Theory]
    [InlineData("xrate://convert?demo")]
    [InlineData("XRATE:demo")]
    [InlineData("----ms-protocol:xrate://convert?demo")]
    [InlineData("----MS-PROTOCOL:anything")]
    public void ProtocolActivation_IgnoresWholeCommandLine(string uri)
    {
        var options = LaunchOptionsParser.Parse([uri, "--demo", "--screen=welcome"], null);

        Assert.Equal(LaunchOptions.Default, options);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("true")]
    [InlineData(" TRUE ")]
    public void Variable_True_EnablesDemo(string value)
    {
        Assert.Equal(LaunchOptions.Default with { Demo = true }, LaunchOptionsParser.Parse([], value));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("false")]
    [InlineData("   ")]
    public void Variable_FalseOrBlank_HasNoEffect(string value)
    {
        Assert.Equal(LaunchOptions.Default, LaunchOptionsParser.Parse([], value));
    }

    [Fact]
    public void Variable_WithOptions_EnablesDemoAndProvidesOptions()
    {
        var options = LaunchOptionsParser.Parse([], "--lang=ja  --theme=light --size=440x744 --screen=welcome");

        Assert.Equal(new LaunchOptions(true, "ja", AppTheme.Light, 440, 744, DemoScreen.Welcome), options);
    }

    [Fact]
    public void CommandLine_OverridesVariable()
    {
        var options = LaunchOptionsParser.Parse(["--lang=fr", "--screen=compact"], "--lang=ja --screen=welcome");

        Assert.True(options.Demo);
        Assert.Equal("fr", options.Language);
        Assert.Equal(DemoScreen.Compact, options.Screen);
    }

    [Fact]
    public void ProtocolActivation_StillHonorsLocalVariable()
    {
        var options = LaunchOptionsParser.Parse(["xrate://open"], "1");

        Assert.True(options.Demo);
    }

    [Fact]
    public void OptionsWithoutDemo_AreParsedButDemoStaysOff()
    {
        var options = LaunchOptionsParser.Parse(["--lang=de", "--screen=welcome"], null);

        Assert.False(options.Demo);
        Assert.Equal("de", options.Language);
    }
}
