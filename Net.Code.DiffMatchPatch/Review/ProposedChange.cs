using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>
/// One change of a <see cref="Proposal"/>: the range of the base from <paramref name="Start"/> of <paramref name="Length"/>
/// UTF-16 code units is replaced by <paramref name="NewText"/>. Unlike a <see cref="TextEdit"/> it has an identity, which it
/// keeps when it touches other changes. Its <see cref="State"/> is set by the proposal's decisions.
/// </summary>
/// <param name="Id">The id of the change, unique in its proposal.</param>
/// <param name="IntentId">The id of the intent the change belongs to, or <see langword="null"/>.</param>
/// <param name="Start">The zero-based offset in the base where the replaced range starts.</param>
/// <param name="Length">The length of the replaced range; 0 for an insertion.</param>
/// <param name="NewText">The text that replaces the range.</param>
/// <exception cref="ArgumentNullException"><paramref name="Id"/> or <paramref name="NewText"/> is null.</exception>
/// <exception cref="ArgumentException"><paramref name="Id"/> or <paramref name="IntentId"/> is empty.</exception>
/// <exception cref="ArgumentOutOfRangeException"><paramref name="Start"/> or <paramref name="Length"/> is negative.</exception>
[Experimental("DMP0001")]
public sealed record ProposedChange(string Id, string? IntentId, int Start, int Length, string NewText)
{
    /// <summary>The id of the change, unique in its proposal.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    /// <exception cref="ArgumentException">The value is empty.</exception>
    public string Id { get; init => field = Ids.Required(value, nameof(Id)); } = Ids.Required(Id, nameof(Id));

    /// <summary>The id of the intent the change belongs to, or <see langword="null"/>.</summary>
    /// <exception cref="ArgumentException">The value is empty.</exception>
    public string? IntentId { get; init => field = Ids.Optional(value, nameof(IntentId)); } = Ids.Optional(IntentId, nameof(IntentId));

    /// <summary>The zero-based offset in the base where the replaced range starts.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public int Start { get; init => field = NotNegative(value, nameof(Start)); } = NotNegative(Start, nameof(Start));

    /// <summary>The length of the replaced range; 0 for an insertion.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public int Length { get; init => field = NotNegative(value, nameof(Length)); } = NotNegative(Length, nameof(Length));

    /// <summary>
    /// The text that replaces the range: the proposed text, or the reviewer's text when the change is <see cref="ChangeState.Modified"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public string NewText { get; init => field = value ?? throw new ArgumentNullException(nameof(NewText)); }
        = NewText ?? throw new ArgumentNullException(nameof(NewText));

    /// <summary>The offset in the base just after the replaced range: <see cref="Start"/> plus <see cref="Length"/>.</summary>
    public int End => Start + Length;

    /// <summary>
    /// For an insertion, the side of the insertion point it is attached to when the base changes at that point (see
    /// <see cref="ChangeSet.MapPosition"/>); <see cref="Association.Before"/> by default.
    /// </summary>
    public Association Association { get; init; }

    /// <summary>
    /// The key of the choice group the change belongs to, or <see langword="null"/>. Changes with the same key are
    /// alternatives: they may overlap, and at most one of them is chosen.
    /// </summary>
    /// <exception cref="ArgumentException">The value is empty.</exception>
    public string? ChoiceKey { get; init => field = Ids.Optional(value, nameof(ChoiceKey)); }

    /// <summary>
    /// Where the change came from: the agent edit it was anchored from, or <see langword="null"/> for a change placed by
    /// the application.
    /// </summary>
    public AnchorOrigin? Origin { get; init; }

    /// <summary>
    /// For a change a rebase made <see cref="ChangeState.Stale"/>: its range in the base before that rebase, for display;
    /// otherwise <see langword="null"/>. Such a change takes no part in rendering, and can only be rejected.
    /// </summary>
    public TextRange? StaleRange { get; internal init; }

    /// <summary>The state of the change; <see cref="ChangeState.Pending"/> until a decision is made.</summary>
    public ChangeState State { get; internal init; }

    /// <summary>The proposed replacement when the change is <see cref="ChangeState.Modified"/>; otherwise <see langword="null"/>.</summary>
    public string? ProposedText { get; internal init; }

    /// <summary>The metadata of the last decision that set the change's state, or <see langword="null"/>.</summary>
    public DecisionMetadata? Decision { get; internal init; }

    private static int NotNegative(int value, string name)
        => value >= 0 ? value : throw new ArgumentOutOfRangeException(name, value, "Must not be negative.");
}
