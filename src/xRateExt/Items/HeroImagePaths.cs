using Microsoft.CommandPalette.Extensions.Toolkit;

namespace xRateExt.Items;

/// <summary>Light and dark variants of a pair's hero image, as absolute file paths (<see cref="HeroImageStore"/>).</summary>
internal sealed record HeroImagePaths(string Light, string Dark)
{
    /// <summary>Icon for <c>Details.HeroImage</c>: the palette picks the variant of the current theme.</summary>
    public IconInfo ToIconInfo() => new(new IconData(Light), new IconData(Dark));
}
