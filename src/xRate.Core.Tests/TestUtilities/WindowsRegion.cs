using System.Globalization;

namespace xRate.Core.Tests.TestUtilities;

/// <summary>Windows region as taken by <c>PreferencesService</c> without an injected region (US fallback).</summary>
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
