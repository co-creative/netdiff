using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>
/// The result of <see cref="Proposal.Merge"/>: the merged proposal and the changes of the other proposal that were left
/// out because this proposal already had them.
/// Two results are equal when their proposals are equal and they list equal duplicates in the same order.
/// </summary>
[Experimental("DMP0001")]
public sealed record ProposalMergeResult
{
    internal ProposalMergeResult(Proposal proposal, ImmutableArray<ProposedChange> duplicates)
    {
        Proposal = proposal;
        Duplicates = duplicates;
    }

    /// <summary>The merged proposal.</summary>
    public Proposal Proposal { get; }

    /// <summary>The changes of the other proposal with the same range and replacement as a change of this one, in base order.</summary>
    public ImmutableArray<ProposedChange> Duplicates { get; }

    /// <summary>Whether <paramref name="other"/> has an equal proposal and the same duplicates.</summary>
    /// <param name="other">The value to compare with.</param>
    public bool Equals(ProposalMergeResult? other)
        => other is not null && Proposal.Equals(other.Proposal) && Duplicates.SequenceEqual(other.Duplicates);

    /// <summary>A hash code computed from the proposal and the number of duplicates.</summary>
    public override int GetHashCode() => HashCode.Combine(Proposal, Duplicates.Length);
}
