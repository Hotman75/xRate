using System.Globalization;
using System.Text;
using xRate.Core.Charting;
using xRate.Core.History;

namespace xRate.Core.Export;

/// <summary>
/// CSV of a complete series (phase 7b §2.6, "Export CSV"): header <c>Date,Rate</c>, ISO dates, invariant numbers
/// (shortest round-trip form), CRLF line ends, invalid points skipped.
/// </summary>
/// <remarks>
/// <b>BOM</b>: the text returned by <see cref="Write"/> has no BOM (a leading U+FEFF would be doubled by a writer
/// that already emits one). The file writer adds it: the <c>IFileDialogs</c> implementation (App, Lot C, T17) writes
/// the text with <see cref="FileEncoding"/> (UTF-8 with BOM), so Excel reads the file as UTF-8 whatever its locale.
/// File name: <see cref="FileName"/>.
/// </remarks>
public static class SeriesCsvWriter
{
    /// <summary>Header line.</summary>
    public const string Header = "Date,Rate";

    /// <summary>Line end (CRLF).</summary>
    public const string NewLine = "\r\n";

    /// <summary>Encoding of the CSV file: UTF-8 <b>with</b> BOM.</summary>
    public static Encoding FileEncoding { get; } = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);

    /// <summary>CSV text of <paramref name="series"/> (without BOM, see remarks).</summary>
    public static string Write(RateSeries series)
    {
        ArgumentNullException.ThrowIfNull(series);
        var points = SeriesSanitizer.CleanPoints(series.Points ?? []);

        var builder = new StringBuilder(Header.Length + NewLine.Length + points.Count * 24);
        builder.Append(Header).Append(NewLine);
        foreach (var p in points)
        {
            builder.Append(p.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
                .Append(',')
                .Append(p.Rate.ToString("R", CultureInfo.InvariantCulture))
                .Append(NewLine);
        }
        return builder.ToString();
    }

    /// <summary>File name "xRate_EUR-USD_2024-01-01_2024-03-01.csv".</summary>
    public static string FileName(string @base, string quote, DateOnly from, DateOnly to) =>
        string.Create(CultureInfo.InvariantCulture, $"xRate_{@base.ToUpperInvariant()}-{quote.ToUpperInvariant()}_{from:yyyy-MM-dd}_{to:yyyy-MM-dd}.csv");
}
