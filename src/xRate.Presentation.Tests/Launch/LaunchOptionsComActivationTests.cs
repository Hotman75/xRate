using xRate.Presentation.Launch;

namespace xRate.Presentation.Tests.Launch;

/// <summary>Command lines added by COM activations (phase 6): ignored by <see cref="LaunchOptionsParser"/>.</summary>
public class LaunchOptionsComActivationTests
{
    [Theory]
    [InlineData("----AppNotificationActivated:")]
    [InlineData("-Embedding")]
    [InlineData("-RegisterProcessAsComServer")]
    [InlineData("-RegisterBackgroundTaskServer")]
    public void ComArgument_Alone_IsDefault(string arg) =>
        Assert.Equal(LaunchOptions.Default, LaunchOptionsParser.Parse([arg], null));

    [Fact]
    public void NotificationActivation_WithEmbedding_IsDefault() =>
        Assert.Equal(LaunchOptions.Default, LaunchOptionsParser.Parse(["----AppNotificationActivated:", "-Embedding"], null));

    [Fact]
    public void NotificationActivation_KeepsDemoVariable()
    {
        var options = LaunchOptionsParser.Parse(["----AppNotificationActivated:", "-Embedding"], "1");

        Assert.True(options.Demo);
    }
}
