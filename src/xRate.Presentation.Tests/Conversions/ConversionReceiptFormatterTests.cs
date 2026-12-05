using System.Globalization;
using xRate.Core.Board;
using xRate.Core.Conversions;
using xRate.Core.Currencies;
using xRate.Presentation.Board;
using xRate.Presentation.Conversions;
using xRate.Presentation.Formatting;
using xRate.Presentation.Text;

namespace xRate.Presentation.Tests.Conversions;

public class ConversionReceiptFormatterTests
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");
    private static readonly DateOnly RatesDay = new(2026, 12, 4);
    private static readonly DateTimeOffset Issued = new(2026, 12, 5, 14, 30, 0, TimeSpan.FromHours(1));

    /// <summary>Recognizable words, to check where each text goes.</summary>
    private sealed class FakeTexts : IConversionReceiptTexts
    {
        public string RatesOf(string date) => $"[rates {date}]";

        public string IncludingFee(string percent) => $"[fee {percent}]";

        public string CustomRate => "[custom]";
    }

    private static readonly FakeTexts Texts = new();

    private static ConversionReceipt Full() =>
        new(100, "USD", 92.41, "EUR")
        {
            Rate = 0.9241,
            RatesDate = RatesDay,
            RatesSource = "Frankfurter",
            IssuedAt = Issued,
        };

    private static string Long(DateOnly date, CultureInfo culture) => ConversionDateFormatter.LongDate(date, culture);

    [Fact]
    public void MultiLine_HasTheDateTheEquationTheRateAndTheRates()
    {
        string text = ConversionReceiptFormatter.Format(Full(), Texts, Invariant);

        string[] lines = text.Split(Environment.NewLine);
        Assert.Equal(4, lines.Length);
        Assert.Equal($"{Long(new DateOnly(2026, 12, 5), Invariant)}, {Issued.ToString(Invariant.DateTimeFormat.ShortTimePattern, Invariant)}", lines[0]);
        Assert.Equal("100.00 USD = 92.41 EUR", lines[1]);
        Assert.Equal("1 USD = 0.9241 EUR", lines[2]);
        Assert.Equal($"[rates {Long(RatesDay, Invariant)}] · Frankfurter", lines[3]);
    }

    [Fact]
    public void SingleLine_JoinsTheSamePartsWithTheSeparator()
    {
        string multi = ConversionReceiptFormatter.Format(Full(), Texts, Invariant);
        string single = ConversionReceiptFormatter.Format(Full(), Texts, Invariant, ConversionReceiptLayout.SingleLine);

        Assert.DoesNotContain('\n', single);
        Assert.Equal(multi.Replace(Environment.NewLine, ConversionTexts.Separator), single);
    }

    [Fact]
    public void Fee_AndCustomRate_FollowTheRate()
    {
        var receipt = Full() with { FeePercent = 2.5, UsesCustomRate = true };

        string[] lines = ConversionReceiptFormatter.Format(receipt, Texts, Invariant).Split(Environment.NewLine);

        Assert.Equal("1 USD = 0.9241 EUR · [custom] · [fee 2.5]", lines[2]);
    }

    [Fact]
    public void ZeroFee_IsNotMentioned()
    {
        string text = ConversionReceiptFormatter.Format(Full() with { FeePercent = 0 }, Texts, Invariant);

        Assert.DoesNotContain("[fee", text);
    }

    [Fact]
    public void NumbersAndDates_FollowTheCulture()
    {
        var receipt = Full() with { Amount = 1234.5, Result = 1140.8, FeePercent = 2.5 };

        string text = ConversionReceiptFormatter.Format(receipt, Texts, French);

        Assert.Contains($"{AmountFormatter.Format(1234.5, French)} USD = {AmountFormatter.Format(1140.8, French)} EUR", text);
        Assert.Contains("1 USD = 0,9241 EUR", text);
        Assert.Contains("[fee 2,5]", text);
        Assert.Contains($"[rates {Long(RatesDay, French)}]", text);
        Assert.StartsWith(Long(new DateOnly(2026, 12, 5), French), text);
    }

    [Fact]
    public void UnknownParts_AreLeftOut()
    {
        var receipt = new ConversionReceipt(100, "USD", 92.41, "EUR");

        Assert.Equal("100.00 USD = 92.41 EUR", ConversionReceiptFormatter.Format(receipt, Texts, Invariant));
    }

    [Fact]
    public void Mixed_ShowsTheExpression_WithoutARate()
    {
        var receipt = new ConversionReceipt(151.2, "EUR", 151.2, "EUR")
        {
            MixedExpression = " 100 usd + 50 gbp ",
            Rate = 1,
            RatesDate = RatesDay,
        };

        string[] lines = ConversionReceiptFormatter.Format(receipt, Texts, Invariant).Split(Environment.NewLine);

        Assert.Equal("100 usd + 50 gbp = 151.20 EUR", lines[0]);
        Assert.Equal($"[rates {Long(RatesDay, Invariant)}]", lines[1]);
    }

    [Fact]
    public void AppTexts_GiveTheEnglishWords()
    {
        var texts = new AppConversionReceiptTexts(EnglishAppTexts.Instance);
        var receipt = Full() with { FeePercent = 2.5 };

        string text = ConversionReceiptFormatter.Format(receipt, texts, Invariant);

        Assert.Contains(EnglishAppTexts.Instance.IncludingFee("2.5"), text);
        Assert.Contains(EnglishAppTexts.Instance.RatesOf(Long(RatesDay, Invariant)), text);
    }

    // ---------- Builders ----------

    [Fact]
    public void FromRecord_UsesTheEntryTimeInTheZone_AndItsDatedRates()
    {
        var record = new ConversionRecord(
            new DateTimeOffset(2026, 12, 5, 13, 30, 0, TimeSpan.Zero), "100 usd", "USD", "EUR", 100, 92.41, 0.9241,
            new DateOnly(2024, 3, 1), 2.5, ConversionOrigin.Board);
        TimeZoneInfo zone = TimeZoneInfo.CreateCustomTimeZone("Plus2", TimeSpan.FromHours(2), "Plus2", "Plus2");

        ConversionReceipt receipt = ConversionReceipts.FromRecord(record, zone);

        Assert.Equal(new DateTimeOffset(2026, 12, 5, 15, 30, 0, TimeSpan.FromHours(2)), receipt.IssuedAt);
        Assert.Equal(new DateOnly(2024, 3, 1), receipt.RatesDate);
        Assert.Equal(0.9241, receipt.Rate);
        Assert.Equal(2.5, receipt.FeePercent);
        Assert.False(receipt.IsMixed);
    }

    [Fact]
    public void FromRecord_Mixed_KeepsTheExpression()
    {
        var record = new ConversionRecord(
            DateTimeOffset.UnixEpoch, "100 usd + 50 gbp", "EUR", "EUR", 151.2, 151.2, 1, null, null, ConversionOrigin.Board);

        ConversionReceipt receipt = ConversionReceipts.FromRecord(record, TimeZoneInfo.Utc);

        Assert.True(receipt.IsMixed);
        Assert.Equal("100 usd + 50 gbp", receipt.MixedExpression);
        Assert.Null(receipt.Rate);
    }

    [Fact]
    public void FromBoardRow_TakesTheRowAndTheBoardFee()
    {
        var eur = new CurrencyInfo(CurrencyCode.Parse("EUR"), "Euro", CurrencyKind.Fiat, "€");
        var state = new BoardState(
            CurrencyCode.Parse("USD"), "100", 100, AmountDriver.Source,
            [new FavoriteQuote(eur, 92.41, 0.9241, null, null)], null, null)
        {
            Context = new BoardRateContext(2.5, null, null, false, null),
        };

        ConversionReceipt? receipt = ConversionReceipts.FromBoardRow(state, eur.Code, RatesDay, "Frankfurter", Issued);

        Assert.NotNull(receipt);
        Assert.Equal(new ConversionReceipt(100, "USD", 92.41, "EUR")
        {
            Rate = 0.9241,
            RatesDate = RatesDay,
            RatesSource = "Frankfurter",
            FeePercent = 2.5,
            IssuedAt = Issued,
        }, receipt);
    }

    [Fact]
    public void FromBoardRow_DatedBoard_UsesTheEffectiveDate()
    {
        var eur = new CurrencyInfo(CurrencyCode.Parse("EUR"), "Euro", CurrencyKind.Fiat, "€");
        var state = new BoardState(
            CurrencyCode.Parse("USD"), "100", 100, AmountDriver.Source,
            [new FavoriteQuote(eur, 92.41, 0.9241, null, null)], null, null)
        {
            Context = new BoardRateContext(null, new DateOnly(2024, 3, 2), new DateOnly(2024, 3, 1), false, null),
        };

        Assert.Equal(new DateOnly(2024, 3, 1), ConversionReceipts.FromBoardRow(state, eur.Code, RatesDay, null, null)?.RatesDate);
    }

    [Fact]
    public void FromBoardRow_WithoutAmount_IsNull()
    {
        var eur = new CurrencyInfo(CurrencyCode.Parse("EUR"), "Euro", CurrencyKind.Fiat, "€");
        var state = new BoardState(
            CurrencyCode.Parse("USD"), "", null, AmountDriver.Source,
            [new FavoriteQuote(eur, null, 0.9241, null, null)], null, null);

        Assert.Null(ConversionReceipts.FromBoardRow(state, eur.Code, RatesDay, null, null));
        Assert.Null(ConversionReceipts.FromBoardRow(state, CurrencyCode.Parse("GBP"), RatesDay, null, null));
    }
}
