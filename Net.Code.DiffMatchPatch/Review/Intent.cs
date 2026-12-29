using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>
/// What an agent claims to do with a group of changes: the unit a person reviews. Its status is derived from its changes
/// (<see cref="Proposal.GetIntentStatus"/>), never set.
/// Two intents are equal when their members are equal and their <see cref="Requires"/> and <see cref="Within"/> lists
/// hold the same values in the same order.
/// </summary>
/// <param name="Id">The id of the intent, unique in its proposal.</param>
/// <param name="Description">What the intent does, in words for the reviewer.</param>
/// <exception cref="ArgumentNullException"><paramref name="Id"/> or <paramref name="Description"/> is null.</exception>
/// <exception cref="ArgumentException"><paramref name="Id"/> is empty.</exception>
[Experimental("DMP0001")]
public sealed record Intent(string Id, string Description)
{
    /// <summary>The id of the intent, unique in its proposal.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    /// <exception cref="ArgumentException">The value is empty.</exception>
    public string Id { get; init => field = Ids.Required(value, nameof(Id)); } = Ids.Required(Id, nameof(Id));

    /// <summary>What the intent does, in words for the reviewer.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public string Description { get; init => field = value ?? throw new ArgumentNullException(nameof(Description)); }
        = Description ?? throw new ArgumentNullException(nameof(Description));

    /// <summary>Why the agent proposes it, or <see langword="null"/>.</summary>
    public string? Rationale { get; init; }

    /// <summary>How the intent's changes are decided; <see cref="Cohesion.Atomic"/> by default.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a defined <see cref="T:Net.Code.DiffMatchPatch.Review.Cohesion"/>.</exception>
    public Cohesion Cohesion
    {
        get;
        init => field = value is Cohesion.Atomic or Cohesion.Divisible ? value : throw new ArgumentOutOfRangeException(nameof(Cohesion), value, "Unknown cohesion.");
    }

    /// <summary>
    /// The ids of the intents this intent depends on: a change of this intent can only be accepted while each of them is
    /// <see cref="IntentStatus.Accepted"/> or <see cref="IntentStatus.Partial"/>. Empty by default.
    /// </summary>
    public ImmutableArray<string> Requires { get => field.IsDefault ? ImmutableArray<string>.Empty : field; init; }

    /// <summary>An opaque name of the agent that produced the intent, or <see langword="null"/>.</summary>
    public string? Producer { get; init; }

    /// <summary>
    /// The regions of the base the agent claims the intent touches, anchored like edits; empty by default, and then the
    /// intent's changes are not checked against regions. A change of the intent outside every anchored region is
    /// reported by <see cref="Proposal.Review"/>.
    /// </summary>
    /// <exception cref="ArgumentException">The value contains null.</exception>
    public ImmutableArray<RegionAnchor> Within
    {
        get => field.IsDefault ? ImmutableArray<RegionAnchor>.Empty : field;
        init => field = !value.IsDefault && value.Contains(null!) ? throw new ArgumentException("The regions contain null.", nameof(Within)) : value;
    }

    /// <summary>
    /// The metadata of the reviewer's <see cref="Proposal.Split"/> that made this intent divisible, or <see langword="null"/>
    /// when it was not split.
    /// </summary>
    public DecisionMetadata? SplitBy { get; internal init; }

    /// <summary>
    /// The reasons this intent had before a revision gave it another one (<see cref="Proposal.Revise"/>), oldest first;
    /// empty by default.
    /// </summary>
    public ImmutableArray<RevisedReason> EarlierReasons { get => field.IsDefault ? ImmutableArray<RevisedReason>.Empty : field; internal init; }

    /// <summary>Whether <paramref name="other"/> has equal members and the same <see cref="Requires"/> ids in the same order.</summary>
    /// <param name="other">The intent to compare with.</param>
    public bool Equals(Intent? other)
        => other is not null
            && Id == other.Id
            && Description == other.Description
            && Rationale == other.Rationale
            && Cohesion == other.Cohesion
            && Requires.SequenceEqual(other.Requires)
            && Producer == other.Producer
            && Within.SequenceEqual(other.Within)
            && Equals(SplitBy, other.SplitBy)
            && EarlierReasons.SequenceEqual(other.EarlierReasons);

    /// <summary>A hash code computed from the id, the description and the number of required intents.</summary>
    public override int GetHashCode() => HashCode.Combine(Id, Description, Cohesion, Requires.Length);
}
