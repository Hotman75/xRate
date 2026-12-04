namespace xRate.Presentation.Board;

/// <summary>State of a pair of <see cref="DatedRatesSession"/>.</summary>
internal enum DatedEntryState
{
    /// <summary>Not loaded yet.</summary>
    Loading,

    /// <summary>Dated rate available.</summary>
    Loaded,

    /// <summary>No rate published in the date window.</summary>
    Missing,
}
