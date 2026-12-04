namespace xRate.App.Windowing;

/// <summary>
/// Window able to grow for a modal dialog taller than its fitted height (main window, see
/// <see cref="ContentHeightFitter.HoldMinimumClientHeight"/>). UI thread only.
/// </summary>
public interface IModalHeightHost
{
    /// <summary>Keeps the client area at least <paramref name="clientHeight"/> logical pixels tall (work area permitting).</summary>
    void HoldMinimumClientHeight(double clientHeight);

    /// <summary>Ends <see cref="HoldMinimumClientHeight"/>: the window gets its normal height back.</summary>
    void ReleaseMinimumClientHeight();
}
