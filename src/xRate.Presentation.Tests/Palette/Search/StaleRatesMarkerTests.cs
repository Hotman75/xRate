using xRate.Core.Models;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Search;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette.Search;

/// <summary>
/// <see cref="StaleRatesMarker"/>: the first sync-info row of a result shown from a stale cache gets the
/// "Cached … · updating…" tag; nothing else changes.
/// </summary>
public class StaleRatesMarkerTests
{
    private static readonly DateTime Now = new(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);

    private static ConversionResult Result(DateTime? fetchedAtUtc, RateSource source = RateSource.Cache) => new()
    {
        Rates = [new RateResponse()],
        Source = source,
        FetchedAtUtc = fetchedAtUtc,
        Status = SyncStatus.Ok,
    };

    private static PaletteRow Row(PaletteRowKind kind, bool withSync, params string[] tags) =>
        new(kind, "100 USD", "subtitle", null, new PaletteAction(PaletteActionKind.CopyText, "Copy", "x"), [], PaletteTag.From(tags), WithSyncInfo: withSync);

    private static readonly IReadOnlyList<PaletteRow> Rows =
    [
        Row(PaletteRowKind.Result, withSync: false, "Fee 2%"),
        Row(PaletteRowKind.Rate, withSync: true, "Fee 2%"),
        Row(PaletteRowKind.Rate, withSync: true),
    ];

    [Fact]
    public void StaleSync_TagsTheFirstSyncRowOnly_KeepingItsTags()
    {
        var marked = StaleRatesMarker.Apply(Rows, Result(Now.AddHours(-3)), Now, Context());

        Assert.Equal(["Fee 2%"], marked[0].Tags);
        Assert.Equal(["Fee 2%", "Cached 3 h ago · updating…"], marked[1].Tags.Select(t => t.Text));
        Assert.Equal(PaletteTagTone.Warning, marked[1].Tags[^1].Tone);
        Assert.Empty(marked[2].Tags);
        Assert.Equal(Rows[1] with { Tags = marked[1].Tags }, marked[1]);
    }

    [Fact]
    public void FreshSync_RowsReturnedAsIs()
    {
        Assert.Same(Rows, StaleRatesMarker.Apply(Rows, Result(Now.AddMinutes(-10)), Now, Context()));
    }

    [Fact]
    public void NoSync_UnknownAge_OrIdentity_RowsReturnedAsIs()
    {
        Assert.Same(Rows, StaleRatesMarker.Apply(Rows, null, Now, Context()));
        Assert.Same(Rows, StaleRatesMarker.Apply(Rows, Result(null), Now, Context()));
        Assert.Same(Rows, StaleRatesMarker.Apply(Rows, Result(Now.AddHours(-3), RateSource.Identity), Now, Context()));
    }

    [Fact]
    public void NoSyncRow_NothingTagged()
    {
        IReadOnlyList<PaletteRow> rows = [Row(PaletteRowKind.Result, withSync: false)];

        var marked = StaleRatesMarker.Apply(rows, Result(Now.AddHours(-3)), Now, Context());

        Assert.Empty(marked[0].Tags);
    }

    [Fact]
    public void TagOf_JustPastTheHour_IsStale()
    {
        Assert.Null(StaleRatesMarker.TagOf(Result(Now.AddMinutes(-59)), Now, Context()));
        Assert.Equal("Cached 1 h ago · updating…", StaleRatesMarker.TagOf(Result(Now.AddMinutes(-61)), Now, Context()));
    }
}
