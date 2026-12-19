namespace Net.Code.DiffMatchPatch;

/// <summary>
/// Why a patch, or one fragment of it, was not applied by <see cref="PatchList.Apply"/>.
/// </summary>
public enum PatchFailureReason
{
    /// <summary>Nothing failed.</summary>
    None,

    /// <summary>No location scored within <see cref="MatchSettings.MatchThreshold"/>.</summary>
    NoMatch,

    /// <summary>
    /// The two ends of a large deletion were found, but the text between them differs from the expected text by
    /// more than <see cref="PatchSettings.PatchDeleteThreshold"/>.
    /// </summary>
    ContentMismatch,
}
