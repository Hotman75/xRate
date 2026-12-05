using System.Text;
using System.Text.RegularExpressions;
using xRate.Core.Parsing;

namespace xRate.Presentation.Palette;

/// <summary>
/// Clipboard text turned into a query of the "Convert clipboard" page, read by the shared parser like a typed
/// query: first non-empty line, trimmed, at most <see cref="MaxLength"/> characters. Pure.
/// </summary>
/// <remarks>
/// Copied text is noisy ("Total: $1,234.56 USD", "Price 49.99 EUR incl. VAT", non-breaking spaces of a web page):
/// <see cref="Normalize"/> cleans the line (spaces, leading label, trailing punctuation) and <see cref="Resolve"/> falls
/// back to the first amount with a currency found in it when the cleaned line is not understood.
/// </remarks>
public static partial class ClipboardQuery
{
    /// <summary>Longest query kept (a pasted document is not a query).</summary>
    public const int MaxLength = 200;

    /// <summary>"US$ 50", "C$12": regional dollar prefixes the parser does not read, mapped to their code.</summary>
    private static readonly Dictionary<string, string> DollarPrefixes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["US$"] = "USD",
        ["C$"] = "CAD",
        ["CA$"] = "CAD",
        ["A$"] = "AUD",
        ["AU$"] = "AUD",
        ["NZ$"] = "NZD",
        ["HK$"] = "HKD",
        ["S$"] = "SGD",
        ["R$"] = "BRL",
        ["MX$"] = "MXN",
        ["NT$"] = "TWD",
    };

    /// <summary>
    /// Query of <paramref name="clipboard"/>, cleaned (non-breaking and thin spaces, leading "Label:", trailing
    /// punctuation, regional dollar prefixes); null when it holds no text or only a long single block.
    /// </summary>
    public static string? Normalize(string? clipboard)
    {
        if (string.IsNullOrWhiteSpace(clipboard)) return null;

        foreach (string line in clipboard.Split('\n'))
        {
            string trimmed = line.Replace('\t', ' ').Trim();
            if (trimmed.Length == 0) continue;
            return trimmed.Length <= MaxLength ? Clean(trimmed) : null;
        }
        return null;
    }

    /// <summary>
    /// Query of <paramref name="clipboard"/> for the page. <paramref name="read"/> gives the conversion a candidate
    /// is read as, null when not understood. The cleaned line wins, unless it is read as a single amount that differs
    /// from the first amount with a currency found in it ("Price 49.99 EUR incl. VAT" → "49.99 EUR", not 4999); when
    /// the line is not understood, that amount is used; otherwise the cleaned line (the page shows its error).
    /// Null like <see cref="Normalize"/>.
    /// </summary>
    public static string? Resolve(string? clipboard, Func<string, ConversionQuery?> read)
    {
        ArgumentNullException.ThrowIfNull(read);
        string? line = Normalize(clipboard);
        if (line is null) return null;

        ConversionQuery? whole = read(line);
        (string Text, ConversionQuery Query)? money = null;
        foreach (string candidate in Candidates(line))
        {
            if (read(candidate) is { } query)
            {
                money = (candidate, query);
                break;
            }
        }

        if (whole is null) return money?.Text ?? line;
        if (money is not { } found) return line;
        // "100 usd to eur" keeps its target, "100 usd + 50 gbp" its terms: only a misread single amount is replaced.
        bool misread = whole.Terms is [var term] && found.Query.Terms is [var amount] && term.Amount != amount.Amount;
        return misread ? found.Text : line;
    }

    /// <summary>
    /// <see cref="Resolve(string?, Func{string, ConversionQuery?})"/> with the shared parser: a candidate is understood
    /// when <see cref="IsUnderstood"/> accepts its reading in <paramref name="context"/>.
    /// </summary>
    public static string? Resolve(string? clipboard, PaletteContext context, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(context);
        return Resolve(clipboard, q => PaletteInterpreter.Interpret(q, context, today) is var intent && IsUnderstood(intent) ? intent.Query : null);
    }

    /// <summary>
    /// Whether <paramref name="intent"/> is a conversion worth showing for a clipboard text: not an error, and not a
    /// redundant "$12 USD" read as USD → USD.
    /// </summary>
    public static bool IsUnderstood(PaletteIntent intent)
    {
        ArgumentNullException.ThrowIfNull(intent);
        if (intent.Kind != PaletteIntentKind.Convert || intent.Query is not { } query) return false;
        return !(query.Terms is [{ Currency: { } source }] && query.Target == source && query.ExtraTargets.Count == 0);
    }

    /// <summary>
    /// Amounts with an adjacent currency marker (symbol or 3-letter word) found in <paramref name="line"/>, as queries,
    /// in reading order; for each amount the code comes before the symbol ("$1,234.56 USD": "1,234.56 USD", then
    /// "$1,234.56"). The caller keeps the first one the parser understands ("pay €5 now": "5 now" is not, "€5" is).
    /// </summary>
    internal static IEnumerable<string> Candidates(string line)
    {
        foreach (Match match in MoneyPattern().Matches(line))
        {
            string pre = match.Groups["pre"].Value;
            string post = match.Groups["post"].Value;
            if (pre.Length == 0 && post.Length == 0) continue;

            string number = match.Groups["num"].Value.Trim();
            string sign = match.Groups["sign"].Value.Length > 0 ? "-" : string.Empty;
            // A code is more precise than a symbol: "$" may be any dollar.
            if (IsWord(post)) yield return $"{sign}{number} {post}";
            if (IsWord(pre)) yield return $"{sign}{number} {pre}";
            if (pre.Length > 0 && !IsWord(pre)) yield return $"{sign}{pre}{number}";
            if (post.Length > 0 && !IsWord(post)) yield return $"{sign}{number} {post}";
        }
    }

    private static bool IsWord(string marker) => marker.Length == 3 && marker.All(char.IsAsciiLetter);

    private static string Clean(string line)
    {
        var builder = new StringBuilder(line.Length);
        foreach (char c in line)
        {
            // Non-breaking, narrow and figure spaces of formatted amounts ("1 234,56 €") read as plain spaces.
            builder.Append(c is '\u00A0' or '\u202F' or '\u2007' or '\u2009' or '\u200A' ? ' ' : c);
        }

        string text = SpacesPattern().Replace(builder.ToString(), " ").Trim();
        text = CodeLabelPattern().Replace(text, "$1 ");
        text = LabelPattern().Replace(text, string.Empty);
        text = text.TrimEnd('.', ',', ';', ':', '!', '?', '*').Trim();
        text = DollarPattern().Replace(text, m =>
            DollarPrefixes.TryGetValue(m.Value.TrimEnd(), out string? code) ? code + " " : m.Value);
        return text.Length > 0 ? text : line;
    }

    [GeneratedRegex(" {2,}")]
    private static partial Regex SpacesPattern();

    /// <summary>"Total: ", "Amount due: ": a leading label without digits, ended by a colon (never a bare code "EUR:").</summary>
    [GeneratedRegex(@"^(?![A-Za-z]{3}:)[^\d:]{2,40}:\s*(?=\S)")]
    private static partial Regex LabelPattern();

    /// <summary>"EUR: 12": a leading code followed by a colon, kept as "EUR 12".</summary>
    [GeneratedRegex(@"^([A-Za-z]{3}):\s*(?=\S)")]
    private static partial Regex CodeLabelPattern();

    [GeneratedRegex(@"\b(?:US|CA|AU|NZ|HK|MX|NT|C|A|S|R)\$\s?", RegexOptions.IgnoreCase)]
    private static partial Regex DollarPattern();

    /// <summary>Optional sign, optional marker, number (grouping kept for the parser), optional marker.</summary>
    [GeneratedRegex(@"(?<sign>[-−])?(?<pre>\p{Sc}|\b[A-Za-z]{3}\b)?\s?(?<num>\d(?:[\d.,' ]*\d)?)\s?(?<post>\p{Sc}|\b[A-Za-z]{3}\b)?")]
    private static partial Regex MoneyPattern();
}
