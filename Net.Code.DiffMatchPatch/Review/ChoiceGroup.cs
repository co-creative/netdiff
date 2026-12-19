using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>
/// Changes of a <see cref="Proposal"/> with the same <see cref="ProposedChange.ChoiceKey"/>: alternatives of which at most
/// one is chosen, with <see cref="Proposal.Choose"/>.
/// Two groups are equal when their keys are equal and they list the same change ids in the same order.
/// </summary>
[Experimental("DMP0001")]
public sealed record ChoiceGroup
{
    internal ChoiceGroup(string key, ImmutableArray<string> changeIds)
    {
        Key = key;
        ChangeIds = changeIds;
    }

    /// <summary>The choice key the changes share.</summary>
    public string Key { get; }

    /// <summary>The ids of the group's changes, in base order; at least two.</summary>
    public ImmutableArray<string> ChangeIds { get; }

    /// <summary>Whether <paramref name="other"/> has the same key and change ids.</summary>
    /// <param name="other">The group to compare with.</param>
    public bool Equals(ChoiceGroup? other) => other is not null && Key == other.Key && ChangeIds.SequenceEqual(other.ChangeIds);

    /// <summary>A hash code computed from the key and the number of changes.</summary>
    public override int GetHashCode() => HashCode.Combine(Key, ChangeIds.Length);
}
