using xRate.Core.Hosting;
using xRate.Core.Settings;

namespace xRate.Presentation.Launch;

/// <summary>Launch options (command line or XRATE_DEMO variable).</summary>
/// <param name="Demo">Demo mode: frozen data, no writes to the real files.</param>
/// <param name="Language">Forced interface language (e.g. "fr"), or null.</param>
/// <param name="Theme">Forced theme, or null.</param>
/// <param name="Width">Forced window width (logical pixels), or null.</param>
/// <param name="Height">Forced window height (logical pixels), or null.</param>
/// <param name="Screen">Startup screen (demo).</param>
public sealed record LaunchOptions(bool Demo, string? Language, AppTheme? Theme, int? Width, int? Height, DemoScreen Screen)
{
    /// <summary>Lancement normal.</summary>
    public static LaunchOptions Default { get; } = new(false, null, null, null, null, DemoScreen.Main);

    /// <summary>
    /// Demo profile of <c>--source</c>, <c>--amount</c>, <c>--favorites</c>, <c>--selected</c>, <c>--range</c>
    /// and <c>--samples</c> (values already validated). Null outside the demo and when none of these
    /// options is given (the demo then keeps its fixed seed).
    /// </summary>
    public DemoProfile? Profile { get; init; }
}
