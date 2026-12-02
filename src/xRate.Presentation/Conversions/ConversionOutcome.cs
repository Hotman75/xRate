using xRate.Core.Currencies;
using xRate.Presentation.Palette;

namespace xRate.Presentation.Conversions;

/// <summary>
/// Result of <see cref="ConversionEngine.ConvertAsync"/>: a conversion (total, target, single-term amount and rate,
/// fee, custom rate, date) or an error (<see cref="Error"/>, detail, date). Immutable.
/// </summary>
public sealed record ConversionOutcome
{
    /// <summary>Nothing typed.</summary>
    public static ConversionOutcome Empty { get; } = new();

    /// <summary>True for a successful conversion.</summary>
    public bool IsSuccess => Error is null && Total is not null;

    /// <summary>True when nothing was typed.</summary>
    public bool IsEmpty => Error is null && Total is null;

    /// <summary>Text as typed, trimmed (reloaded from the history).</summary>
    public string Expression { get; init; } = string.Empty;

    /// <summary>Why the conversion failed; null on success or when empty.</summary>
    public PaletteErrorKind? Error { get; init; }

    /// <summary>Word or code shown by the error text (unknown word, currency without rate).</summary>
    public string? ErrorDetail { get; init; }

    /// <summary>Converted total in <see cref="Target"/>.</summary>
    public double? Total { get; init; }

    /// <summary>Target currency.</summary>
    public CurrencyCode? Target { get; init; }

    /// <summary>Source currency when every term has the same one; null for mixed currencies.</summary>
    public CurrencyCode? Source { get; init; }

    /// <summary>Amount in <see cref="Source"/> (sum of the terms) when there is a single source currency.</summary>
    public double? Amount { get; init; }

    /// <summary>Rate used from <see cref="Source"/> to <see cref="Target"/> (fee or custom rate included); null for mixed currencies.</summary>
    public double? Rate { get; init; }

    /// <summary>Terms converted (amount, currency, rate, converted amount), in typed order.</summary>
    public IReadOnlyList<PaletteLine> Lines { get; init; } = [];

    /// <summary>Number of terms ("100 usd + 50 gbp" = 2).</summary>
    public int TermCount => Lines.Count;

    /// <summary>Fee taken by at least one pair; null when none.</summary>
    public double? FeePercent { get; init; }

    /// <summary>True when at least one pair uses a custom rate.</summary>
    public bool UsesCustomRate { get; init; }

    /// <summary>Requested date of the rates (clause or board date); null = current rates.</summary>
    public DateOnly? AsOf { get; init; }

    /// <summary>Earlier effective date of the dated rates ("rate of Feb 29, 2024"); null when equal or current.</summary>
    public DateOnly? EffectiveDate { get; init; }

    /// <summary>Date of the current rates (publication date of the source); null for a dated conversion or unknown.</summary>
    public DateOnly? RatesDate { get; init; }

    /// <summary>Date to show next to the rate: effective date, else requested date, else current rates date.</summary>
    public DateOnly? DisplayDate => EffectiveDate ?? AsOf ?? RatesDate;

    /// <summary>Error outcome.</summary>
    public static ConversionOutcome Failed(string expression, PaletteErrorKind error, string? detail, DateOnly? asOf) =>
        new() { Expression = expression, Error = error, ErrorDetail = detail, AsOf = asOf };
}
