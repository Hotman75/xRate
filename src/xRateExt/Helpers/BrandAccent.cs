using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace xRateExt.Helpers;

/// <summary>
/// Brand blue of xRate (#0067C0, "Fluent signature" direction) as the accent color of every page. The SDK takes a
/// single color (no light / dark pair), so the light theme value is used; #4CA8FF is the dark theme value for when
/// a pair becomes available.
/// </summary>
internal static class BrandAccent
{
    public static OptionalColor Color => ColorHelpers.FromRgb(0x00, 0x67, 0xC0);
}
