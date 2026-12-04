namespace xRate.Presentation.Abstractions;

/// <summary><see cref="IFileDialogs"/> that never opens a picker: always cancelled (demo mode, tests).</summary>
public sealed class NullFileDialogs : IFileDialogs
{
    public static NullFileDialogs Instance { get; } = new();

    public Task<bool> SaveTextAsync(string name, string ext, string content) => Task.FromResult(false);

    public Task<string?> OpenTextAsync(string ext) => Task.FromResult<string?>(null);
}
