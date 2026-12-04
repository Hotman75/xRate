using xRate.Core.Helpers;
using xRate.Core.Settings;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Cohabitation;

/// <summary>
/// Phase 10.5 : <see cref="AtomicFile"/> sous contention. Écrivains v2 concurrents (jamais de JSON invalide visible,
/// aucun temporaire orphelin), écrivains mêlés à l'ancienne extension non atomique (état final valide), et lecteur qui
/// tient le fichier ouvert : avec ou sans FILE_SHARE_DELETE (lecteur v2 ou v1 <c>File.ReadAllText</c>), le remplacement
/// échoue tant que la poignée est ouverte ; relâchée pendant les essais, l'écriture passe ; tenue au-delà (~400 ms),
/// elle est abandonnée sans erreur (risque 2 du lot 0, comportement figé ici).
/// </summary>
public sealed class AtomicFileContentionTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    private string SettingsPath => _temp.File("settings.json");

    private static readonly string[] Codes = ["GBP", "JPY", "CHF", "CAD", "AUD", "USD"];

    private static string Settings(int writer, int i) =>
        LegacyExtensionSimulator.SerializeSettings(Codes[writer % Codes.Length], Codes[i % Codes.Length]);

    private string[] OrphanTemps() => Directory.GetFiles(_temp.Path, ".*.tmp");

    [Fact]
    public async Task ConcurrentV2Writers_ReadersNeverSeeInvalidJson_NoOrphanTemp()
    {
        const int writers = 4;
        const int iterations = 100;
        await AtomicFile.WriteAllTextAsync(SettingsPath, Settings(0, 0));
        var ct = TestContext.Current.CancellationToken;
        using var stop = new CancellationTokenSource();

        var writerTasks = Enumerable.Range(0, writers).Select(w => Task.Run(async () =>
        {
            for (int i = 0; i < iterations; i++)
                await AtomicFile.WriteAllTextAsync(SettingsPath, Settings(w, i));
        }, ct)).ToArray();

        int reads = 0;
        var invalid = new List<string>();
        var reader = Task.Run(() =>
        {
            while (!stop.IsCancellationRequested)
            {
                if (!AtomicFile.TryReadAllText(SettingsPath, out var json)) continue;
                reads++;
                if (!LegacySettingsReader.TryParse(json, out _)) lock (invalid) invalid.Add(json);
            }
        }, ct);

        await Task.WhenAll(writerTasks);
        stop.Cancel();
        await reader;

        Assert.True(reads > 0);
        Assert.Empty(invalid);
        Assert.True(AtomicFile.TryReadAllText(SettingsPath, out var final));
        Assert.True(LegacySettingsReader.TryParse(final, out _));
        Assert.Empty(OrphanTemps());
    }

    [Fact]
    public async Task V2WritersMixedWithLegacyWriter_FinalFileValid_NoOrphanTemp()
    {
        const int iterations = 100;
        await AtomicFile.WriteAllTextAsync(SettingsPath, Settings(0, 0));
        var ct = TestContext.Current.CancellationToken;

        var v2 = Enumerable.Range(0, 2).Select(w => Task.Run(async () =>
        {
            for (int i = 0; i < iterations; i++)
                await AtomicFile.WriteAllTextAsync(SettingsPath, Settings(w, i));
        }, ct));
        var legacy = Task.Run(async () =>
        {
            for (int i = 0; i < iterations; i++)
                await LegacyExtensionSimulator.SaveSettingsAsync(SettingsPath, Codes[i % Codes.Length], "EUR");
        }, ct);

        var all = Task.WhenAll([.. v2, legacy]);
        await all;

        Assert.Null(all.Exception);
        Assert.True(AtomicFile.TryReadAllText(SettingsPath, out var final));
        Assert.True(LegacySettingsReader.TryParse(final, out _), $"invalid final content: '{final}'");
        Assert.Empty(OrphanTemps());
    }

    [Fact]
    public async Task ReaderWithShareDelete_HeldThroughRetries_WriteAlsoGivesUpSilently()
    {
        // Observed and frozen: File.Move(overwrite) (MoveFileEx, without POSIX semantics) cannot replace a file that
        // is still open, even with FILE_SHARE_DELETE (v2 reader sharing). v2 reads are short, so the retries cover them;
        // only a handle held for the whole retry window loses the write, whatever the reader version.
        await AtomicFile.WriteAllTextAsync(SettingsPath, Settings(0, 0));

        DateTime? stamp = DateTime.MinValue;
        Exception? error;
        // Same sharing as AtomicFile.TryReadAllText (v2 reader).
        using (new FileStream(SettingsPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        {
            error = await Record.ExceptionAsync(async () => stamp = await AtomicFile.WriteAllTextAsync(SettingsPath, Settings(1, 1)));
        }

        Assert.Null(error);
        Assert.Null(stamp);
        Assert.Equal(Settings(0, 0), File.ReadAllText(SettingsPath));
        Assert.Empty(OrphanTemps());
    }

    [Fact]
    public async Task ReaderWithShareDelete_ReleasedWithinRetries_WriteSucceeds()
    {
        await AtomicFile.WriteAllTextAsync(SettingsPath, Settings(0, 0));
        var held = new FileStream(SettingsPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        int waits = 0;

        // Deterministic: the reader releases the file during the first wait between two replacements (no timing margin).
        var stamp = await AtomicFile.WriteAllTextAsync(SettingsPath, Settings(1, 1), _ =>
        {
            waits++;
            held.Dispose();
            return Task.CompletedTask;
        });

        Assert.Equal(1, waits);
        Assert.NotNull(stamp);
        Assert.Equal(Settings(1, 1), File.ReadAllText(SettingsPath));
        Assert.Empty(OrphanTemps());
    }

    [Fact]
    public async Task ReaderWithoutShareDelete_HeldThroughRetries_WriteGivesUpSilently()
    {
        // Lot 0 risk (2), frozen: a v1 reader (File.ReadAllText, FileShare.Read) holding the file for the whole retry
        // window (5 attempts, ~400 ms) makes the write return null, without exception; the old content stays.
        await AtomicFile.WriteAllTextAsync(SettingsPath, Settings(0, 0));

        DateTime? stamp = DateTime.MinValue;
        Exception? error;
        using (LegacyExtensionSimulator.OpenForReadLikeV1(SettingsPath))
        {
            error = await Record.ExceptionAsync(async () => stamp = await AtomicFile.WriteAllTextAsync(SettingsPath, Settings(1, 1)));
        }

        Assert.Null(error);
        Assert.Null(stamp);
        Assert.Equal(Settings(0, 0), File.ReadAllText(SettingsPath));
        Assert.Empty(OrphanTemps());
    }

    [Fact]
    public async Task ReaderWithoutShareDelete_ReleasedWithinRetries_WriteSucceeds()
    {
        await AtomicFile.WriteAllTextAsync(SettingsPath, Settings(0, 0));
        var held = LegacyExtensionSimulator.OpenForReadLikeV1(SettingsPath);
        int waits = 0;

        // Deterministic: the v1 reader releases the file during the first wait between two replacements.
        var stamp = await AtomicFile.WriteAllTextAsync(SettingsPath, Settings(1, 1), _ =>
        {
            waits++;
            held.Dispose();
            return Task.CompletedTask;
        });

        Assert.Equal(1, waits);
        Assert.NotNull(stamp);
        Assert.Equal(Settings(1, 1), File.ReadAllText(SettingsPath));
        Assert.Empty(OrphanTemps());
    }
}
