namespace xRate.Presentation.Windowing;

/// <summary>How the chart card ends up in the window fitted by <see cref="ContentFitCalculator"/>.</summary>
public enum ChartFitMode
{
    /// <summary>No chart card.</summary>
    Hidden,

    /// <summary>Collapsed by the user (header only).</summary>
    Collapsed,

    /// <summary>Expanded at its preferred height.</summary>
    Preferred,

    /// <summary>Expanded at its minimum height (step 1; also the last resort, where the main view scrolls).</summary>
    Minimum,
}
