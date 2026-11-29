namespace xRate.Core.Tests.TestUtilities;

/// <summary>
/// Dossier temporaire unique, supprimé à la fin du test : les tests ne touchent jamais
/// au vrai dossier de données de l'application.
/// </summary>
internal sealed class TempDirectory : IDisposable
{
    public string Path { get; }

    public TempDirectory()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "xRate.Core.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string File(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
            // Nettoyage best effort.
        }
    }
}
