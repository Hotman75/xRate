using System.Globalization;
using xRate.Core.Helpers;
using xRate.Core.Parsing;

namespace xRate.Core.Tests.Parsing;

/// <summary>Second reading of "1,234" / "1.234" (<see cref="ConversionQuery.AlternativeReading"/>), default unchanged.</summary>
public class QueryNumberAmbiguityTests
{
    private static CultureInfo C(string name) => CultureInfo.GetCultureInfo(name);

    [Theory]
    [InlineData("en-US", "1,234 usd to eur", 1234, 1.234)]
    [InlineData("en-US", "1.234 usd to eur", 1.234, 1234)]
    [InlineData("fr-FR", "1,234 usd en eur", 1.234, 1234)]
    [InlineData("fr-FR", "1.234 usd en eur", 1.234, 1234)]
    [InlineData("de-DE", "1.234 eur nach usd", 1234, 1.234)]
    [InlineData("en-US", "12,345 usd to eur", 12345, 12.345)]
    public void AmbiguousNumber_HasAnAlternativeReading(string culture, string text, double main, double other)
    {
        Assert.True(QueryParser.TryParse(text, C(culture), out var query));

        Assert.Equal(main, Assert.Single(query.Terms).Amount, precision: 10);
        Assert.True(query.HasAlternativeReading);
        ConversionQuery alternative = query.AlternativeReading!;
        Assert.Equal(other, Assert.Single(alternative.Terms).Amount, precision: 10);
        Assert.Equal(query.Target, alternative.Target);
        Assert.Equal(query.Expression, alternative.Expression);
        Assert.False(alternative.HasAlternativeReading);
    }

    [Theory]
    [InlineData("en-US", "1,5 usd to eur")]           // 2 digits: decimal only
    [InlineData("fr-FR", "1,5 usd en eur")]
    [InlineData("en-US", "0.123 usd to eur")]         // leading 0: never thousands
    [InlineData("en-US", "1,234.5 usd to eur")]       // both separators: unambiguous
    [InlineData("fr-FR", "1 234,5 usd en eur")]
    [InlineData("en-US", "1,234,567 usd to eur")]     // repeated: thousands
    [InlineData("en-US", "1234 usd to eur")]
    [InlineData("en-US", "1,2345 usd to eur")]        // 4 digits: decimal only
    public void UnambiguousNumber_HasNoAlternativeReading(string culture, string text)
    {
        Assert.True(QueryParser.TryParse(text, C(culture), out var query));

        Assert.False(query.HasAlternativeReading);
        Assert.Null(query.AlternativeReading);
    }

    [Fact]
    public void EveryAmbiguousNumber_IsReadTheOtherWayAtOnce()
    {
        Assert.True(QueryParser.TryParse("1,234 usd + 2,500 eur to gbp", C("en-US"), out var query));

        ConversionQuery alternative = query.AlternativeReading!;
        Assert.Equal(1.234, alternative.Terms[0].Amount, precision: 10);
        Assert.Equal(2.5, alternative.Terms[1].Amount, precision: 10);
    }

    [Fact]
    public void AlternativeReading_KeepsTheDate()
    {
        var today = new DateOnly(2026, 6, 1);
        QueryParseResult result = QueryParser.Parse("1,234 usd to eur on 2026-03-02", C("en-US"), today);

        Assert.True(result.IsSuccess);
        Assert.Equal(new DateOnly(2026, 3, 2), result.Query!.AsOf);
        Assert.Equal(new DateOnly(2026, 3, 2), result.Query.AlternativeReading!.AsOf);
    }

    [Theory]
    [InlineData("en-US", "1,234", 1.234)]
    [InlineData("fr-FR", "1,234", 1234)]
    [InlineData("de-DE", "1.234", 1.234)]
    [InlineData("en-US", "-1,234", -1.234)]
    [InlineData("fr-FR", "12 345,678", 12345678)]
    public void NumberParser_AlternativeValue(string culture, string text, double expected)
    {
        Assert.True(NumberParser.TryGetAlternativeValue(text, C(culture), out double value));
        Assert.Equal(expected, value, precision: 10);
    }

    [Theory]
    [InlineData("en-US", "1,5")]
    [InlineData("en-US", "0.500")]
    [InlineData("en-US", "1234")]
    [InlineData("en-US", "1,234.56")]
    [InlineData("en-US", "abc")]
    [InlineData("en-US", "")]
    [InlineData("en-US", null)]
    public void NumberParser_NoAlternativeValue(string culture, string? text)
    {
        Assert.False(NumberParser.TryGetAlternativeValue(text, C(culture), out _));
    }
}
