using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>Options for <see cref="Proposal.Rebase(string, RebaseOptions?, CancellationToken)"/>.</summary>
[Experimental("DMP0001")]
public sealed record RebaseOptions
{
    /// <summary>
    /// The granularity of the diff from the old base to the new one, when the rebase computes it;
    /// <see cref="DiffGranularity.Character"/> by default, because the smallest edits give the fewest false conflicts.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not defined.</exception>
    public DiffGranularity Granularity
    {
        get;
        init => field = value is DiffGranularity.Character or DiffGranularity.Word or DiffGranularity.Line
            ? value
            : throw new ArgumentOutOfRangeException(nameof(Granularity), value, "Unknown granularity.");
    }

    /// <summary>
    /// Whether a change conflicts with a base edit that only touches it; <see langword="false"/> by default, so that the
    /// person fixing the word next to a suggestion does not make it stale. Two insertions at one offset always conflict.
    /// </summary>
    public bool AdjacentEditsConflict { get; init; }

    /// <summary>
    /// Whether a conflicting change that came from an agent edit is anchored again in the new base, where the edit's text
    /// is found exactly once; <see langword="true"/> by default.
    /// </summary>
    public bool Reanchor { get; init; } = true;
}

/// <summary>What a rebase did with one change of the proposal.</summary>
[Experimental("DMP0001")]
public enum ChangeRebaseOutcome
{
    /// <summary>The change moved to its place in the new base and kept its state and decision.</summary>
    Mapped,

    /// <summary>The new base already makes the change; its state is <see cref="ChangeState.AlreadyApplied"/>.</summary>
    AlreadyApplied,

    /// <summary>
    /// The base changed where the change applies, and the change's agent edit was found once in the new base and
    /// anchored there again; its state is <see cref="ChangeState.Pending"/>, because the text around it changed.
    /// </summary>
    Reanchored,

    /// <summary>
    /// The base changed where the change applies and the change could not be placed again; its state is
    /// <see cref="ChangeState.Stale"/> and <see cref="ProposedChange.StaleRange"/> holds its range in the old base.
    /// </summary>
    Stale,
}

/// <summary>What a rebase did with one change: its id, the outcome and, for a re-anchored change, the method.</summary>
/// <param name="ChangeId">The id of the change.</param>
/// <param name="Outcome">What the rebase did with it.</param>
/// <param name="Method">For <see cref="ChangeRebaseOutcome.Reanchored"/>, the method that anchored it; otherwise <see langword="null"/>.</param>
[Experimental("DMP0001")]
public sealed record ChangeRebase(string ChangeId, ChangeRebaseOutcome Outcome, AnchorMethod? Method = null);

/// <summary>
/// The result of a rebase: the proposal over the new base, what happened to each change, and the ranges of the brief
/// that the base's changes deleted.
/// Two results are equal when their proposals are equal and they list equal outcomes and removed ranges in the same order.
/// </summary>
[Experimental("DMP0001")]
public sealed record RebaseResult
{
    internal RebaseResult(Proposal proposal, ImmutableArray<ChangeRebase> changes, ImmutableArray<TextRange> removedBriefRanges)
    {
        Proposal = proposal;
        Changes = changes;
        RemovedBriefRanges = removedBriefRanges;
    }

    /// <summary>The proposal over the new base, with the same id and intents.</summary>
    public Proposal Proposal { get; }

    /// <summary>What happened to each change of the old proposal, in its base order.</summary>
    public ImmutableArray<ChangeRebase> Changes { get; }

    /// <summary>The ranges of the brief, in the old base, that lay entirely in deleted text and were removed.</summary>
    public ImmutableArray<TextRange> RemovedBriefRanges { get; }

    /// <summary>Whether <paramref name="other"/> has an equal proposal and the same outcomes and removed ranges.</summary>
    /// <param name="other">The value to compare with.</param>
    public bool Equals(RebaseResult? other)
        => other is not null
            && Proposal.Equals(other.Proposal)
            && Changes.SequenceEqual(other.Changes)
            && RemovedBriefRanges.SequenceEqual(other.RemovedBriefRanges);

    /// <summary>A hash code computed from the proposal and the number of outcomes.</summary>
    public override int GetHashCode() => HashCode.Combine(Proposal, Changes.Length);
}
