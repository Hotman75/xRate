using System.Text;

namespace xRate.Core.Tests.Cohabitation;

/// <summary>
/// Non-atomic write of the old extension frozen halfway: the file was truncated (<c>FileMode.Create</c>)
/// and only the first bytes are on disk, the handle stays open (read-only sharing, like
/// <c>File.WriteAllTextAsync</c>). <see cref="Complete"/> writes the rest; <see cref="Dispose"/> without <see cref="Complete"/>
/// simulates a killed process: the file stays truncated.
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

    /// <summary>Writes the rest of the content and closes the file (idempotent).</summary>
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
