using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>
/// A rule of the application that <see cref="Proposal.Review"/> checks along with the brief's own rules (see
/// <see cref="Brief.Invariants"/>). The library calls it on the thread that calls <see cref="Proposal.Review"/>; an
/// exception it throws is reported as <see cref="ViolationKind.CheckFailed"/> and does not stop the review.
/// </summary>
[Experimental("DMP0001")]
public interface IInvariant
{
    /// <summary>The name of the rule, used in the review report and to store the brief.</summary>
    string Name { get; }

    /// <summary>Check the changes under review.</summary>
    /// <param name="context">The proposal, the changes under review and the preview.</param>
    /// <returns>The violations found; none when the rule holds.</returns>
    IEnumerable<InvariantViolation> Check(InvariantContext context);
}

/// <summary>What an <see cref="IInvariant"/> checks: the proposal, the changes under review and the preview.</summary>
[Experimental("DMP0001")]
public sealed class InvariantContext
{
    internal InvariantContext(Proposal proposal, ImmutableArray<ProposedChange> changes, AttributedText preview)
    {
        Proposal = proposal;
        Changes = changes;
        Preview = preview;
    }

    /// <summary>The proposal under review.</summary>
    public Proposal Proposal { get; }

    /// <summary>The changes under review: those that are pending, accepted or modified, in base order.</summary>
    public ImmutableArray<ProposedChange> Changes { get; }

    /// <summary>The proposal rendered with <see cref="PendingPolicy.AsProposed"/>, with the origin of every character.</summary>
    public AttributedText Preview { get; }
}

/// <summary>A violation an <see cref="IInvariant"/> reports.</summary>
/// <param name="ChangeIds">The ids of the changes it concerns; may be empty.</param>
/// <param name="Message">What is wrong, for the reviewer.</param>
/// <exception cref="ArgumentNullException"><paramref name="Message"/> is null.</exception>
/// <exception cref="ArgumentException"><paramref name="ChangeIds"/> contains null.</exception>
[Experimental("DMP0001")]
public sealed record InvariantViolation(ImmutableArray<string> ChangeIds, string Message)
{
    /// <summary>A violation that concerns one change.</summary>
    /// <param name="changeId">The id of the change.</param>
    /// <param name="message">What is wrong, for the reviewer.</param>
    /// <exception cref="ArgumentNullException"><paramref name="changeId"/> or <paramref name="message"/> is null.</exception>
    public InvariantViolation(string changeId, string message)
        : this([changeId ?? throw new ArgumentNullException(nameof(changeId))], message)
    {
    }

    /// <summary>The ids of the changes it concerns; may be empty.</summary>
    /// <exception cref="ArgumentException">The value contains null.</exception>
    public ImmutableArray<string> ChangeIds
    {
        get => field.IsDefault ? [] : field;
        init => field = !value.IsDefault && value.Contains(null!) ? throw new ArgumentException("The ids contain null.", nameof(ChangeIds)) : value;
    } = !ChangeIds.IsDefault && ChangeIds.Contains(null!) ? throw new ArgumentException("The ids contain null.", nameof(ChangeIds)) : ChangeIds;

    /// <summary>What is wrong, for the reviewer.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public string Message { get; init => field = value ?? throw new ArgumentNullException(nameof(Message)); } = Message ?? throw new ArgumentNullException(nameof(Message));

    /// <summary>Whether <paramref name="other"/> names the same changes and has the same message.</summary>
    /// <param name="other">The value to compare with.</param>
    public bool Equals(InvariantViolation? other) => other is not null && Message == other.Message && ChangeIds.SequenceEqual(other.ChangeIds);

    /// <summary>A hash code computed from the message and the number of changes.</summary>
    public override int GetHashCode() => HashCode.Combine(Message, ChangeIds.Length);
}
