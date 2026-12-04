using xRate.Core.Helpers;

namespace xRate.Core.Tests.Helpers;

/// <summary>Revue phase 11 : lecture publique (extension) d'un fichier partagé, avec les reprises d'AtomicFile.</summary>
public sealed class SharedFileReaderTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "xRateSharedReader_" + Guid.NewGuid().ToString("N"));

    public SharedFileReaderTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
    }

    [Fact]
    public void ReadsTheText_EvenWhileAnotherProcessHoldsItOpenForWriting()
    {
        string path = Path.Combine(_dir, "preferences.json");
        File.WriteAllText(path, "{\"LanguageOverride\":\"fr-FR\"}");
        using var writer = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete);

        Assert.True(SharedFileReader.TryReadAllText(path, out string content));
        Assert.Equal("{\"LanguageOverride\":\"fr-FR\"}", content);
    }

    [Fact]
    public void MissingFile_ReturnsFalse()
    {
        Assert.False(SharedFileReader.TryReadAllText(Path.Combine(_dir, "missing.json"), out string content));
        Assert.Empty(content);
    }
}
