using System.Diagnostics.CodeAnalysis;
using xRate.Core.Currencies;

namespace xRate.Presentation.Palette.Dock;

/// <summary>
/// Stable command ids of a pinned pair ("com.hotman.xrate.pair.EUR-USD"): the Command Palette stores the id of a pinned
/// item and asks the extension for it again (GetCommandItem), so the format never changes.
/// </summary>
public static class DockPairIds
{
    public const string Prefix = "com.hotman.xrate.pair.";

    /// <summary>Id of the pair <paramref name="from"/>/<paramref name="to"/>.</summary>
    public static string Of(CurrencyCode from, CurrencyCode to) => $"{Prefix}{from.Value}-{to.Value}";

    /// <summary>Pair of an id of <see cref="Of"/>; false for any other id.</summary>
    public static bool TryParse([NotNullWhen(true)] string? id, out CurrencyCode from, out CurrencyCode to)
    {
        from = default;
        to = default;
        if (id is null || !id.StartsWith(Prefix, StringComparison.Ordinal)) return false;

        string pair = id[Prefix.Length..];
        int dash = pair.IndexOf('-', StringComparison.Ordinal);
        if (dash <= 0 || dash == pair.Length - 1) return false;
        if (!CurrencyCode.TryParse(pair[..dash], out from) || !CurrencyCode.TryParse(pair[(dash + 1)..], out to)) return false;
        return from != to;
    }
}
