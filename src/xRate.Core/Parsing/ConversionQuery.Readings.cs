namespace xRate.Core.Parsing;

/// <summary>Additive information on how the query was read: typo corrections and a second reading of an ambiguous number.</summary>
public sealed partial record ConversionQuery
{
    /// <summary>
    /// Words read as currencies after a typo correction ("100 uds to eur" → USD), in input order; empty when the
    /// query was read as typed. See <see cref="QueryCorrection"/>.
    /// </summary>
    public IReadOnlyList<QueryCorrection> Corrections { get; init; } = Array.Empty<QueryCorrection>();

    /// <summary>True when at least one word was corrected (<see cref="Corrections"/>): the result should say so.</summary>
    public bool IsCorrected => Corrections.Count > 0;

    /// <summary>
    /// Same query with every ambiguous number read the other way ("1,234" read 1234 by default in en-US → 1.234;
    /// read 1.234 in fr-FR → 1234), or null when no number is ambiguous. The default reading (this query) is unchanged;
    /// a second result may be offered from this one. See <see cref="QueryNumberAmbiguity"/>.
    /// </summary>
    public ConversionQuery? AlternativeReading { get; init; }

    /// <summary>True when <see cref="AlternativeReading"/> is set.</summary>
    public bool HasAlternativeReading => AlternativeReading is not null;
}
