using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>The kind of a <see cref="ReviewItem"/>, in the order the report lists the groups.</summary>
[Experimental("DMP0001")]
public enum ReviewItemKind
{
    /// <summary>A <see cref="ViolationKind.Protected"/> violation.</summary>
    Protected,

    /// <summary>An <see cref="ViolationKind.OutOfScope"/> violation.</summary>
    OutOfScope,

    /// <summary>A <see cref="ViolationKind.PatternChanged"/> violation.</summary>
    PatternChanged,

    /// <summary>An <see cref="ViolationKind.Invariant"/> violation.</summary>
    Invariant,

    /// <summary>A <see cref="ViolationKind.CheckFailed"/> violation.</summary>
    CheckFailed,

    /// <summary>A change of a hybrid proposal that no claim explains (<see cref="Proposal.Unclaimed"/>).</summary>
    Unclaimed,

    /// <summary>A change outside every region its intent claims (<see cref="Intent.Within"/>).</summary>
    OutsideIntentRegion,

    /// <summary>A claim of a hybrid proposal that its target does not bear out (<see cref="Proposal.UnrealisedClaims"/>).</summary>
    UnrealisedClaim,

    /// <summary>An agent edit that did not anchor (<see cref="Proposal.UnanchoredEdits"/>).</summary>
    UnanchoredEdit,

    /// <summary>A region anchor of an intent that did not anchor (<see cref="Proposal.UnanchoredRegions"/>).</summary>
    UnanchoredRegion,

    /// <summary>A <see cref="ChangeState.Stale"/> change.</summary>
    Stale,

    /// <summary>A change anchored with <see cref="AnchorMethod.Fuzzy"/>.</summary>
    Fuzzy,

    /// <summary>A change anchored with <see cref="AnchorMethod.WhitespaceNormalized"/>.</summary>
    WhitespaceNormalized,

    /// <summary>A pending change that needs no particular attention.</summary>
    Pending,
}

/// <summary>
/// One entry of a <see cref="ReviewReport"/>: what it is, what it concerns and a message for the reviewer.
/// Two items are equal when their members are equal and they name the same changes in the same order.
/// </summary>
[Experimental("DMP0001")]
public sealed record ReviewItem
{
    internal ReviewItem(ReviewItemKind kind, ImmutableArray<string> changeIds, string? editId, string? intentId, string message, Violation? violation = null)
    {
        Kind = kind;
        ChangeIds = changeIds;
        EditId = editId;
        IntentId = intentId;
        Message = message;
        Violation = violation;
    }

    /// <summary>The kind of item.</summary>
    public ReviewItemKind Kind { get; }

    /// <summary>The ids of the changes it concerns, in base order; empty for an item about an edit, claim or region.</summary>
    public ImmutableArray<string> ChangeIds { get; }

    /// <summary>The id of the agent edit or claim it concerns, or <see langword="null"/>.</summary>
    public string? EditId { get; }

    /// <summary>The id of the intent it concerns, or <see langword="null"/>.</summary>
    public string? IntentId { get; }

    /// <summary>What it is about, for the reviewer.</summary>
    public string Message { get; }

    /// <summary>For the violation kinds, the violation; otherwise <see langword="null"/>.</summary>
    public Violation? Violation { get; }

    /// <summary>Whether <paramref name="other"/> has the same members.</summary>
    /// <param name="other">The value to compare with.</param>
    public bool Equals(ReviewItem? other)
        => other is not null
            && Kind == other.Kind
            && EditId == other.EditId
            && IntentId == other.IntentId
            && Message == other.Message
            && Equals(Violation, other.Violation)
            && ChangeIds.SequenceEqual(other.ChangeIds);

    /// <summary>A hash code computed from the kind and the message.</summary>
    public override int GetHashCode() => HashCode.Combine(Kind, Message);
}

/// <summary>
/// What <see cref="Proposal.Review"/> found, with what needs attention first. The items are in groups, in this order,
/// and in base order within each group: violations of the brief; changes the agent did not account for (unclaimed,
/// outside its intent's regions); unrealised claims; unanchored edits and regions; stale changes; fuzzy, then
/// whitespace-normalised changes; and then every other pending change, grouped by intent in intent order, changes
/// without intent last. A change with an item in the first groups is not listed again as pending.
/// Two reports are equal when they list equal items in the same order.
/// </summary>
[Experimental("DMP0001")]
public sealed record ReviewReport
{
    internal ReviewReport(ImmutableArray<ReviewItem> items, ImmutableArray<Violation> violations)
    {
        Items = items;
        Violations = violations;
        Counts = items.GroupBy(i => i.Kind).ToImmutableDictionary(g => g.Key, g => g.Count());
    }

    /// <summary>The items, with what needs attention first.</summary>
    public ImmutableArray<ReviewItem> Items { get; }

    /// <summary>The violations of the brief, in the order of their items.</summary>
    public ImmutableArray<Violation> Violations { get; }

    /// <summary>Whether any item is of a kind other than <see cref="ReviewItemKind.Pending"/>.</summary>
    public bool RequiresAttention => Items.Any(i => i.Kind != ReviewItemKind.Pending);

    /// <summary>The number of items of each kind that occurs.</summary>
    public ImmutableDictionary<ReviewItemKind, int> Counts { get; }

    /// <summary>Whether <paramref name="other"/> lists equal items in the same order.</summary>
    /// <param name="other">The report to compare with.</param>
    public bool Equals(ReviewReport? other) => other is not null && Items.SequenceEqual(other.Items);

    /// <summary>A hash code computed from the number of items.</summary>
    public override int GetHashCode() => Items.Length;
}
