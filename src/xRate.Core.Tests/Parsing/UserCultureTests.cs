using System.Globalization;
using xRate.Core.Helpers;

namespace xRate.Core.Tests.Parsing;

public class UserCultureTests
{
    [Fact]
    public void Current_WithoutOverride_IsCurrentCulture()
    {
        Assert.Same(CultureInfo.CurrentCulture, UserCulture.Current);
    }

    [Fact]
    public void Override_IsScopedAndNested()
    {
        var fr = CultureInfo.GetCultureInfo("fr-FR");
        var de = CultureInfo.GetCultureInfo("de-DE");

        using (UserCulture.Override(fr))
        {
            Assert.Same(fr, UserCulture.Current);
            using (UserCulture.Override(de))
            {
                Assert.Same(de, UserCulture.Current);
            }
            Assert.Same(fr, UserCulture.Current);
        }

        Assert.Same(CultureInfo.CurrentCulture, UserCulture.Current);
    }

    [Fact]
    public async Task Override_DoesNotLeakToOtherFlows()
    {
        var ja = CultureInfo.GetCultureInfo("ja-JP");
        CultureInfo? seenElsewhere = null;

        using (UserCulture.Override(ja))
        {
            await Task.Run(() => { }, TestContext.Current.CancellationToken); // same flow: inherits
            Assert.Same(ja, UserCulture.Current);
        }

        await Task.Run(() => seenElsewhere = UserCulture.Current, TestContext.Current.CancellationToken);
        Assert.Same(CultureInfo.CurrentCulture, seenElsewhere);
    }
}
