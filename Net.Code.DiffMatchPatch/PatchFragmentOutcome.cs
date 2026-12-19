namespace Net.Code.DiffMatchPatch;

/// <summary>
/// The outcome of one fragment of a patch in <see cref="PatchList.Apply"/>. A patch whose expected text is longer
/// than the 32 characters the fuzzy match can handle is split into fragments; any other patch is one fragment.
/// All positions are zero-based UTF-16 offsets and never include the padding <see cref="PatchList.Apply"/> adds internally.
/// </summary>
public sealed record PatchFragmentOutcome
{
    internal PatchFragmentOutcome(
        PatchApplyStatus status, PatchFailureReason failureReason, int expectedStart, int? actualStart,
        double? matchScore, int? editDistance, int? resultStart, int? resultLength)
    {
        Status = status;
        FailureReason = failureReason;
        ExpectedStart = expectedStart;
        ActualStart = actualStart;
        MatchScore = matchScore;
        EditDistance = editDistance;
        ResultStart = resultStart;
        ResultLength = resultLength;
    }

    /// <summary><see cref="PatchApplyStatus.Exact"/>, <see cref="PatchApplyStatus.Fuzzy"/> or <see cref="PatchApplyStatus.Failed"/>.</summary>
    public PatchApplyStatus Status { get; }

    /// <summary>Why the fragment failed; <see cref="PatchFailureReason.None"/> when it applied.</summary>
    public PatchFailureReason FailureReason { get; }

    /// <summary>
    /// Where the fragment's expected text was expected: its position in the patch plus the drift of the fragments
    /// applied before it. An offset in the working text (the input with the earlier patches applied).
    /// </summary>
    public int ExpectedStart { get; }

    /// <summary>
    /// Where the fragment's expected text was found in the working text: where it occurs for an exact fragment,
    /// where the match maps its start for a fuzzy one. <see langword="null"/> when the fragment failed.
    /// </summary>
    public int? ActualStart { get; }

    /// <summary><see cref="ActualStart"/> minus <see cref="ExpectedStart"/>; <see langword="null"/> when the fragment failed.</summary>
    public int? Drift => ActualStart - ExpectedStart;

    /// <summary>
    /// The Bitap score of the chosen location: 0.0 is an exact match at the expected location, higher is worse,
    /// never above <see cref="MatchSettings.MatchThreshold"/>. For a large deletion, whose ends are matched
    /// separately, the higher of the two. <see langword="null"/> when the fragment failed.
    /// </summary>
    public double? MatchScore { get; }

    /// <summary>
    /// 0 for an exact fragment; for a fuzzy one, the Levenshtein distance of the diff used to place the edits,
    /// between the fragment's text and the window of the same length at the match location. That diff can count
    /// padding and characters of the window outside the true match, so it is not a minimal alignment.
    /// <see langword="null"/> when the fragment failed.
    /// </summary>
    public int? EditDistance { get; }

    /// <summary>
    /// The start of the range of the final text that the matched text became, adjusted for the edits made after it.
    /// <see langword="null"/> when the fragment failed.
    /// </summary>
    public int? ResultStart { get; }

    /// <summary>The length of the range that starts at <see cref="ResultStart"/>; <see langword="null"/> when the fragment failed.</summary>
    public int? ResultLength { get; }
}
