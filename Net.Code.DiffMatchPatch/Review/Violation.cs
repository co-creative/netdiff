using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>The kind of a <see cref="Violation"/> of a <see cref="Brief"/>.</summary>
[Experimental("DMP0001")]
public enum ViolationKind
{
    /// <summary>A change overlaps a range of <see cref="Brief.Protect"/>.</summary>
    Protected,

    /// <summary>A change lies outside every range of <see cref="Brief.Scope"/>.</summary>
    OutOfScope,

    /// <summary>A change alters a match of a <see cref="Brief.Preserve"/> pattern, or produces text a new match overlaps.</summary>
    PatternChanged,

    /// <summary>An <see cref="IInvariant"/> reported it.</summary>
    Invariant,

    /// <summary>A rule could not be evaluated: a pattern timed out, or an invariant threw or named an unknown change.</summary>
    CheckFailed,
}

/// <summary>
/// A rule of a <see cref="Brief"/> that the changes under review break, found by <see cref="Proposal.Review"/>.
/// Two violations are equal when their members are equal and they name the same changes in the same order.
/// </summary>
[Experimental("DMP0001")]
public sealed record Violation
{
    internal Violation(ViolationKind kind, ImmutableArray<string> changeIds, string ruleName, string message)
    {
        Kind = kind;
        ChangeIds = changeIds;
        RuleName = ruleName;
        Message = message;
    }

    /// <summary>The kind of violation.</summary>
    public ViolationKind Kind { get; }

    /// <summary>The ids of the changes it concerns, in base order; empty for a rule that failed as a whole.</summary>
    public ImmutableArray<string> ChangeIds { get; }

    /// <summary>
    /// The name of the rule: <c>"scope"</c>, <c>"protect"</c>, the <see cref="PreservePattern.Name"/> or the
    /// <see cref="IInvariant.Name"/>.
    /// </summary>
    public string RuleName { get; }

    /// <summary>What is wrong, for the reviewer.</summary>
    public string Message { get; }

    /// <summary>Whether <paramref name="other"/> has the same kind, changes, rule and message.</summary>
    /// <param name="other">The value to compare with.</param>
    public bool Equals(Violation? other)
        => other is not null && Kind == other.Kind && RuleName == other.RuleName && Message == other.Message && ChangeIds.SequenceEqual(other.ChangeIds);

    /// <summary>A hash code computed from the kind, the rule and the message.</summary>
    public override int GetHashCode() => HashCode.Combine(Kind, RuleName, Message);
}
