using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>
/// An <see cref="AgentEdit"/> that did not anchor. It stays in the proposal, with the reason and the places it might
/// belong, so that a review shows it and the agent can correct it (<see cref="Proposal.Reanchor"/>).
/// Two unanchored edits are equal when their members are equal and they list the same candidates in the same order.
/// </summary>
[Experimental("DMP0001")]
public sealed record UnanchoredEdit
{
    internal UnanchoredEdit(AgentEdit edit, UnanchoredReason reason, ImmutableArray<AnchorCandidate> candidates, string? overlapsChangeId = null)
    {
        Edit = edit;
        Reason = reason;
        Candidates = candidates;
        OverlapsChangeId = overlapsChangeId;
    }

    /// <summary>The edit, with its id.</summary>
    public AgentEdit Edit { get; }

    /// <summary>Why it did not anchor.</summary>
    public UnanchoredReason Reason { get; }

    /// <summary>The places it might belong, at most <see cref="AnchorOptions.MaxCandidates"/>.</summary>
    public ImmutableArray<AnchorCandidate> Candidates { get; }

    /// <summary>For <see cref="UnanchoredReason.Overlaps"/>, the id of the change the edit overlaps; otherwise <see langword="null"/>.</summary>
    public string? OverlapsChangeId { get; }

    /// <summary>Whether <paramref name="other"/> has the same edit, reason, candidates and overlapped change.</summary>
    /// <param name="other">The unanchored edit to compare with.</param>
    public bool Equals(UnanchoredEdit? other)
        => other is not null
            && Edit.Equals(other.Edit)
            && Reason == other.Reason
            && OverlapsChangeId == other.OverlapsChangeId
            && Candidates.SequenceEqual(other.Candidates);

    /// <summary>A hash code computed from the edit, the reason and the number of candidates.</summary>
    public override int GetHashCode() => HashCode.Combine(Edit, Reason, Candidates.Length);
}
