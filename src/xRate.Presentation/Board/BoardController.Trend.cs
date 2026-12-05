using xRate.Core.Settings;

namespace xRate.Presentation.Board;

/// <summary>
/// Trend period of the favorites (Settings, <see cref="AppPreferences.TrendPeriod"/>): sparkline and change percentage.
/// A change reloads the curves for the new period; until they arrive, the rows keep the previous curves with their
/// own period (a percentage is never labelled with a period its series does not cover).
/// </summary>
public sealed partial class BoardController
{
    // Requested period (preferences); the loaded curves carry theirs in _sparklinePeriod.
    private TrendPeriod _trendPeriod;

    /// <summary>Rereads the trend period; true if it changed. UI thread.</summary>
    private bool RefreshTrendPeriod()
    {
        var next = _preferences.Current.TrendPeriod.OrDefault();
        if (next == _trendPeriod) return false;
        _trendPeriod = next;
        return true;
    }
}
