namespace Net.Code.DiffMatchPatch.Review;

/// <summary>
/// What a <see cref="Proposal"/> holds besides its base, intents, changes and decisions: how its edits and regions were
/// anchored and what did not anchor. Immutable, and shared by the proposals derived from it by decisions.
/// </summary>
internal sealed record ProposalDetails
{
    public static ProposalDetails None { get; } = new();

    /// <summary>The options the edits and regions were anchored with.</summary>
    public AnchorOptions Options { get; init; } = new();

    /// <summary>The agent edits that did not anchor, in input order.</summary>
    public ImmutableArray<UnanchoredEdit> Unanchored { get; init; } = [];

    /// <summary>The anchored regions of the intents that claim any, by intent id, in base order.</summary>
    public ImmutableDictionary<string, ImmutableArray<TextRange>> Regions { get; init; }
        = ImmutableDictionary.Create<string, ImmutableArray<TextRange>>(StringComparer.Ordinal);

    /// <summary>The region anchors that did not anchor, in intent order.</summary>
    public ImmutableArray<UnanchoredRegion> UnanchoredRegions { get; init; } = [];

    /// <summary>Whether <paramref name="other"/> holds the same values; the options are not compared.</summary>
    public bool Equals(ProposalDetails? other)
        => other is not null
            && (ReferenceEquals(this, other)
                || (Unanchored.SequenceEqual(other.Unanchored)
                    && UnanchoredRegions.SequenceEqual(other.UnanchoredRegions)
                    && Regions.Count == other.Regions.Count
                    && Regions.All(pair => other.Regions.TryGetValue(pair.Key, out var ranges) && ranges.SequenceEqual(pair.Value))));

    public override int GetHashCode() => HashCode.Combine(Unanchored.Length, UnanchoredRegions.Length, Regions.Count);
}
