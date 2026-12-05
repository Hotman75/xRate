using xRate.Core.Currencies;
using xRate.Core.Helpers;

namespace xRate.Core.Tests.Currencies;

/// <summary>Shared token table (app tokens and extension icons): kinds, labels and colors are frozen.</summary>
public class FlagTokenTableTests
{
    [Theory]
    [InlineData("XAU", CurrencyTokenKind.Gold, "Au")]
    [InlineData("xag", CurrencyTokenKind.Silver, "Ag")]
    [InlineData("XPT", CurrencyTokenKind.Platinum, "Pt")]
    [InlineData("XPD", CurrencyTokenKind.Palladium, "Pd")]
    [InlineData("BTC", CurrencyTokenKind.Bitcoin, "₿")]
    [InlineData(" eth ", CurrencyTokenKind.Ether, "Ξ")]
    [InlineData("USDT", CurrencyTokenKind.Crypto, "₮")]
    [InlineData("SOL", CurrencyTokenKind.Crypto, "SOL")]
    [InlineData("AAVE", CurrencyTokenKind.Crypto, "AAV")]
    [InlineData("XDR", CurrencyTokenKind.Neutral, "XDR")]
    [InlineData("ABCDE", CurrencyTokenKind.Neutral, "ABC")]
    public void KindAndLabel_MatchTheAppTokens(string code, CurrencyTokenKind kind, string label)
    {
        Assert.Equal(kind, FlagTokenTable.GetKind(code));
        Assert.Equal(label, FlagTokenTable.GetLabel(code));
    }

    [Fact]
    public void BlankCode_IsANeutralTokenWithoutLabel()
    {
        Assert.Equal(CurrencyTokenKind.Neutral, FlagTokenTable.GetKind(null));
        Assert.Equal(string.Empty, FlagTokenTable.GetLabel("  "));
    }

    [Theory]
    [InlineData(CurrencyTokenKind.Gold, 0xF2C14Eu, 0xFFF1B8u, 0xB9831Au, 0x6B4508u, true)]
    [InlineData(CurrencyTokenKind.Silver, 0xCDD2D9u, 0xF7F8FAu, 0x8E959Fu, 0x3D434Bu, true)]
    [InlineData(CurrencyTokenKind.Platinum, 0xBAC5CDu, 0xF1F4F6u, 0x74828Du, 0x2E3A44u, true)]
    [InlineData(CurrencyTokenKind.Palladium, 0xC9BFB1u, 0xF2EEE8u, 0x8A7F70u, 0x433A2Eu, true)]
    [InlineData(CurrencyTokenKind.Bitcoin, 0xF7931Au, 0xF7931Au, 0xF7931Au, 0xFFFFFFu, false)]
    [InlineData(CurrencyTokenKind.Ether, 0x627EEAu, 0x627EEAu, 0x627EEAu, 0xFFFFFFu, false)]
    [InlineData(CurrencyTokenKind.Crypto, 0x3F4C6Bu, 0x3F4C6Bu, 0x3F4C6Bu, 0xFFFFFFu, false)]
    [InlineData(CurrencyTokenKind.Neutral, 0x8A8F98u, 0x8A8F98u, 0x8A8F98u, 0xFFFFFFu, false)]
    public void Style_IsFrozen(CurrencyTokenKind kind, uint fill, uint highlight, uint shade, uint label, bool gradient) =>
        Assert.Equal(new FlagTokenStyle(fill, highlight, shade, label, gradient), FlagTokenTable.GetStyle(kind));

    [Theory]
    [InlineData(0, 0.5)]
    [InlineData(1, 0.5)]
    [InlineData(2, 0.4)]
    [InlineData(3, 0.3)]
    public void LabelScale_DependsOnTheLength(int length, double scale) =>
        Assert.Equal(scale, FlagTokenTable.LabelScale(length));

    [Fact]
    public void EveryCatalogCode_HasAFlagOrAToken()
    {
        // Metals and cryptos never have a flag: they get a dedicated token; any other code without a flag would only
        // get the neutral grey one.
        var neutral = CurrencyMapper.SupportedCurrencies
            .Where(c => CurrencyMapper.GetFlagCode(c.IsoCode) is null && FlagTokenTable.GetKind(c.IsoCode) == CurrencyTokenKind.Neutral)
            .Select(c => c.IsoCode)
            .ToList();
        Assert.Empty(neutral);
    }

    [Fact]
    public void FlaggedCodes_AreSortedAndIncludeCodesOutsideTheList()
    {
        var codes = CurrencyMapper.FlaggedCodes;
        Assert.Equal(codes.Order(StringComparer.Ordinal), codes);
        Assert.Contains("KPW", codes);
        Assert.Contains("EUR", codes);
        Assert.DoesNotContain("XAU", codes);
        Assert.All(codes, code => Assert.NotNull(CurrencyMapper.GetFlagCode(code)));
    }
}
