using xRate.Core.Alerts;
using static xRate.Core.Tests.Alerts.AlertTestData;

namespace xRate.Core.Tests.Alerts;

public class AlertValidatorTests
{
    [Fact]
    public void ValidAlert_HasNoError()
    {
        Assert.Equal(AlertValidationError.None, AlertValidator.Validate(Alert(@base: "usdt", quote: "eur")));
    }

    [Theory]
    [InlineData("", "USD", AlertValidationError.InvalidBase)]
    [InlineData("EU", "USD", AlertValidationError.InvalidBase)]
    [InlineData("EUROPE", "USD", AlertValidationError.InvalidBase)]
    [InlineData("E1R", "USD", AlertValidationError.InvalidBase)]
    [InlineData("EUR", "../x", AlertValidationError.InvalidQuote)]
    [InlineData("EUR", "eur", AlertValidationError.SameCurrency)]
    public void InvalidCodes_AreRejected(string @base, string quote, AlertValidationError expected)
    {
        Assert.Equal(expected, AlertValidator.Validate(Alert(@base: @base, quote: quote)));
    }

    [Fact]
    public void NullCode_IsRejected()
    {
        Assert.Equal(AlertValidationError.InvalidBase, AlertValidator.Validate(Alert(@base: null!)));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-2.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void InvalidThreshold_IsRejected(double threshold)
    {
        Assert.Equal(AlertValidationError.InvalidThreshold, AlertValidator.Validate(Alert(threshold: threshold)));
    }

    [Fact]
    public void EmptyId_IsRejected()
    {
        Assert.Equal(AlertValidationError.EmptyId, AlertValidator.Validate(Alert(id: Guid.Empty)));
    }

    [Fact]
    public void UnknownDirection_IsRejected()
    {
        Assert.Equal(AlertValidationError.InvalidDirection,
            AlertValidator.Validate(Alert(direction: (AlertDirection)42)));
        Assert.Equal(AlertValidationError.InvalidDirection,
            AlertValidator.Validate(Alert(lastSide: (AlertDirection)42)));
    }

    [Fact]
    public void List_FiftyAlerts_IsAccepted_FiftyOne_IsRejected()
    {
        var fifty = Enumerable.Range(0, AlertValidator.MaxAlerts).Select(_ => Alert()).ToList();

        Assert.Equal(AlertValidationError.None, AlertValidator.ValidateList(fifty));
        Assert.False(AlertValidator.CanAdd(fifty.Count));
        Assert.True(AlertValidator.CanAdd(fifty.Count - 1));

        fifty.Add(Alert());
        Assert.Equal(AlertValidationError.TooManyAlerts, AlertValidator.ValidateList(fifty));
    }

    [Fact]
    public void List_DuplicateId_IsRejected()
    {
        var id = Guid.NewGuid();

        Assert.Equal(AlertValidationError.DuplicateId,
            AlertValidator.ValidateList([Alert(id: id), Alert(id: id)]));
    }

    [Fact]
    public void List_InvalidEntry_ReturnsItsError()
    {
        Assert.Equal(AlertValidationError.SameCurrency,
            AlertValidator.ValidateList([Alert(), Alert(quote: "EUR")]));
    }

    [Fact]
    public void Normalize_UppercasesAndTrimsCodes()
    {
        var normalized = AlertValidator.Normalize(Alert(@base: " usdt ", quote: "eur"));

        Assert.Equal("USDT", normalized.Base);
        Assert.Equal("EUR", normalized.Quote);
    }
}
