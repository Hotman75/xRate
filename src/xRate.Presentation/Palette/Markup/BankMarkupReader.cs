using xRate.Core.Currencies;
using xRate.Core.Parsing;

namespace xRate.Presentation.Palette.Markup;

/// <summary>
/// Reads "&lt;amount&gt; &lt;currency&gt; = &lt;amount&gt; &lt;currency&gt;" ("112 eur = 120 usd", "112€ = 120$",
/// "112 eur = 120 usd on 2024-03-01"): what was paid, then what was received. Pure, no I/O.
/// </summary>
/// <remarks>
/// <para>Only "=" (or "＝") separates the two sides, exactly once; "to" and the other connectors keep their meaning.
/// Each side is read by <see cref="QueryParser"/>: a single term with an amount written as digits, a currency named,
/// no target, a positive amount. The two currencies differ. A date clause may end either side, not both.</para>
/// <para>The conversion parser reads "=" as a connector and drops an amount after it ("112 eur = 120 usd" converted
/// 112 EUR to USD, the 120 ignored): <see cref="Apply"/> replaces that reading. Every query without an amount on both
/// sides ("100 usd = eur", "100 usd to eur") keeps its meaning.</para>
/// </remarks>
public static class BankMarkupReader
{
    private static readonly char[] Separators = ['=', '＝'];

    /// <summary>
    /// Intent of the bank markup query of <paramref name="text"/> (<see cref="BankMarkupQuery.ToIntent"/>) when it
    /// reads as one; <paramref name="intent"/> otherwise.
    /// </summary>
    public static PaletteIntent Apply(PaletteIntent intent, string? text, PaletteContext context, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(intent);
        ArgumentNullException.ThrowIfNull(context);
        return TryRead(text, context, today) is { } query ? query.ToIntent() : intent;
    }

    /// <summary>Bank markup query of <paramref name="text"/>; null when it does not read as one.</summary>
    public static BankMarkupQuery? TryRead(string? text, PaletteContext context, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (string.IsNullOrWhiteSpace(text)) return null;

        int separator = text.IndexOfAny(Separators);
        if (separator < 0 || text.IndexOfAny(Separators, separator + 1) >= 0) return null;

        if (ReadSide(text[..separator], context, today) is not { } paid) return null;
        if (ReadSide(text[(separator + 1)..], context, today) is not { } received) return null;
        if (paid.Currency == received.Currency) return null;
        if (paid.AsOf is not null && received.AsOf is not null) return null;

        return new BankMarkupQuery(paid.Amount, paid.Currency, received.Amount, received.Currency, paid.AsOf ?? received.AsOf, text.Trim());
    }

    /// <summary>One side: a single positive term with digits and a currency, no target; null otherwise.</summary>
    private static Side? ReadSide(string side, PaletteContext context, DateOnly today)
    {
        if (!side.Any(char.IsDigit)) return null; // "100 usd = eur" is a conversion, not a received amount

        QueryParseResult parsed = QueryParser.Parse(side, context.Culture, today);
        if (!parsed.IsSuccess || parsed.Query is not { } query) return null;
        if (query.Target is not null || query.ExtraTargets.Count > 0) return null;
        if (query.Terms is not [{ Currency: { IsEmpty: false } currency } term]) return null;
        if (!double.IsFinite(term.Amount) || term.Amount <= 0) return null;

        return new Side(term.Amount, currency, query.AsOf);
    }

    private sealed record Side(double Amount, CurrencyCode Currency, DateOnly? AsOf);
}
