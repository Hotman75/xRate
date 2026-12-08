using xRate.Core.Currencies;

namespace xRate.Presentation.Launch;

/// <summary>
/// Reads and writes the pair carried by an activation:
/// <list type="bullet">
/// <item>protocol: <c>xrate://pair?base=EUR&amp;quote=USD</c> (widget, links);</item>
/// <item>protocol: <c>xrate://alert?from=EUR&amp;to=USD&amp;rate=1.08</c> (alert editor; see ActivationParser.Alert.cs);</item>
/// <item>launch arguments only, never a protocol activation: <c>xrate://compact</c>, <c>xrate://quick</c>,
/// <c>xrate://clipboard</c> (Jump List tasks; see ActivationParser.Commands.cs);</item>
/// <item>notification arguments: <c>action=openPair</c>, <c>base</c>, <c>quote</c> (rate alert click).</item>
/// </list>
/// Tolerant: keys and values are case-insensitive, codes are normalized (upper case); anything unexpected
/// (other scheme, other target, missing or invalid code, same currency twice) gives <see cref="ActivationRequest.None"/>.
/// </summary>
public static partial class ActivationParser
{
    /// <summary>URI scheme of xRate.</summary>
    public const string Scheme = "xrate";

    /// <summary>Protocol target that opens a pair (<c>xrate://pair?…</c>).</summary>
    public const string PairTarget = "pair";

    /// <summary>Protocol target used by <see cref="ToProtocolUri"/> when there is no pair (just opens xRate).</summary>
    public const string OpenTarget = "open";

    /// <summary>Notification argument naming the action.</summary>
    public const string ActionKey = "action";

    /// <summary>Value of <see cref="ActionKey"/> that opens a pair.</summary>
    public const string OpenPairAction = "openPair";

    /// <summary>Base currency key (query string and notification arguments).</summary>
    public const string BaseKey = "base";

    /// <summary>Quote currency key (query string and notification arguments).</summary>
    public const string QuoteKey = "quote";

    /// <summary>Pair of <c>xrate://pair?base=EUR&amp;quote=USD</c>; <see cref="ActivationRequest.None"/> otherwise.</summary>
    public static ActivationRequest FromProtocol(Uri? uri)
    {
        if (ProtocolTargetOf(uri) is not { } target) return ActivationRequest.None;
        if (string.Equals(target, AlertTarget, StringComparison.OrdinalIgnoreCase)) return FromAlertQuery(RawQueryOf(uri!));
        // No command here (xrate://compact, quick, clipboard): any web page can launch a protocol URI, so commands
        // come only from the launch arguments of a Jump List task (FromLaunchArguments).
        if (!string.Equals(target, PairTarget, StringComparison.OrdinalIgnoreCase)) return ActivationRequest.None;

        string? @base = null, quote = null;
        foreach (var (key, value) in QueryOf(uri!))
        {
            if (string.Equals(key, BaseKey, StringComparison.OrdinalIgnoreCase)) @base ??= value;
            else if (string.Equals(key, QuoteKey, StringComparison.OrdinalIgnoreCase)) quote ??= value;
        }
        return Create(@base, quote);
    }

    /// <summary>
    /// Target of an xRate URI: "xrate://pair?…" puts it in the host, "xrate:pair?…" in the path. Null for a relative
    /// URI or another scheme.
    /// </summary>
    private static string? ProtocolTargetOf(Uri? uri)
    {
        if (uri is null || !uri.IsAbsoluteUri) return null;
        if (!string.Equals(uri.Scheme, Scheme, StringComparison.OrdinalIgnoreCase)) return null;
        return !string.IsNullOrEmpty(uri.Host) ? uri.Host : uri.AbsolutePath.Trim('/');
    }

    /// <summary>Unescaped key / value pairs of the query string, in order; parts without a key are skipped.</summary>
    private static IEnumerable<(string Key, string Value)> QueryOf(Uri uri) =>
        RawQueryOf(uri).Select(entry => (entry.Key, entry.Value));

    /// <summary>
    /// Same as <see cref="QueryOf"/>, with the value as written in the link (<paramref name="uri"/> query, not
    /// unescaped): lets a route reject what unescaping hides (a raw '+' read as a space).
    /// </summary>
    private static IEnumerable<(string Key, string Value, string RawValue)> RawQueryOf(Uri uri)
    {
        string query = uri.Query.TrimStart('?');
        foreach (var part in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            int equals = part.IndexOf('=');
            if (equals <= 0) continue;
            string raw = part[(equals + 1)..];
            yield return (Unescape(part[..equals]), Unescape(raw), raw);
        }
    }

    /// <summary>Pair of the arguments of a clicked alert notification; <see cref="ActivationRequest.None"/> otherwise.</summary>
    public static ActivationRequest FromNotification(IReadOnlyDictionary<string, string>? arguments)
    {
        if (arguments is null || arguments.Count == 0) return ActivationRequest.None;
        if (!string.Equals(Find(arguments, ActionKey)?.Trim(), OpenPairAction, StringComparison.OrdinalIgnoreCase))
            return ActivationRequest.None;
        return Create(Find(arguments, BaseKey), Find(arguments, QuoteKey));
    }

    /// <summary><c>xrate://pair?base=EUR&amp;quote=USD</c>, or <c>xrate://open</c> without a valid pair.</summary>
    public static Uri ToProtocolUri(ActivationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var normalized = Create(request.Base, request.Quote);
        if (!normalized.HasPair) return new Uri($"{Scheme}://{OpenTarget}");
        return new Uri($"{Scheme}://{PairTarget}?{BaseKey}={normalized.Base}&{QuoteKey}={normalized.Quote}");
    }

    /// <summary>
    /// Arguments to put in an alert notification so that its click opens <paramref name="request"/>
    /// (read back by <see cref="FromNotification"/>); only the action when there is no valid pair.
    /// </summary>
    public static IReadOnlyDictionary<string, string> ToNotificationArguments(ActivationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var normalized = Create(request.Base, request.Quote);
        var arguments = new Dictionary<string, string>(StringComparer.Ordinal) { [ActionKey] = OpenPairAction };
        if (normalized.HasPair)
        {
            arguments[BaseKey] = normalized.Base!;
            arguments[QuoteKey] = normalized.Quote!;
        }
        return arguments;
    }

    /// <summary>Normalized request; <see cref="ActivationRequest.None"/> when a code is invalid or both are the same.</summary>
    private static ActivationRequest Create(string? @base, string? quote)
    {
        if (!CurrencyCode.TryParse(@base, out var b) || !CurrencyCode.TryParse(quote, out var q) || b == q)
            return ActivationRequest.None;
        return new ActivationRequest(b.Value, q.Value);
    }

    private static string? Find(IReadOnlyDictionary<string, string> arguments, string key)
    {
        if (arguments.TryGetValue(key, out var exact)) return exact;
        foreach (var (k, v) in arguments)
        {
            if (string.Equals(k?.Trim(), key, StringComparison.OrdinalIgnoreCase)) return v;
        }
        return null;
    }

    private static string Unescape(string text)
    {
        try
        {
            return Uri.UnescapeDataString(text.Replace('+', ' ')).Trim();
        }
        catch (UriFormatException)
        {
            return string.Empty;
        }
    }
}
