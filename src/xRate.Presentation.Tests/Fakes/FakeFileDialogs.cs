using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>Boîtes de dialogue de fichiers en mémoire : enregistrements reçus, fichier à « ouvrir », annulation.</summary>
internal sealed class FakeFileDialogs : IFileDialogs
{
    /// <summary>Fichiers enregistrés (nom proposé, extension, contenu).</summary>
    public List<(string Name, string Ext, string Content)> Saved { get; } = [];

    /// <summary>Résultat de <see cref="SaveTextAsync"/> (false : annulé ou échec).</summary>
    public bool SaveResult { get; set; } = true;

    /// <summary>Contenu renvoyé par <see cref="OpenTextAsync"/> (null : annulé ou illisible).</summary>
    public string? OpenContent { get; set; }

    /// <summary>Extensions demandées à l'ouverture.</summary>
    public List<string> OpenRequests { get; } = [];

    /// <summary>Exception levée par <see cref="SaveTextAsync"/> ; null = pas d'échec.</summary>
    public Exception? SaveFailure { get; set; }

    /// <summary>Exception levée par <see cref="OpenTextAsync"/> ; null = pas d'échec.</summary>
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
