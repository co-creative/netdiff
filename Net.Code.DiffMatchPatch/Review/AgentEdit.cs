using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>
/// An edit as an agent proposes it: replace <paramref name="Find"/> with <paramref name="Replace"/>, at the place that
/// <see cref="Before"/>, <see cref="After"/> and <see cref="Occurrence"/> identify. An edit holds no line numbers or offsets;
/// <see cref="Proposal.FromEdits(string, IEnumerable{Intent}, IEnumerable{AgentEdit}, AnchorOptions?, ProposalOptions?)"/>
/// anchors it in the base.
/// </summary>
/// <param name="IntentId">The id of the intent the edit belongs to.</param>
/// <param name="Find">The text to replace; not empty.</param>
/// <param name="Replace">The text that replaces it.</param>
/// <exception cref="ArgumentNullException"><paramref name="IntentId"/>, <paramref name="Find"/> or <paramref name="Replace"/> is null.</exception>
/// <exception cref="ArgumentException"><paramref name="IntentId"/> or <paramref name="Find"/> is empty.</exception>
[Experimental("DMP0001")]
public sealed record AgentEdit(string IntentId, string Find, string Replace)
{
    /// <summary>
    /// The id of the edit, or <see langword="null"/>: the proposal then gives it <c>"e1"</c>, <c>"e2"</c>, ... in input order.
    /// </summary>
    /// <exception cref="ArgumentException">The value is empty.</exception>
    public string? Id { get; init => field = Ids.Optional(value, nameof(Id)); }

    /// <summary>The id of the intent the edit belongs to.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    /// <exception cref="ArgumentException">The value is empty.</exception>
    public string IntentId { get; init => field = Ids.Required(value, nameof(IntentId)); } = Ids.Required(IntentId, nameof(IntentId));

    /// <summary>The text to replace; not empty.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    /// <exception cref="ArgumentException">The value is empty.</exception>
    public string Find { get; init => field = NotEmpty(value); } = NotEmpty(Find);

    /// <summary>The text that replaces <see cref="Find"/>, inserted as given.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public string Replace { get; init => field = value ?? throw new ArgumentNullException(nameof(Replace)); }
        = Replace ?? throw new ArgumentNullException(nameof(Replace));

    /// <summary>Text that must end immediately before <see cref="Find"/>, or <see langword="null"/>.</summary>
    public string? Before { get; init; }

    /// <summary>Text that must start immediately after <see cref="Find"/>, or <see langword="null"/>.</summary>
    public string? After { get; init; }

    /// <summary>Which of the places that match the edit it applies to; <see cref="Occurrence.One"/> by default.</summary>
    public Occurrence Occurrence { get; init; }

    /// <summary>
    /// The key of the choice group the edit's changes belong to, or <see langword="null"/>: edits with the same key are
    /// alternatives and may overlap.
    /// </summary>
    /// <exception cref="ArgumentException">The value is empty.</exception>
    public string? ChoiceKey { get; init => field = Ids.Optional(value, nameof(ChoiceKey)); }

    private static string NotEmpty(string value)
        => value switch
        {
            null => throw new ArgumentNullException(nameof(Find)),
            { Length: 0 } => throw new ArgumentException("The text to find must not be empty.", nameof(Find)),
            _ => value,
        };
}
