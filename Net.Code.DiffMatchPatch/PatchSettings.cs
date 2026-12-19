namespace Net.Code.DiffMatchPatch;

/// <summary>
/// How <see cref="PatchList.Apply"/> treats large deletions and context (the original's <c>Patch_DeleteThreshold</c>
/// and <c>Patch_Margin</c>). <see cref="PatchList.Apply"/> validates the values.
/// </summary>
/// <param name="PatchDeleteThreshold">
/// When deleting a large block of text (over ~64 characters), how close
/// the contents have to be to the expected contents, from 0 (perfection) to 1 (very loose).
/// <see cref="MatchSettings.MatchThreshold"/> controls how closely the end points of a delete need to match.
/// </param>
/// <param name="PatchMargin">
/// The number of characters of context around each change, as used to make the patches. Must not be negative,
/// and for <see cref="PatchList.Apply"/> less than 16 (half the 32-bit width of the fuzzy match).
/// </param>
public readonly record struct PatchSettings(float PatchDeleteThreshold, int PatchMargin)
{
    /// <summary>The original's defaults: a delete threshold of 0.5 and a margin of 4.</summary>
    public static PatchSettings Default { get; } = new PatchSettings(0.5f, 4);
}
