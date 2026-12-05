using xRate.Presentation.Palette.Details;

namespace xRate.Presentation.Tests.Palette.Details;

public sealed class MarkdownTextTests
{
    [Theory]
    [InlineData("1,083.40", "1,083.40")]
    [InlineData("a*b_c", @"a\*b\_c")]
    [InlineData("[x](y)", @"\[x\](y)")]
    [InlineData(@"<b>|#~`\", @"\<b\>\|\#\~\`\\")]
    [InlineData("- 5", @"\- 5")]
    [InlineData("+5", @"\+5")]
    [InlineData("1 - 2", "1 - 2")]
    [InlineData("a\r\nb", "a  b")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void Escape(string? text, string expected) => Assert.Equal(expected, MarkdownText.Escape(text));
}
