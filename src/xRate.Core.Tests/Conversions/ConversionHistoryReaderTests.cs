using xRate.Core.Conversions;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Conversions;

/// <summary><see cref="ConversionHistoryReader"/> (Lot E, E3) : lecture seule, relue à chaque appel.</summary>
public sealed class ConversionHistoryReaderTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    private string FilePath => _temp.File("conversions.json");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public void MissingFile_IsEmpty_AndNothingCreated()
    {
        string folder = _temp.File("missing");
        var reader = new ConversionHistoryReader(Path.Combine(folder, "conversions.json"));

        Assert.Empty(reader.Read());
        Assert.False(Directory.Exists(folder));
    }

    [Fact]
    public async Task ReadsTheFileOnEveryCall()
    {
        var reader = new ConversionHistoryReader(FilePath);
        Assert.Empty(reader.Read());

        await File.WriteAllTextAsync(FilePath, """
            {"version":1,"items":[
              {"atUtc":"2026-12-01T10:00:00+00:00","expression":"1","from":"USD","to":"EUR","amount":1,"result":0.92,"rate":0.92,"origin":"Board"}
            ]}
            """, Ct);

        var record = Assert.Single(reader.Read());
        Assert.Equal("USD", record.From);
    }

    [Fact]
    public async Task CorruptedFile_IsEmpty_AndLeftUntouched()
    {
        await File.WriteAllTextAsync(FilePath, "not json", Ct);

        Assert.Empty(new ConversionHistoryReader(FilePath).Read());

        Assert.Equal("not json", await File.ReadAllTextAsync(FilePath, Ct));
        Assert.Single(Directory.EnumerateFileSystemEntries(_temp.Path));
    }
}
