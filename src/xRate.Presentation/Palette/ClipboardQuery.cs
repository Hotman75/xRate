using System.Text;
using System.Text.RegularExpressions;
using xRate.Core.Parsing;
using xRate.Core.Services;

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
    public static string? Resolve(string? clipboard, Func<string, ConversionQuery?> read) =>
        Resolve(clipboard, read, static _ => true);

    /// <summary>
    /// Same as <see cref="Resolve(string?, Func{string, ConversionQuery?})"/>; a single amount of the whole line that
    /// differs from the amount found in it is only replaced when <paramref name="mayBeMisread"/> accepts the line: the
    /// reading came from the lenient v1 parser, which strips letters ("Invoice 2026 49.99 EUR" → 202649.99). A reading
    /// of the shared parser keeps its computation ("15% of 200 EUR", "100 EUR + 20%", "2 * 50 EUR").
    /// </summary>
    public static string? Resolve(string? clipboard, Func<string, ConversionQuery?> read, Func<string, bool> mayBeMisread)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(mayBeMisread);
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
        bool misread = whole.Terms is [var term] && found.Query.Terms is [var amount] && term.Amount != amount.Amount
            && mayBeMisread(line);
        return misread ? found.Text : line;
    }

    /// <summary>
    /// <see cref="Resolve(string?, Func{string, ConversionQuery?}, Func{string, bool})"/> with the shared parser: a
    /// candidate is understood when <see cref="IsUnderstood"/> accepts its reading in <paramref name="context"/>; only
    /// a line read by the v1 fallback (<see cref="PaletteIntent.FromLegacyParser"/>) may be misread.
    /// </summary>
    public static string? Resolve(string? clipboard, PaletteContext context, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(context);
        return Resolve(
            clipboard,
            q => PaletteInterpreter.Interpret(q, context, today) is var intent && IsUnderstood(intent) ? intent.Query : null,
            q => PaletteInterpreter.Interpret(q, context, today).FromLegacyParser);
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
    /// Amounts with an adjacent currency marker (symbol, 3-letter word, or known 4–5 letter code such as USDT) found in
    /// <paramref name="line"/>, as queries, in reading order; for each amount the code comes before the symbol
    /// ("$1,234.56 USD": "1,234.56 USD", then "$1,234.56"). The caller keeps the first one the parser understands
    /// ("pay €5 now": "5 now" is not, "€5" is). A number is never glued to a preceding one across punctuation
    /// ("Room 12, 49.99 EUR") or a space that is not a thousands group ("Invoice 2026 49.99 EUR"); a number grouped
    /// by spaces ("Page 1 500 EUR") is followed by its shorter suffixes ("500 EUR"), tried when the long one fails.
    /// </summary>
    internal static IEnumerable<string> Candidates(string line)
    {
        foreach (Match match in MoneyPattern().Matches(line))
        {
            string pre = Marker(match.Groups["pre"].Value);
            string post = Marker(match.Groups["post"].Value);
            if (pre.Length == 0 && post.Length == 0) continue;

            string number = match.Groups["num"].Value.Trim();
            bool negative = match.Groups["sign"].Value.Length > 0 || match.Groups["sign2"].Value.Length > 0;
            foreach (string candidate in Forms(negative ? "-" : string.Empty, pre, number, post)) yield return candidate;

            // "Page 1 500 EUR": "1 500" may be one number (fr-FR) or a page number then 500; the shorter suffixes come
            // after, so the long reading wins whenever the parser understands it. Only after a number without prefix.
            if (pre.Length > 0 || negative) continue;
            for (int space = number.IndexOf(' '); space >= 0; space = number.IndexOf(' ', space + 1))
            {
                foreach (string candidate in Forms(string.Empty, pre, number[(space + 1)..], post)) yield return candidate;
            }
        }
    }

    /// <summary>Queries of one amount: a code is more precise than a symbol ("$" may be any dollar).</summary>
    private static IEnumerable<string> Forms(string sign, string pre, string number, string post)
    {
        if (IsWord(post)) yield return $"{sign}{number} {post}";
        if (IsWord(pre)) yield return $"{sign}{number} {pre}";
        if (pre.Length > 0 && !IsWord(pre)) yield return $"{sign}{pre}{number}";
        if (post.Length > 0 && !IsWord(post)) yield return $"{sign}{number} {post}";
    }

    /// <summary>The marker, or empty for a 4–5 letter word that is not a known code ("Room", "Total").</summary>
    private static string Marker(string marker) =>
        marker.Length > 3 && marker.All(char.IsAsciiLetter) && !IsKnownCode(marker) ? string.Empty : marker;

    /// <summary>Any 3-letter word (the parser decides), or a known 4–5 letter code ("USDT", "DOGE").</summary>
    private static bool IsWord(string marker) =>
        marker.Length >= 3 && marker.Length <= 5 && marker.All(char.IsAsciiLetter) && (marker.Length == 3 || IsKnownCode(marker));

    private static bool IsKnownCode(string word) => CurrencyService.IsValidCurrencyCode(word.ToUpperInvariant());

    private static string Clean(string line)
    {
        var builder = new StringBuilder(line.Length);
        foreach (char c in line)
        {
            // Non-breaking, narrow and figure spaces of formatted amounts ("1 234,56 €") read as plain spaces.
            builder.Append(c is '\u00A0' or '\u202F' or '\u2007' or '\u2009' or '\u200A' ? ' ' : c);
        }

        string text = SpacesPattern().Replace(builder.ToString(), " ").Trim();
        // "EUR: 12" keeps its code; "Tax: 50", "Net: 45" are labels, removed like any other.
        text = CodeLabelPattern().Replace(text, m => IsKnownCode(m.Groups[1].Value) ? m.Groups[1].Value + " " : string.Empty);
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

    /// <summary>
    /// "EUR: 12", "Tax: 50": three letters followed by a colon; kept as "EUR 12" when they are a known code, removed
    /// otherwise.
    /// </summary>
    [GeneratedRegex(@"^([A-Za-z]{3}):\s*(?=\S)")]
    private static partial Regex CodeLabelPattern();

    [GeneratedRegex(@"\b(?:US|CA|AU|NZ|HK|MX|NT|C|A|S|R)\$\s?", RegexOptions.IgnoreCase)]
    private static partial Regex DollarPattern();

    /// <summary>
    /// Optional sign, optional marker, optional sign ("EUR -50", "$-50"), number, optional marker. The number is either
    /// grouped by thousands (groups of exactly 3 digits after a single space, '.', ',' or apostrophe, optional decimals)
    /// or plain; it never starts or ends inside another number, so "2026 49.99" is two numbers.
    /// </summary>
    [GeneratedRegex(@"(?<sign>[-−])?(?<pre>\p{Sc}|\b[A-Za-z]{3,5}\b)?\s?(?<sign2>[-−])?(?<!\d)(?<!\d[.,'’])(?<num>\d{1,3}(?:[ .,'’]\d{3})+(?:[.,]\d+)?|\d+(?:[.,]\d+)?)(?!\d)\s?(?<post>\p{Sc}|\b[A-Za-z]{3,5}\b)?")]
    private static partial Regex MoneyPattern();
}
