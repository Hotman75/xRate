using xRate.Core.Alerts;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Alerts;

/// <summary>
/// <see cref="AlertListReader"/> (Lot E, E7) : lecture seule pour l'extension ; contrairement à
/// <see cref="AlertStore.LoadAsync"/>, un fichier corrompu n'est jamais déplacé en .bak.
/// </summary>
public sealed class AlertListReaderTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    private string FilePath => _temp.File("alerts.json");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public void MissingFile_IsEmpty_AndNothingCreated()
    {
        Assert.Empty(new AlertListReader(FilePath).Read());
        Assert.Empty(Directory.EnumerateFileSystemEntries(_temp.Path));
    }

    [Fact]
    public async Task ValidFile_IsSanitizedLikeTheStore()
    {
        await File.WriteAllTextAsync(FilePath, """
            {
              "version": 1,
              "alerts": [
                { "id": "00000000-0000-0000-0000-00000000000a", "base": "eur", "quote": "usd", "direction": "Above", "threshold": 1.1, "isEnabled": true, "rearm": true },
                { "id": "00000000-0000-0000-0000-00000000000b", "base": "EUR", "quote": "EUR", "direction": "Above", "threshold": 1.1, "isEnabled": true, "rearm": true },
                null
              ]
            }
            """, Ct);

        var alert = Assert.Single(new AlertListReader(FilePath).Read());
        Assert.Equal("EUR", alert.Base);
        Assert.Equal("USD", alert.Quote);
    }

    [Theory]
    [InlineData("garbage")]
    [InlineData("{ \"version\": 1, \"alerts\": [")]
    [InlineData("")]
    public async Task CorruptedFile_IsEmpty_LeftUntouched_NoBackup(string content)
    {
        await File.WriteAllTextAsync(FilePath, content, Ct);

        Assert.Empty(new AlertListReader(FilePath).Read());

        Assert.Equal(content, await File.ReadAllTextAsync(FilePath, Ct));
        Assert.Equal([FilePath], Directory.EnumerateFileSystemEntries(_temp.Path));
    }
}
