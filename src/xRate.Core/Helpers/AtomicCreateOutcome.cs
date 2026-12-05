namespace xRate.Core.Helpers;

/// <summary>Outcome of <see cref="AtomicFile.CreateNewAsync(string, string)"/>.</summary>
internal enum AtomicCreateOutcome
{
    /// <summary>The file did not exist and now holds the content.</summary>
    Created,

    /// <summary>The file already existed (possibly created by another process meanwhile): left untouched.</summary>
    AlreadyExists,

    /// <summary>The file could not be created (I/O error, access denied); nothing was written.</summary>
    Failed
}
