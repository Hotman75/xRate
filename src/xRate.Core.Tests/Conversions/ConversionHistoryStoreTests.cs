using xRate.Core.Conversions;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Conversions;

/// <summary>Phase 7b, T7 : historique des conversions dans conversions.json.</summary>
public sealed class ConversionHistoryStoreTests : IDisposable
{
    private static readonly DateTimeOffset At = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    private readonly TempDirectory _temp = new();
    private bool _keep = true;

    public void Dispose() => _temp.Dispose();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private string FilePath => _temp.File("conversions.json");

    private ConversionHistoryStore Create(string? path = null) => new(path ?? FilePath, () => _keep);

    private static ConversionRecord Record(double amount, int minute = 0, DateOnly? asOf = null) =>
        new(At.AddMinutes(minute), $"{amount} usd to eur", "USD", "EUR", amount, amount * 0.92, 0.92, asOf, null, ConversionOrigin.Board);

    [Fact]
    public async Task Add_StoresNewestFirst_AndPersists()
    {
        var store = Create();
        Assert.True(await store.AddAsync(Record(1), Ct));
        Assert.True(await store.AddAsync(Record(2, 1, new DateOnly(2024, 3, 1)), Ct));

        Assert.Equal([2.0, 1.0], store.Items.Select(r => r.Amount));
        Assert.True(File.Exists(FilePath));

        var reloaded = Create().Items;
        Assert.Equal(store.Items, reloaded);
        Assert.Equal(new DateOnly(2024, 3, 1), reloaded[0].AsOf);
    }

    [Fact]
    public async Task ConsecutiveDuplicate_IsIgnored_EvenAtAnotherTime()
    {
        var store = Create();
        await store.AddAsync(Record(1), Ct);

        Assert.False(await store.AddAsync(Record(1, minute: 5), Ct));
        Assert.Single(store.Items);

        await store.AddAsync(Record(2), Ct);
        Assert.True(await store.AddAsync(Record(1, minute: 9), Ct)); // not consecutive any more
        Assert.Equal(3, store.Items.Count);
    }

    [Fact]
    public async Task Cap_KeepsTheNewest200()
    {
        var store = Create();
        for (int i = 0; i < IConversionHistory.MaxItems + 5; i++) await store.AddAsync(Record(i, i), Ct);

        Assert.Equal(IConversionHistory.MaxItems, store.Items.Count);
        Assert.Equal(204, store.Items[0].Amount);
        Assert.Equal(5, store.Items[^1].Amount);
        Assert.Equal(IConversionHistory.MaxItems, Create().Items.Count);
    }

    [Fact]
    public async Task HistoryOff_WritesNothing()
    {
        _keep = false;
        var store = Create();
        int changes = 0;
        store.Changed += (_, _) => changes++;

        Assert.False(await store.AddAsync(Record(1), Ct));

        Assert.Empty(store.Items);
        Assert.False(File.Exists(FilePath));
        Assert.Equal(0, changes);
    }

    [Fact]
    public async Task HistoryOff_StillAllowsRemoveAndClear()
    {
        var store = Create();
        await store.AddAsync(Record(1), Ct);
        await store.AddAsync(Record(2), Ct);
        _keep = false;

        Assert.True(await store.RemoveAsync(store.Items[0], Ct));
        await store.ClearAsync(Ct);

        Assert.Empty(store.Items);
        Assert.Empty(Create().Items);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{\"version\":1,\"items\":[{\"from\":")]
    [InlineData("[1,2,3]")]
    [InlineData("")]
    public async Task CorruptedFile_GivesAnEmptyList_ThenIsReplaced(string content)
    {
        await File.WriteAllTextAsync(FilePath, content, Ct);
        var store = Create();

        Assert.Empty(store.Items);
        Assert.True(await store.AddAsync(Record(1), Ct));
        Assert.Single(Create().Items);
    }

    [Fact]
    public async Task InvalidEntries_AreSkipped()
    {
        await File.WriteAllTextAsync(FilePath, """
            {"version":1,"items":[
              {"atUtc":"2026-12-01T10:00:00+00:00","expression":"1","from":"USD","to":"EUR","amount":1,"result":0.92,"rate":0.92,"origin":"Board"},
              null,
              {"atUtc":"2026-12-01T10:00:00+00:00","expression":"2","from":"","to":"EUR","amount":2,"result":1.84,"rate":0.92,"origin":"Board"},
              {"atUtc":"2026-12-01T10:00:00+00:00","expression":"3","from":"USD","to":"EUR","amount":3,"result":2.76,"rate":0.92,"origin":"Clipboard"}
            ]}
            """, Ct);

        var items = Create().Items;

        Assert.Equal(["1", "3"], items.Select(r => r.Expression));
        Assert.Equal(ConversionOrigin.Clipboard, items[1].Origin);
    }

    [Fact]
    public async Task MissingFolder_IsCreatedOnFirstWrite()
    {
        string path = Path.Combine(_temp.Path, "sub", "conversions.json");
        var store = Create(path);

        Assert.Empty(store.Items);
        await store.AddAsync(Record(1), Ct);
        Assert.True(File.Exists(path));
    }

    [Fact]
    public async Task Changed_IsRaisedOnEveryEffectiveChange()
    {
        var store = Create();
        int changes = 0;
        store.Changed += (_, _) => changes++;

        await store.AddAsync(Record(1), Ct);           // 1
        await store.AddAsync(Record(1), Ct);           // duplicate: none
        await store.RemoveAsync(Record(99), Ct);       // absent: none
        await store.RemoveAsync(store.Items[0], Ct);   // 2
        await store.ClearAsync(Ct);                    // already empty: none
        await store.AddAsync(Record(2), Ct);           // 3
        await store.ClearAsync(Ct);                    // 4

        Assert.Equal(4, changes);
    }

    [Fact]
    public async Task ConcurrentAdds_AreAllKept()
    {
        var store = Create();
        await Task.WhenAll(Enumerable.Range(0, 20).Select(i => store.AddAsync(Record(i, i), Ct)));

        Assert.Equal(20, store.Items.Count);
        Assert.Equal(20, Create().Items.Count);
    }

    [Fact]
    public void Constructor_ValidatesArguments()
    {
        Assert.ThrowsAny<ArgumentException>(() => new ConversionHistoryStore("", () => true));
        Assert.Throws<ArgumentNullException>(() => new ConversionHistoryStore(FilePath, null!));
    }
}
