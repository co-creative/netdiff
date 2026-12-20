using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>Why a claim of a hybrid proposal is an <see cref="UnrealisedClaim"/>.</summary>
[Experimental("DMP0001")]
public enum UnrealisedClaimReason
{
    /// <summary>The claim anchors in the base, but the target does not contain its replacement at one of its places.</summary>
    NotInTarget,

    /// <summary>The claim does not anchor in the base; <see cref="UnrealisedClaim.AnchorFailure"/> says why.</summary>
    NotAnchored,
}

/// <summary>
/// A claim an agent made about its full-text output that the output does not bear out: what the claim says, the text
/// does not do (<see cref="Proposal.FromText(string, string, IEnumerable{Intent}, IEnumerable{AgentEdit}, HybridOptions?, ProposalOptions?)"/>).
/// Two values are equal when their members are equal and they list the same candidates in the same order.
/// </summary>
[Experimental("DMP0001")]
public sealed record UnrealisedClaim
{
    internal UnrealisedClaim(AgentEdit claim, UnrealisedClaimReason reason, UnanchoredReason? anchorFailure, ImmutableArray<AnchorCandidate> candidates)
    {
        Claim = claim;
        Reason = reason;
        AnchorFailure = anchorFailure;
        Candidates = candidates;
    }

    /// <summary>The claim, with its id.</summary>
    public AgentEdit Claim { get; }

    /// <summary>Why the claim is unrealised.</summary>
    public UnrealisedClaimReason Reason { get; }

    /// <summary>For <see cref="UnrealisedClaimReason.NotAnchored"/>, why the claim did not anchor; otherwise <see langword="null"/>.</summary>
    public UnanchoredReason? AnchorFailure { get; }

    /// <summary>For <see cref="UnrealisedClaimReason.NotAnchored"/>, the places the claim might belong; otherwise empty.</summary>
    public ImmutableArray<AnchorCandidate> Candidates { get; }

    /// <summary>Whether <paramref name="other"/> has the same claim, reasons and candidates.</summary>
    /// <param name="other">The value to compare with.</param>
    public bool Equals(UnrealisedClaim? other)
        => other is not null
            && Claim.Equals(other.Claim)
            && Reason == other.Reason
            && AnchorFailure == other.AnchorFailure
            && Candidates.SequenceEqual(other.Candidates);

    /// <summary>A hash code computed from the claim and the reasons.</summary>
    public override int GetHashCode() => HashCode.Combine(Claim, Reason, AnchorFailure);
}
