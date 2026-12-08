using xRate.Core.Models;
using xRate.Core.Text;
using xRate.Presentation.Palette.Details;
using xRate.Presentation.Palette.Search;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;
using static xRate.Presentation.Tests.Palette.Results.ResultFixtures;

namespace xRate.Presentation.Tests.Palette.Details;

public class PaletteFreshnessTests
{
    private static readonly ISyncTexts Texts = Context().Texts.Sync;

    private static ConversionResult Sync(int ageMinutes = 10, SyncStatus status = SyncStatus.Ok) =>
        Result(new PaletteRatePair(Eur, Usd), 1.1, ageMinutes, status);

    [Fact]
    public void Describe_RatesDateAndAge()
    {
        string text = PaletteFreshness.Describe(Sync(), NowUtc, Today, En, Texts);

        Assert.Contains("10 min", text, StringComparison.Ordinal);
        Assert.Contains(Texts.Separator.Trim(), text, StringComparison.Ordinal);
    }

    [Fact]
    public void Describe_IdentityOrNull_IsEmpty()
    {
        Assert.Empty(PaletteFreshness.Describe(null, NowUtc, Today, En, Texts));
        Assert.Empty(PaletteFreshness.Describe(new ConversionResult { Source = RateSource.Identity }, NowUtc, Today, En, Texts));
    }

    [Fact]
    public void WarningOf_FreshIsNull_StaleOfflineFailedAreNamed()
    {
        Assert.Null(PaletteFreshness.WarningOf(Sync(), NowUtc, Texts, "Out of date"));
        Assert.Equal("Out of date", PaletteFreshness.WarningOf(Sync(180), NowUtc, Texts, "Out of date"));
        Assert.Equal("Offline", PaletteFreshness.WarningOf(Sync(status: SyncStatus.Offline), NowUtc, Texts, "Out of date"));
        Assert.Equal("Update failed", PaletteFreshness.WarningOf(Sync(status: SyncStatus.Error), NowUtc, Texts, "Out of date"));
    }
}
