using System.Text;

namespace xRate.Presentation.Palette.Details;

/// <summary>Escaping of dynamic text placed in the Markdown body of the Details pane.</summary>
internal static class MarkdownText
{
    /// <summary>Characters with an inline Markdown meaning (emphasis, code, links, HTML, tables, headings, strikethrough).</summary>
    private const string Special = "\\`*_[]<>|#~";

    /// <summary>
    /// <paramref name="text"/> shown literally on one line: inline special characters backslash-escaped, a leading list
    /// marker ("-", "+") escaped, line breaks turned into spaces.
    /// </summary>
    public static string Escape(string? text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        var builder = new StringBuilder(text.Length + 8);
        foreach (char c in text)
        {
            if (c is '\r' or '\n')
            {
                builder.Append(' ');
                continue;
            }

            if (Special.Contains(c) || (builder.Length == 0 && c is '-' or '+')) builder.Append('\\');
            builder.Append(c);
        }
        return builder.ToString();
    }
}
