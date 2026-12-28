namespace Net.Code.DiffMatchPatch.Review;

/// <summary>
/// What a <see cref="Proposal"/> holds besides its base, intents, changes and decisions: how its edits and regions were
/// anchored and what did not anchor. Immutable, and shared by the proposals derived from it by decisions.
/// </summary>
internal sealed record ProposalDetails
{
    public static ProposalDetails None { get; } = new();

    /// <summary>The person's brief.</summary>
    public Brief Brief { get; init; } = Brief.Empty;

    /// <summary>The options the edits and regions were anchored with.</summary>
    public AnchorOptions Options { get; init; } = new();

    /// <summary>The agent edits that did not anchor, in input order.</summary>
    public ImmutableArray<UnanchoredEdit> Unanchored { get; init; } = [];

    /// <summary>The anchored regions of the intents that claim any, by intent id, in base order.</summary>
    public ImmutableDictionary<string, ImmutableArray<TextRange>> Regions { get; init; }
        = ImmutableDictionary.Create<string, ImmutableArray<TextRange>>(StringComparer.Ordinal);

    /// <summary>The region anchors that did not anchor, in intent order.</summary>
    public ImmutableArray<UnanchoredRegion> UnanchoredRegions { get; init; } = [];

    /// <summary>The ids of the changes of a hybrid proposal that no claim explains, in base order.</summary>
    public ImmutableArray<string> Unclaimed { get; init; } = [];

    /// <summary>The claims of a hybrid proposal that the target does not bear out, in input order.</summary>
    public ImmutableArray<UnrealisedClaim> UnrealisedClaims { get; init; } = [];

    /// <summary>The open requests for a revision, in the order they were made; each has a change left to decide.</summary>
    public ImmutableArray<RevisionRequest> Requests { get; init; } = [];

    /// <summary>
    /// The ids of the changes a revision removed, with the intent they belonged to: no later change gets such an id, and
    /// an edit can still name the change it replaces.
    /// </summary>
    public ImmutableDictionary<string, string?> RetiredChanges { get; init; } = ImmutableDictionary.Create<string, string?>(StringComparer.Ordinal);

    /// <summary>Whether <paramref name="other"/> holds the same values; the options are not compared.</summary>
    public bool Equals(ProposalDetails? other)
        => other is not null
            && (ReferenceEquals(this, other)
                || (Brief.Equals(other.Brief)
                    && Unanchored.SequenceEqual(other.Unanchored)
                    && UnanchoredRegions.SequenceEqual(other.UnanchoredRegions)
                    && Unclaimed.SequenceEqual(other.Unclaimed)
                    && UnrealisedClaims.SequenceEqual(other.UnrealisedClaims)
                    && Requests.SequenceEqual(other.Requests)
                    && RetiredChanges.Count == other.RetiredChanges.Count
                    && RetiredChanges.All(pair => other.RetiredChanges.TryGetValue(pair.Key, out var intentId) && intentId == pair.Value)
                    && Regions.Count == other.Regions.Count
                    && Regions.All(pair => other.Regions.TryGetValue(pair.Key, out var ranges) && ranges.SequenceEqual(pair.Value))));

    public override int GetHashCode() => HashCode.Combine(Unanchored.Length, UnanchoredRegions.Length, Regions.Count);
}
