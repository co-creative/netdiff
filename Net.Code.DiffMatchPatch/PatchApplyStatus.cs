namespace Net.Code.DiffMatchPatch;

/// <summary>
/// How a patch, or one fragment of it, was applied by <see cref="PatchList.Apply"/>.
/// </summary>
public enum PatchApplyStatus
{
    /// <summary>
    /// Every fragment applied, and the text the patch expects (its context and deletions, without the padding
    /// <see cref="PatchList.Apply"/> adds internally) was found verbatim. It may have been found away from the
    /// expected location; see <see cref="PatchOutcome.Drift"/>.
    /// </summary>
    Exact,

    /// <summary>Every fragment applied, and at least one was applied to text that differs from the expected text.</summary>
    Fuzzy,

    /// <summary>
    /// The patch was split into fragments, because its expected text is longer than the 32 characters the fuzzy
    /// match can handle, and some, but not all, fragments applied. Never the status of a fragment.
    /// </summary>
    Partial,

    /// <summary>Nothing of the patch (or fragment) was applied.</summary>
    Failed,
}
