using System.Globalization;
using xRate.Core.Currencies;

namespace xRate.Core.Parsing;

/// <summary>Outcome of <see cref="QueryDateReader.Read"/>.</summary>
internal enum QueryDateReadOutcome
{
    /// <summary>The text is not shaped like a date: the clause is left in the query (additive extraction).</summary>
    NotDate,

    /// <summary>Shaped like a date but impossible ("2024-13-45", "Feb 30, 2024").</summary>
    Invalid,

    /// <summary>Date read.</summary>
    Date,
}

/// <summary>
/// Reads the date of a clause (text after the connector, entirely): ISO "2024-03-01"; numeric in the culture order
/// ("01/03/2024" fr-FR, "3/1/2024" en-US, "1.3.2024" de-DE; separators / - .; 2- or 4-digit year);
/// "March 1, 2024"; "1 Mar 2024"; "1er mars 2024", "1st March 2024"; "yesterday" / "hier".
/// Range checks (future, too old) are done by <see cref="QueryDateParser"/>.
/// </summary>
internal static class QueryDateReader
{
    internal static readonly string[] Yesterday = ["yesterday", "hier"];
    private static readonly string[] OrdinalSuffixes = ["st", "nd", "rd", "th", "er", "re", "e"];
    private static readonly char[] TextSeparators = [' ', '\t', ',', ' ', ' '];
    private static readonly GregorianCalendar Gregorian = new();

    public static QueryDateReadOutcome Read(string text, CultureInfo culture, DateOnly today, out DateOnly date)
    {
        date = default;
        string trimmed = text.Trim();
        if (trimmed.Length == 0) return QueryDateReadOutcome.NotDate;

        if (Array.IndexOf(Yesterday, CurrencyAliases.NormalizeWord(trimmed)) >= 0)
        {
            date = today.AddDays(-1);
            return QueryDateReadOutcome.Date;
        }

        QueryDateReadOutcome numeric = ReadNumeric(trimmed, culture, out date);
        if (numeric != QueryDateReadOutcome.NotDate) return numeric;

        return ReadWithMonthName(trimmed, culture, out date);
    }

    /// <summary>Three groups of digits with one separator kind; a first group of 4 digits is always year-month-day.</summary>
    private static QueryDateReadOutcome ReadNumeric(string text, CultureInfo culture, out DateOnly date)
    {
        date = default;
        char separator = '\0';
        foreach (char c in text)
        {
            if (char.IsAsciiDigit(c)) continue;
            if (c is not ('/' or '-' or '.')) return QueryDateReadOutcome.NotDate;
            if (separator == '\0') separator = c;
            else if (c != separator) return QueryDateReadOutcome.NotDate;
        }
        if (separator == '\0') return QueryDateReadOutcome.NotDate;

        string[] parts = text.Split(separator);
        if (parts.Length != 3 || parts.Any(p => p.Length == 0)) return QueryDateReadOutcome.NotDate;

        string yearText, monthText, dayText;
        if (parts[0].Length == 4)
        {
            (yearText, monthText, dayText) = (parts[0], parts[1], parts[2]);
        }
        else
        {
            var order = CultureOrder(culture);
            yearText = parts[order.IndexOf('y')];
            monthText = parts[order.IndexOf('M')];
            dayText = parts[order.IndexOf('d')];
        }

        if (yearText.Length is not (2 or 4) || monthText.Length > 2 || dayText.Length > 2) return QueryDateReadOutcome.NotDate;

        int year = int.Parse(yearText, CultureInfo.InvariantCulture);
        if (yearText.Length == 2) year = Gregorian.ToFourDigitYear(year);
        return Build(year, int.Parse(monthText, CultureInfo.InvariantCulture), int.Parse(dayText, CultureInfo.InvariantCulture), out date);
    }

    /// <summary>"March 1, 2024", "Mar 1 2024", "1 Mar 2024", "1er mars 2024", "1st March 2024".</summary>
    private static QueryDateReadOutcome ReadWithMonthName(string text, CultureInfo culture, out DateOnly date)
    {
        date = default;
        string[] words = text.Split(TextSeparators, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length != 3 || !TryReadYear(words[2], out int year)) return QueryDateReadOutcome.NotDate;

        if (QueryMonthNames.TryGet(words[0], culture, out int month) && TryReadDay(words[1], out int day))
            return Build(year, month, day, out date);
        if (QueryMonthNames.TryGet(words[1], culture, out month) && TryReadDay(words[0], out day))
            return Build(year, month, day, out date);
        return QueryDateReadOutcome.NotDate;
    }

    /// <summary>1 or 2 digits, an optional ordinal suffix ("1st", "1er") or a final period ("1.").</summary>
    private static bool TryReadDay(string word, out int day)
    {
        day = 0;
        string w = word.TrimEnd('.');
        int digits = 0;
        while (digits < w.Length && char.IsAsciiDigit(w[digits])) digits++;
        if (digits is < 1 or > 2) return false;

        string suffix = w[digits..];
        if (suffix.Length > 0 && Array.IndexOf(OrdinalSuffixes, suffix.ToLowerInvariant()) < 0) return false;

        day = int.Parse(w.AsSpan(0, digits), CultureInfo.InvariantCulture);
        return true;
    }

    private static bool TryReadYear(string word, out int year)
    {
        year = 0;
        string w = word.TrimEnd('.');
        return w.Length == 4 && w.All(char.IsAsciiDigit) && int.TryParse(w, NumberStyles.None, CultureInfo.InvariantCulture, out year);
    }

    private static QueryDateReadOutcome Build(int year, int month, int day, out DateOnly date)
    {
        date = default;
        if (year < 1 || year > 9999 || month < 1 || month > 12 || day < 1 || day > DateTime.DaysInMonth(year, month))
            return QueryDateReadOutcome.Invalid;
        date = new DateOnly(year, month, day);
        return QueryDateReadOutcome.Date;
    }

    /// <summary>Order of day, month and year in the short date pattern of <paramref name="culture"/> ("dMy", "Mdy", "yMd").</summary>
    private static string CultureOrder(CultureInfo culture)
    {
        string pattern = culture.DateTimeFormat.ShortDatePattern;
        int d = pattern.IndexOf('d'), m = pattern.IndexOf('M'), y = pattern.IndexOf('y');
        if (d < 0 || m < 0 || y < 0) return "Mdy"; // invariant culture: MM/dd/yyyy
        return new string([.. new[] { ('d', d), ('M', m), ('y', y) }.OrderBy(t => t.Item2).Select(t => t.Item1)]);
    }
}
