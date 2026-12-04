using System.Globalization;

namespace xRate.Core.Tests.TestUtilities;

/// <summary>Région Windows telle que la prend <c>PreferencesService</c> sans région injectée (repli US).</summary>
internal static class WindowsRegion
{
    public static RegionInfo Current()
    {
        try
        {
            return RegionInfo.CurrentRegion;
        }
        catch (ArgumentException)
        {
            return new RegionInfo("US");
        }
    }
}
