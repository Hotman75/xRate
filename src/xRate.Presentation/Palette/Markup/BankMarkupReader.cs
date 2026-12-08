using System.Buffers;
using xRate.Core.Currencies;
using xRate.Core.Parsing;

namespace xRate.Presentation.Palette.Markup;

/// <summary>
/// Reads "&lt;amount&gt; &lt;currency&gt; = &lt;amount&gt; &lt;currency&gt;" ("112 eur = 120 usd", "112€ = 120$",
/// "112 eur = 120 usd on 2024-03-01"): what was paid, then what was received. Pure, no I/O.
/// </summary>
/// <remarks>
/// <para>Only "=" (or "＝") separates the two sides, exactly once; "to" and the other connectors keep their meaning.
/// Each side is read by <see cref="QueryParser"/> once its date clause is removed (<see cref="QueryDateParser"/>):
/// a single term with an amount written as digits (never the implicit 1, never an expression), a currency named,
/// no target, a positive amount. The two currencies differ. A date clause may end either side, not both.</para>
/// <para>The conversion parser reads "=" as a connector and drops an amount after it ("112 eur = 120 usd" converted
/// 112 EUR to USD, the 120 ignored): <see cref="Apply"/> replaces that reading. Every query without an amount on both
/// sides ("100 usd = eur", "100 usd to eur") keeps its meaning.</para>
/// </remarks>
public static class BankMarkupReader
{
    private static readonly char[] Separators = ['=', '＝'];

    /// <summary>Operators of the query lexer (ASCII, full-width and typographic forms), minus signs included.</summary>
    private static readonly SearchValues<char> Operators = SearchValues.Create(
        ['+', '＋', '-', '−', '－', '*', '×', '＊', '/', '÷', '／', '^', '＾', '%', '％', '(', '（', ')', '）']);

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

    /// <summary>
    /// One side: a single positive term with an amount written as digits and a currency, no target, no expression;
    /// null otherwise. Its own date clause is removed first, so the digits of a date never count as an amount.
    /// </summary>
    private static Side? ReadSide(string side, PaletteContext context, DateOnly today)
    {
        QueryDateResult dated = QueryDateParser.Extract(side, context.Culture, today);
        if (!dated.IsSuccess) return null;
        if (!HasExplicitAmount(dated.Text)) return null; // "100 usd = eur", "100 usd = eur +5%": a conversion

        QueryParseResult parsed = QueryParser.Parse(dated.Text, context.Culture, today);
        if (!parsed.IsSuccess || parsed.Query is not { } query) return null;
        if (query.Target is not null || query.ExtraTargets.Count > 0) return null;
        if (query.Terms is not [{ Currency: { IsEmpty: false } currency } term]) return null;
        if (!double.IsFinite(term.Amount) || term.Amount <= 0) return null;

        return new Side(term.Amount, currency, dated.AsOf);
    }

    /// <summary>
    /// True when <paramref name="side"/> (date clause removed) writes its amount: digits and no operator. Rules out
    /// the implicit 1 of <see cref="QueryParser"/> ("eur +5%" reads 1.05 EUR) and every arithmetic expression.
    /// </summary>
    private static bool HasExplicitAmount(string side) =>
        side.Any(char.IsDigit) && side.AsSpan().IndexOfAny(Operators) < 0;

    private sealed record Side(double Amount, CurrencyCode Currency, DateOnly? AsOf);
}
