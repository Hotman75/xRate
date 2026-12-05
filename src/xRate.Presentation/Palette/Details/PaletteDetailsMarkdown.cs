using System.Text;

namespace xRate.Presentation.Palette.Details;

/// <summary>
/// Markdown body of the Details pane, pure: the converted amount as a heading ("## 270.85 USD"), the "250.00 EUR
/// converted to US dollar" line, the rate and inverse rate lines, the 7 / 30-day trend table (Low, High, Change) when known and the 1 / 10 / 100 / 1000
/// amounts table, two amounts per row. Every dynamic text is escaped (<see cref="MarkdownText"/>). The hero chart is
/// not part of it: the host prepends it (it is a file of the host).
/// </summary>
public static class PaletteDetailsMarkdown
{
    /// <summary>Amounts per row of the amounts table.</summary>
    private const int AmountsPerRow = 2;

    /// <summary>Markdown of <paramref name="details"/> (<see cref="PaletteDetails.Subtitle"/>, <see cref="PaletteDetails.Trends"/>, <see cref="PaletteDetails.Amounts"/>).</summary>
    public static string Render(PaletteDetails details, IPaletteTexts texts)
    {
        ArgumentNullException.ThrowIfNull(details);
        ArgumentNullException.ThrowIfNull(texts);
        var md = new StringBuilder(512);

        if (details.Title.Length > 0) md.Append("## ").Append(MarkdownText.Escape(details.Title)).Append("\n\n");
        if (details.Subtitle.Length > 0) md.Append(MarkdownText.Escape(details.Subtitle)).Append("\n\n");

        // Rate and inverse rate, one per line ("**Rate**  1 EUR = 1.0834 USD"), above the tables.
        for (int i = 0; i < details.Rates.Count; i++)
        {
            PaletteDetailsEntry rate = details.Rates[i];
            md.Append("**").Append(MarkdownText.Escape(rate.Key)).Append("**  ").Append(MarkdownText.Escape(rate.Value))
              .Append(i < details.Rates.Count - 1 ? "  \n" : "\n\n");
        }

        if (details.Trends.Count > 0)
        {
            md.Append("|  | ").Append(MarkdownText.Escape(texts.DetailsLowHeader))
              .Append(" | ").Append(MarkdownText.Escape(texts.DetailsHighHeader))
              .Append(" | ").Append(MarkdownText.Escape(texts.DetailsChangeHeader)).Append(" |\n");
            md.Append("|:--|--:|--:|--:|\n");
            foreach (PaletteDetailsTrend trend in details.Trends)
            {
                md.Append("| ").Append(MarkdownText.Escape(trend.Label))
                  .Append(" | ").Append(MarkdownText.Escape(trend.Low))
                  .Append(" | ").Append(MarkdownText.Escape(trend.High))
                  .Append(" | ").Append(MarkdownText.Escape(trend.Change?.Text)).Append(" |\n");
            }
            md.Append('\n');
        }

        if (details.Amounts.Count > 0)
        {
            string from = MarkdownText.Escape(details.From.Value), to = MarkdownText.Escape(details.To.Value);
            int columns = Math.Min(AmountsPerRow, details.Amounts.Count);
            md.Append('|');
            for (int i = 0; i < columns; i++) md.Append(' ').Append(from).Append(" | ").Append(to).Append(" |");
            md.Append("\n|");
            for (int i = 0; i < columns; i++) md.Append("--:|--:|");
            md.Append('\n');
            for (int i = 0; i < details.Amounts.Count; i += columns)
            {
                md.Append('|');
                for (int j = i; j < i + columns; j++)
                {
                    if (j < details.Amounts.Count)
                    {
                        PaletteDetailsAmount amount = details.Amounts[j];
                        md.Append(' ').Append(MarkdownText.Escape(amount.Amount))
                          .Append(" | **").Append(MarkdownText.Escape(amount.Converted)).Append("** |");
                    }
                    else
                    {
                        md.Append("  |  |");
                    }
                }
                md.Append('\n');
            }
        }

        return md.ToString().TrimEnd('\n');
    }
}
