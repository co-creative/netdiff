namespace Net.Code.DiffMatchPatch;

/// <summary>
/// The outcome of one patch of the list in <see cref="PatchList.Apply"/>. All positions are zero-based UTF-16 offsets
/// and never include the padding <see cref="PatchList.Apply"/> adds internally. Statuses, locations and edit distances
/// are defined on the patch's expected text: the text of its context and deletions, as given.
/// Two outcomes are equal when all their values and fragments are equal.
/// </summary>
public sealed record PatchOutcome
{
    internal PatchOutcome(
        int patchIndex, PatchApplyStatus status, PatchFailureReason failureReason, int expectedStart, int? actualStart,
        double? matchScore, int? editDistance, int? resultStart, int? resultLength, ImmutableArray<PatchFragmentOutcome> fragments)
    {
        PatchIndex = patchIndex;
        Status = status;
        FailureReason = failureReason;
        ExpectedStart = expectedStart;
        ActualStart = actualStart;
        MatchScore = matchScore;
        EditDistance = editDistance;
        ResultStart = resultStart;
        ResultLength = resultLength;
        Fragments = fragments;
    }

    /// <summary>The index of the patch in the list.</summary>
    public int PatchIndex { get; }

    /// <summary>
    /// <see cref="PatchApplyStatus.Exact"/> or <see cref="PatchApplyStatus.Fuzzy"/> when every fragment applied,
    /// <see cref="PatchApplyStatus.Partial"/> when some did, <see cref="PatchApplyStatus.Failed"/> when none did.
    /// A patch without fragments (only context, longer than 32 characters) changes nothing and is
    /// <see cref="PatchApplyStatus.Exact"/>, with no locations.
    /// </summary>
    public PatchApplyStatus Status { get; }

    /// <summary>
    /// <see cref="PatchFailureReason.None"/> for an exact or fuzzy patch; otherwise the reason of the first failed fragment.
    /// </summary>
    public PatchFailureReason FailureReason { get; }

    /// <summary>
    /// Where the patch was expected: its <see cref="Patch.Start2"/> plus the drift of the patches applied before it.
    /// An offset in the working text (the input with the earlier patches applied).
    /// </summary>
    public int ExpectedStart { get; }

    /// <summary>
    /// Where the expected text of the first applied fragment was found in the working text (see
    /// <see cref="PatchFragmentOutcome.ActualStart"/>). <see langword="null"/> when no fragment applied.
    /// </summary>
    public int? ActualStart { get; }

    /// <summary><see cref="ActualStart"/> minus <see cref="ExpectedStart"/>; <see langword="null"/> when no fragment applied.</summary>
    public int? Drift => ActualStart - ExpectedStart;

    /// <summary>
    /// The highest <see cref="PatchFragmentOutcome.MatchScore"/> of the applied fragments; <see langword="null"/> when none applied.
    /// </summary>
    public double? MatchScore { get; }

    /// <summary>
    /// The sum of the <see cref="PatchFragmentOutcome.EditDistance"/> of the applied fragments: 0 when the patch is exact.
    /// It is the distance used to place the edits, not a minimal alignment. <see langword="null"/> when none applied.
    /// </summary>
    public int? EditDistance { get; }

    /// <summary>
    /// The start of the range of the final text that the matched text of the applied fragments became after the
    /// patch's edits, adjusted for the edits of later patches. <see langword="null"/> when no fragment applied.
    /// </summary>
    public int? ResultStart { get; }

    /// <summary>The length of the range that starts at <see cref="ResultStart"/>; <see langword="null"/> when no fragment applied.</summary>
    public int? ResultLength { get; }

    /// <summary>The outcome of each fragment, in order; one entry for a patch that was not split.</summary>
    public ImmutableArray<PatchFragmentOutcome> Fragments { get; }

    /// <summary>Whether <paramref name="other"/> has the same values and equal fragments in the same order.</summary>
    /// <param name="other">The outcome to compare with.</param>
    public bool Equals(PatchOutcome? other)
        => other is not null
        && PatchIndex == other.PatchIndex && Status == other.Status && FailureReason == other.FailureReason
        && ExpectedStart == other.ExpectedStart && ActualStart == other.ActualStart
        && Nullable.Equals(MatchScore, other.MatchScore) && EditDistance == other.EditDistance
        && ResultStart == other.ResultStart && ResultLength == other.ResultLength
        && Fragments.SequenceEqual(other.Fragments);

    /// <summary>A hash code computed from the values and the fragments.</summary>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(PatchIndex);
        hash.Add(Status);
        hash.Add(FailureReason);
        hash.Add(ExpectedStart);
        hash.Add(ActualStart);
        hash.Add(MatchScore);
        hash.Add(EditDistance);
        hash.Add(ResultStart);
        hash.Add(ResultLength);
        foreach (var fragment in Fragments)
            hash.Add(fragment);
        return hash.ToHashCode();
    }
}
