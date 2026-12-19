using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>
/// Where a span of an <see cref="AttributedText"/> came from: <see cref="BaseOrigin"/>, <see cref="ChangeOrigin"/> or
/// <see cref="ExternalOrigin"/>.
/// </summary>
[Experimental("DMP0001")]
public abstract record SpanOrigin
{
    private protected SpanOrigin()
    {
    }
}

/// <summary>Text of a proposal's base, starting at <paramref name="BaseStart"/> in that base.</summary>
/// <param name="BaseStart">The zero-based offset in the base where the span's text starts.</param>
/// <exception cref="ArgumentOutOfRangeException"><paramref name="BaseStart"/> is negative.</exception>
[Experimental("DMP0001")]
public sealed record BaseOrigin(int BaseStart) : SpanOrigin
{
    /// <summary>The zero-based offset in the base where the span's text starts.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public int BaseStart { get; init => field = NotNegative(value); } = NotNegative(BaseStart);

    private static int NotNegative(int value)
        => value >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(BaseStart), value, "Must not be negative.");
}

/// <summary>Text a change of a proposal produced.</summary>
/// <param name="ProposalId">The id of the proposal the change belongs to.</param>
/// <param name="ChangeId">The id of the change.</param>
/// <param name="IntentId">The id of the change's intent, or <see langword="null"/>.</param>
/// <param name="State">The state of the change when the text was rendered.</param>
/// <param name="Decision">The metadata of the decision that set the state, or <see langword="null"/>.</param>
/// <exception cref="ArgumentNullException"><paramref name="ProposalId"/> or <paramref name="ChangeId"/> is null.</exception>
/// <exception cref="ArgumentException"><paramref name="ProposalId"/>, <paramref name="ChangeId"/> or <paramref name="IntentId"/> is empty.</exception>
[Experimental("DMP0001")]
public sealed record ChangeOrigin(string ProposalId, string ChangeId, string? IntentId, ChangeState State, DecisionMetadata? Decision) : SpanOrigin
{
    /// <summary>The id of the proposal the change belongs to.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    /// <exception cref="ArgumentException">The value is empty.</exception>
    public string ProposalId { get; init => field = Ids.Required(value, nameof(ProposalId)); } = Ids.Required(ProposalId, nameof(ProposalId));

    /// <summary>The id of the change.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    /// <exception cref="ArgumentException">The value is empty.</exception>
    public string ChangeId { get; init => field = Ids.Required(value, nameof(ChangeId)); } = Ids.Required(ChangeId, nameof(ChangeId));

    /// <summary>The id of the change's intent, or <see langword="null"/>.</summary>
    /// <exception cref="ArgumentException">The value is empty.</exception>
    public string? IntentId { get; init => field = Ids.Optional(value, nameof(IntentId)); } = Ids.Optional(IntentId, nameof(IntentId));
}

/// <summary>
/// Text that entered an attributed base from outside the proposals, through a rebase onto a text the person edited.
/// All values are equal.
/// </summary>
[Experimental("DMP0001")]
public sealed record ExternalOrigin : SpanOrigin;
