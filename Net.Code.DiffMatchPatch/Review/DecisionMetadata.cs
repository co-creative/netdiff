using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>
/// What the application records with a decision: who made it, when, and why. The library stores it on the changes a
/// decision affects and never interprets it.
/// Two values are equal when their members are equal and their <see cref="Properties"/> hold the same pairs.
/// </summary>
/// <param name="Actor">Who made the decision, or <see langword="null"/>.</param>
/// <param name="At">When the decision was made, or <see langword="null"/>.</param>
/// <param name="Comment">A comment on the decision, or <see langword="null"/>.</param>
[Experimental("DMP0001")]
public sealed record DecisionMetadata(string? Actor = null, DateTimeOffset? At = null, string? Comment = null)
{
    /// <summary>Further values the application records; empty by default.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public ImmutableDictionary<string, string> Properties
    {
        get => field ?? ImmutableDictionary<string, string>.Empty;
        init => field = value ?? throw new ArgumentNullException(nameof(Properties));
    }

    /// <summary>Whether <paramref name="other"/> has equal members and the same properties.</summary>
    /// <param name="other">The metadata to compare with.</param>
    public bool Equals(DecisionMetadata? other)
        => other is not null
            && Actor == other.Actor
            && At == other.At
            && Comment == other.Comment
            && Properties.Count == other.Properties.Count
            && Properties.All(pair => other.Properties.TryGetValue(pair.Key, out var value) && value == pair.Value);

    /// <summary>A hash code computed from the members and the number of properties.</summary>
    public override int GetHashCode() => HashCode.Combine(Actor, At, Comment, Properties.Count);
}
