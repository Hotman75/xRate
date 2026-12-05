using System.Text.Json;
using xRate.Core.Currencies;

namespace xRate.Core.Widgets;

/// <summary>
/// Reads an Action.Execute received from a widget card (<see cref="WidgetVerbs"/>).
/// <list type="bullet">
/// <item><c>refresh</c> → <see cref="WidgetActionKind.Refresh"/> (data ignored).</item>
/// <item><c>open</c> → <see cref="WidgetActionKind.Open"/>: base = <c>base</c> of the data, otherwise the
/// current source; quote = <c>quote</c>, otherwise deduced from <c>pair</c> ("EURUSD"), otherwise none (card click).</item>
/// <item><c>swap</c> / <c>next</c> → <see cref="WidgetActionKind.Swap"/> / <see cref="WidgetActionKind.Next"/>, with the
/// target state of <c>state</c> (<see cref="WidgetViewState"/>) when readable, null otherwise.</item>
/// <item>Unknown verb, unreadable data or invalid code → <see cref="WidgetActionKind.None"/>.</item>
/// </list>
/// </summary>
public static class WidgetActionParser
{
    /// <param name="verb">Verb of the action.</param>
    /// <param name="dataJson">Data of the action (JSON object), may be null or empty.</param>
    /// <param name="sourceCode">Current source currency, used when the data has no base.</param>
    public static WidgetAction Parse(string? verb, string? dataJson, string sourceCode)
    {
        string trimmed = verb?.Trim() ?? string.Empty;
        if (string.Equals(trimmed, WidgetVerbs.Refresh, StringComparison.OrdinalIgnoreCase))
            return new WidgetAction(WidgetActionKind.Refresh, null, null);
        if (string.Equals(trimmed, WidgetVerbs.Swap, StringComparison.OrdinalIgnoreCase))
            return StateAction(WidgetActionKind.Swap, dataJson);
        if (string.Equals(trimmed, WidgetVerbs.Next, StringComparison.OrdinalIgnoreCase))
            return StateAction(WidgetActionKind.Next, dataJson);
        if (!string.Equals(trimmed, WidgetVerbs.Open, StringComparison.OrdinalIgnoreCase))
            return default;

        if (!TryReadData(dataJson, out var data)) return default;

        CurrencyCode @base;
        if (!string.IsNullOrWhiteSpace(data?.Base))
        {
            if (!CurrencyCode.TryParse(data.Base, out @base)) return default;
        }
        else if (!CurrencyCode.TryParse(sourceCode, out @base))
        {
            return default;
        }

        CurrencyCode? quote = null;
        if (!string.IsNullOrWhiteSpace(data?.Quote))
        {
            if (!CurrencyCode.TryParse(data.Quote, out var q)) return default;
            quote = q;
        }
        else if (!string.IsNullOrWhiteSpace(data?.Pair))
        {
            if (QuoteOfPair(data.Pair, @base) is not { } q) return default;
            quote = q;
        }

        if (quote is { } same && same == @base) quote = null;
        return new WidgetAction(WidgetActionKind.Open, @base.Value, quote?.Value);
    }

    /// <summary>
    /// Swap / next: the kind always (the button was pressed), with the target state of the data when readable;
    /// without it (missing, unreadable JSON or state) the provider applies the action to the stored state.
    /// </summary>
    private static WidgetAction StateAction(WidgetActionKind kind, string? dataJson)
    {
        WidgetViewState? target = TryReadData(dataJson, out var data)
            && WidgetViewState.TryParse(data?.State, out var state) ? state : null;
        return new WidgetAction(kind, null, null) { TargetState = target };
    }

    /// <summary>False for unreadable JSON; true with null data when there is none.</summary>
    private static bool TryReadData(string? json, out WidgetActionData? data)
    {
        data = null;
        if (string.IsNullOrWhiteSpace(json)) return true;

        try
        {
            data = JsonSerializer.Deserialize(json, WidgetActionJsonContext.Default.WidgetActionData);
            return true;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Quote of "EURUSD" for base EUR; null when the pair does not start with the base.</summary>
    private static CurrencyCode? QuoteOfPair(string pair, CurrencyCode @base)
    {
        string text = pair.Trim();
        if (!text.StartsWith(@base.Value, StringComparison.OrdinalIgnoreCase)) return null;
        return CurrencyCode.TryParse(text[@base.Value.Length..], out var quote) ? quote : null;
    }
}
