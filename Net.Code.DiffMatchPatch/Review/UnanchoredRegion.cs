using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>
/// A <see cref="RegionAnchor"/> of an intent's <see cref="Intent.Within"/> that did not anchor in the base. It claims
/// nothing; the review report lists it.
/// Two values are equal when their members are equal and they list the same candidates in the same order.
/// </summary>
[Experimental("DMP0001")]
public sealed record UnanchoredRegion
{
    internal UnanchoredRegion(string intentId, RegionAnchor region, UnanchoredReason reason, ImmutableArray<AnchorCandidate> candidates)
    {
        IntentId = intentId;
        Region = region;
        Reason = reason;
        Candidates = candidates;
    }

    /// <summary>The id of the intent that claims the region.</summary>
    public string IntentId { get; }

    /// <summary>The region anchor.</summary>
    public RegionAnchor Region { get; }

    /// <summary>
    /// Why it did not anchor: <see cref="UnanchoredReason.NotFound"/>, <see cref="UnanchoredReason.Ambiguous"/> or
    /// <see cref="UnanchoredReason.OccurrenceOutOfRange"/>.
    /// </summary>
    public UnanchoredReason Reason { get; }

    /// <summary>The places it might belong, at most <see cref="AnchorOptions.MaxCandidates"/>.</summary>
    public ImmutableArray<AnchorCandidate> Candidates { get; }

    /// <summary>Whether <paramref name="other"/> has the same intent, region, reason and candidates.</summary>
    /// <param name="other">The value to compare with.</param>
    public bool Equals(UnanchoredRegion? other)
        => other is not null
            && IntentId == other.IntentId
            && Region.Equals(other.Region)
            && Reason == other.Reason
            && Candidates.SequenceEqual(other.Candidates);

    /// <summary>A hash code computed from the intent id, the region and the reason.</summary>
    public override int GetHashCode() => HashCode.Combine(IntentId, Region, Reason);
}
