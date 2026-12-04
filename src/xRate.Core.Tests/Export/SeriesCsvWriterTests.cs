using System.Globalization;
using xRate.Core.Currencies;
using xRate.Core.Export;
using xRate.Core.History;

namespace xRate.Core.Tests.Export;

/// <summary>Phase 7b, T6 : export CSV (en-tête Date,Rate, ISO, invariant, CRLF, BOM ajouté par l'écrivain du fichier).</summary>
public class SeriesCsvWriterTests
{
    private static RateSeries Series(params RatePoint[] points) =>
        new(CurrencyCode.Parse("EUR"), CurrencyCode.Parse("USD"), points, false);

    [Fact]
    public void Write_HeaderIsoInvariantCrlf()
    {
        var csv = SeriesCsvWriter.Write(Series(
            new RatePoint(new DateOnly(2024, 3, 1), 1.0845),
            new RatePoint(new DateOnly(2024, 3, 4), 1234.5)));

        Assert.Equal("Date,Rate\r\n2024-03-01,1.0845\r\n2024-03-04,1234.5\r\n", csv);
    }

    [Fact]
    public void Write_IgnoresTheCurrentCulture()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            var csv = SeriesCsvWriter.Write(Series(new RatePoint(new DateOnly(2024, 3, 1), 1.5)));
            Assert.Contains("2024-03-01,1.5\r\n", csv, StringComparison.Ordinal);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Write_HasNoBom_AndSkipsInvalidPoints()
    {
        var csv = SeriesCsvWriter.Write(Series(
            new RatePoint(new DateOnly(2024, 3, 1), double.NaN),
            new RatePoint(new DateOnly(2024, 3, 2), 2)));

        Assert.False(csv.StartsWith('﻿'));
        Assert.Equal("Date,Rate\r\n2024-03-02,2\r\n", csv);
    }

    [Fact]
    public void Write_EmptySeries_IsTheHeaderOnly() =>
        Assert.Equal(SeriesCsvWriter.Header + SeriesCsvWriter.NewLine, SeriesCsvWriter.Write(Series()));

    [Fact]
    public void Write_RoundTripsTheRate()
    {
        double rate = 1.0 / 3;
        var csv = SeriesCsvWriter.Write(Series(new RatePoint(new DateOnly(2024, 3, 1), rate)));
        var value = csv.Split("\r\n")[1].Split(',')[1];
        Assert.Equal(rate, double.Parse(value, CultureInfo.InvariantCulture));
    }

    [Fact]
    public void FileEncoding_EmitsTheUtf8Bom() =>
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, SeriesCsvWriter.FileEncoding.GetPreamble());

    [Fact]
    public void FileName_IsDescriptive() =>
        Assert.Equal("xRate_EUR-USD_2024-01-01_2024-03-01.csv",
            SeriesCsvWriter.FileName("eur", "USD", new DateOnly(2024, 1, 1), new DateOnly(2024, 3, 1)));
}
