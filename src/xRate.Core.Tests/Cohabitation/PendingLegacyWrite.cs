using System.Text;

namespace xRate.Core.Tests.Cohabitation;

/// <summary>
/// Écriture non atomique de l'ancienne extension figée à mi-chemin : le fichier a été tronqué (<c>FileMode.Create</c>)
/// et seuls les premiers octets sont sur disque, la poignée reste ouverte (partage lecture seule, comme
/// <c>File.WriteAllTextAsync</c>). <see cref="Complete"/> écrit la suite ; <see cref="Dispose"/> sans <see cref="Complete"/>
/// simule un process tué : le fichier reste tronqué.
/// </summary>
internal sealed class PendingLegacyWrite : IDisposable
{
    private readonly FileStream _stream;
    private readonly byte[] _rest;
    private int _completed;

    internal PendingLegacyWrite(string path, string content, int writtenBytes)
    {
        byte[] all = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(content);
        writtenBytes = Math.Clamp(writtenBytes, 0, all.Length);
        _rest = all[writtenBytes..];

        _stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read);
        _stream.Write(all, 0, writtenBytes);
        _stream.Flush(flushToDisk: true);
    }

    /// <summary>Écrit le reste du contenu et ferme le fichier (idempotent).</summary>
    public void Complete()
    {
        if (Interlocked.Exchange(ref _completed, 1) == 1) return;
        _stream.Write(_rest);
        _stream.Dispose();
    }

    public void Dispose()
    {
        Interlocked.Exchange(ref _completed, 1);
        _stream.Dispose();
    }
}
