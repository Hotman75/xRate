using System.Text;

namespace xRate.Core.Helpers;

/// <summary>
/// Lecture / écriture sûres de fichiers partagés entre plusieurs process (app + extension).
/// Écriture : fichier temporaire dans le même dossier puis remplacement atomique.
/// Les IOException (fichier verrouillé par l'autre process) sont retentées quelques fois.
/// </summary>
internal static class AtomicFile
{
    private const int MaxAttempts = 5;
    private const int RetryDelayMs = 40;
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    private const string TempPattern = ".*.tmp";
    private static readonly TimeSpan StaleTempAge = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Écrit <paramref name="content"/> dans <paramref name="path"/> de façon atomique.
    /// Renvoie la date de modification (UTC) du fichier écrit, relevée sur le fichier temporaire
    /// juste avant le renommage (qui la conserve), ou null si le remplacement a échoué après
    /// plusieurs tentatives (sans lever d'IOException).
    /// </summary>
    public static Task<DateTime?> WriteAllTextAsync(string path, string content) =>
        WriteAllTextAsync(path, content, static delay => Task.Delay(delay));

    /// <summary>
    /// <see cref="WriteAllTextAsync(string, string)"/> avec l'attente entre deux remplacements injectable
    /// (<see cref="Task.Delay(TimeSpan)"/> en production) : les tests y relâchent un verrou de façon déterministe.
    /// </summary>
    internal static async Task<DateTime?> WriteAllTextAsync(string path, string content, Func<TimeSpan, Task> retryWait)
    {
        ArgumentNullException.ThrowIfNull(retryWait);
        string directory = Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".";
        string tempPath = Path.Combine(directory, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");

        try
        {
            await File.WriteAllTextAsync(tempPath, content, Utf8NoBom).ConfigureAwait(false);

            for (int attempt = 1; attempt <= MaxAttempts; attempt++)
            {
                try
                {
                    DateTime stampUtc = File.GetLastWriteTimeUtc(tempPath);
                    File.Move(tempPath, path, overwrite: true);
                    return stampUtc;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    if (attempt == MaxAttempts)
                    {
                        System.Diagnostics.Debug.WriteLine($"AtomicFile: unable to replace '{path}': {ex.Message}");
                        return null;
                    }
                    await retryWait(TimeSpan.FromMilliseconds(RetryDelayMs * attempt)).ConfigureAwait(false);
                }
            }
            return null;
        }
        finally
        {
            TryDelete(tempPath);
        }
    }

    /// <summary>
    /// Lit tout le texte du fichier en tolérant un remplacement concurrent par l'autre process.
    /// Renvoie false si le fichier n'existe pas ou reste illisible après plusieurs tentatives.
    /// </summary>
    public static bool TryReadAllText(string path, out string content)
    {
        content = string.Empty;

        for (int attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            try
            {
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete);
                using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
                content = reader.ReadToEnd();
                return true;
            }
            catch (FileNotFoundException) { return false; }
            catch (DirectoryNotFoundException) { return false; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (attempt == MaxAttempts)
                {
                    System.Diagnostics.Debug.WriteLine($"AtomicFile: unable to read '{path}': {ex.Message}");
                    return false;
                }
                Thread.Sleep(RetryDelayMs * attempt);
            }
        }
        return false;
    }

    /// <summary>
    /// Supprime les fichiers temporaires orphelins (.*.tmp) laissés dans <paramref name="directory"/>
    /// depuis plus de 5 minutes (process interrompu pendant une écriture). Ne lève jamais d'exception.
    /// </summary>
    public static void CleanupStaleTempFiles(string directory)
    {
        try
        {
            if (!Directory.Exists(directory)) return;

            DateTime threshold = DateTime.UtcNow - StaleTempAge;
            foreach (var file in Directory.EnumerateFiles(directory, TempPattern))
            {
                try
                {
                    string name = Path.GetFileName(file);
                    if (!name.StartsWith('.') || !name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)) continue;
                    if (File.GetLastWriteTimeUtc(file) < threshold) File.Delete(file);
                }
                catch
                {
                    // Fichier en cours d'utilisation ou déjà supprimé : on passe au suivant.
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"AtomicFile: temp cleanup failed: {ex.Message}");
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch
        {
            // Fichier temporaire orphelin : sans gravité.
        }
    }
}
