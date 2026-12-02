using xRate.Core.Currencies;
using xRate.Core.History;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Series shown by the chart card: pair and preset range, or free range [<paramref name="From"/>, <paramref name="To"/>]
/// (phase 7b §2.6). For a free range, <paramref name="Range"/> is the preset whose date formats describe it best.
/// </summary>
internal sealed record ChartLoadKey(CurrencyCode Base, CurrencyCode Quote, HistoryRange Range, DateOnly? From, DateOnly? To)
{
    /// <summary>True for a free range.</summary>
    public bool IsCustom => From is not null && To is not null;
}
