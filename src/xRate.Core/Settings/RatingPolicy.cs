namespace xRate.Core.Settings;

/// <summary>
/// Decides whether to show (only once) the rating request: at least
/// <see cref="MinConversions"/> successful conversions over at least <see cref="MinActiveDays"/>
/// distinct days, never if already asked, never in demo mode.
/// Modifies the supplied <see cref="RatingState"/> (to be saved by the caller).
/// </summary>
public sealed class RatingPolicy
{
    public const int MinConversions = 10;
    public const int MinActiveDays = 3;

    private readonly RatingState _state;

    public RatingPolicy(RatingState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        _state = state;
    }

    /// <summary>Counts a successful conversion made on <paramref name="today"/> (local day).</summary>
    public void RecordConversion(DateOnly today)
    {
        if (_state.ConversionCount < int.MaxValue) _state.ConversionCount++;

        // Only a day later than the last counted one is added: a clock set back does not count twice.
        if (_state.LastActiveDay is not { } last || today > last)
        {
            if (_state.ActiveDays < int.MaxValue) _state.ActiveDays++;
            _state.LastActiveDay = today;
        }
    }

    /// <summary>True when the rating prompt should be shown now.</summary>
    public bool ShouldPrompt(bool isDemoMode)
    {
        if (isDemoMode) return false;
        if (_state.PromptedUtc != null) return false;
        return _state.ConversionCount >= MinConversions && _state.ActiveDays >= MinActiveDays;
    }

    /// <summary>Records that the prompt was shown: it will never be shown again.</summary>
    public void MarkPrompted(DateTime utcNow)
    {
        _state.PromptedUtc = utcNow.Kind == DateTimeKind.Utc ? utcNow : utcNow.ToUniversalTime();
    }
}
