namespace xRate.Presentation.Windowing;

/// <summary>State of the history chart card chosen by the user, input of <see cref="ContentFitCalculator"/>.</summary>
public enum ChartFitState
{
    /// <summary>No chart card (setting off or no selected currency).</summary>
    Hidden,

    /// <summary>Card collapsed by the user: header only.</summary>
    Collapsed,

    /// <summary>Card expanded: header, ranges, plot, legend or Compare chips.</summary>
    Expanded,
}
