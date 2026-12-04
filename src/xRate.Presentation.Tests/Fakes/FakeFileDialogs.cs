using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>In-memory file dialogs: saves received, file to "open", cancellation.</summary>
internal sealed class FakeFileDialogs : IFileDialogs
{
    /// <summary>Files saved (suggested name, extension, content).</summary>
    public List<(string Name, string Ext, string Content)> Saved { get; } = [];

    /// <summary>Result of <see cref="SaveTextAsync"/> (false: cancelled or failed).</summary>
    public bool SaveResult { get; set; } = true;

    /// <summary>Content returned by <see cref="OpenTextAsync"/> (null: cancelled or unreadable).</summary>
    public string? OpenContent { get; set; }

    /// <summary>Extensions requested on open.</summary>
    public List<string> OpenRequests { get; } = [];

    /// <summary>Exception thrown by <see cref="SaveTextAsync"/>; null = no failure.</summary>
    public Exception? SaveFailure { get; set; }

    /// <summary>Exception thrown by <see cref="OpenTextAsync"/>; null = no failure.</summary>
    public Exception? OpenFailure { get; set; }

    public Task<bool> SaveTextAsync(string name, string ext, string content)
    {
        if (SaveFailure is { } failure) return Task.FromException<bool>(failure);
        if (SaveResult) Saved.Add((name, ext, content));
        return Task.FromResult(SaveResult);
    }

    public Task<string?> OpenTextAsync(string ext)
    {
        OpenRequests.Add(ext);
        if (OpenFailure is { } failure) return Task.FromException<string?>(failure);
        return Task.FromResult(OpenContent);
    }
}
