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

    /// <summary>Expanded at its minimum height (R2, step 1).</summary>
    Minimum,

    /// <summary>Expanded but reduced to its header for lack of room (R2, step 2).</summary>
    HeaderOnly,
}
