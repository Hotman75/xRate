using System.Globalization;
using xRate.Core.Alerts;

namespace xRate.Presentation.Launch;

/// <summary>
/// <c>xrate://alert?from=EUR&amp;to=USD&amp;rate=1.08</c>: opens the alert creation editor for the pair, threshold
/// prefilled with <c>rate</c> (optional; the current rate otherwise). Strict: <c>from</c> and <c>to</c> must be two
/// different currency codes (checked against the catalog later, by <see cref="AlertLinkNavigator"/>); <c>rate</c>,
/// when present, must be a plain invariant decimal ("1.08": no sign, grouping, exponent or local separator), finite
/// and positive, or the whole link is ignored. Keys are case-insensitive, the first occurrence wins, unknown keys
/// are ignored.
/// </summary>
public static partial class ActivationParser
{
    /// <summary>Protocol target that opens the alert editor (<c>xrate://alert?…</c>).</summary>
    public const string AlertTarget = "alert";

    /// <summary>Base currency key of <c>xrate://alert</c>.</summary>
    public const string FromKey = "from";

    /// <summary>Quote currency key of <c>xrate://alert</c>.</summary>
    public const string ToKey = "to";

    /// <summary>Threshold key of <c>xrate://alert</c> (optional).</summary>
    public const string RateKey = "rate";

    /// <summary>Alert request of the query of <c>xrate://alert</c>; <see cref="ActivationRequest.None"/> when invalid.</summary>
    private static ActivationRequest FromAlertQuery(IEnumerable<(string Key, string Value, string RawValue)> query)
    {
        string? from = null, to = null, rateText = null, rawRate = null;
        foreach (var (key, value, raw) in query)
        {
            if (string.Equals(key, FromKey, StringComparison.OrdinalIgnoreCase)) from ??= value;
            else if (string.Equals(key, ToKey, StringComparison.OrdinalIgnoreCase)) to ??= value;
            else if (string.Equals(key, RateKey, StringComparison.OrdinalIgnoreCase) && rateText is null)
            {
                rateText = value;
                rawRate = raw;
            }
        }

        var pair = Create(from, to);
        if (!pair.HasPair) return ActivationRequest.None;

        double? rate = null;
        if (rateText is not null)
        {
            // A raw '+' would be unescaped to a space and trimmed away ("rate=+1.08"): a sign, rejected like "%2B".
            if (rawRate!.Contains('+', StringComparison.Ordinal)) return ActivationRequest.None;
            if (ParseRate(rateText) is not { } parsed) return ActivationRequest.None;
            rate = parsed;
        }
        return pair with { CreateAlert = true, AlertRate = rate };
    }

    /// <summary>"1.08" (invariant, digits and one '.'); null when anything else, not finite or not positive.</summary>
    internal static double? ParseRate(string text)
    {
        if (string.IsNullOrEmpty(text)) return null;
        if (!double.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double value))
            return null;
        return AlertEvaluator.IsValidRate(value) ? value : null;
    }
}
