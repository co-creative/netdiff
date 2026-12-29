using System.Collections.Immutable;
using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Components;

/// <summary>What the reader does with a change or an intent. The playground's share links depend on the order: add at the end.</summary>
public enum ReviewActionKind
{
    Accept,
    Reject,
    Modify,
    Reopen,
    Choose,
    AcceptIntent,
    RejectIntent,
    ReopenIntent,
    Split,

    /// <summary>The agent's corrected edits (JSON) for the edits that did not anchor.</summary>
    Correct,

    /// <summary>A new version of the base text.</summary>
    Rebase,

    /// <summary>Another agent's answer (JSON) on the same base.</summary>
    SecondAgent,

    /// <summary>Accepts every pending change without an intent.</summary>
    AcceptUnexplained,

    /// <summary>Rejects every pending change without an intent.</summary>
    RejectUnexplained,

    /// <summary>Reopens every decided change without an intent.</summary>
    ReopenUnexplained,

    /// <summary>Asks the agent for a better version of a change or an intent; the text is the comment.</summary>
    RequestRevision,

    /// <summary>Withdraws the request about a change or an intent.</summary>
    WithdrawRevision,
}

/// <summary>
/// One step of the review: a decision with the change or intent id (and the new text of
/// <see cref="ReviewActionKind.Modify"/>, or the comment of <see cref="ReviewActionKind.RequestRevision"/>), or a later round with its text (review-tab-walkthrough, design D1).
/// </summary>
public sealed record ReviewAction(ReviewActionKind Kind, string Id, string Text = "")
{
    /// <summary>Who took the decision and when; null in the playground.</summary>
    public DecisionMetadata? Decision { get; init; }

    /// <summary>The id of a step on all the changes without an intent.</summary>
    public const string UnexplainedId = "unexplained";

    /// <summary>A step on all the changes without an intent.</summary>
    public static ReviewAction Unexplained(ReviewActionKind kind) => new(kind, UnexplainedId);

    /// <summary>Whether the step has a text of its own.</summary>
    public static bool HasText(ReviewActionKind kind)
        => kind is ReviewActionKind.Modify or ReviewActionKind.Correct or ReviewActionKind.Rebase or ReviewActionKind.SecondAgent or ReviewActionKind.RequestRevision;

    public static ReviewAction Correct(string edits) => new(ReviewActionKind.Correct, "agent", edits);

    public static ReviewAction Rebase(string newBase) => new(ReviewActionKind.Rebase, "text", newBase);

    public static ReviewAction SecondAgent(string edits) => new(ReviewActionKind.SecondAgent, "agent", edits);
}

/// <summary>A step in words: what was done, what came of it, and why it did nothing when the library refused it.</summary>
public sealed record ReviewStep(ReviewAction Action, string Title, string? Note = null, string? Problem = null);

/// <summary>
/// A change in whole words: the text it replaces and its replacement. <paramref name="Before"/> and <paramref name="After"/>
/// are the parts of both that are not in the change: the reader cannot rewrite them.
/// </summary>
public sealed record ShownChange(string Old, string New, string Before = "", string After = "");

/// <summary>What a piece of the text with changes in place is.</summary>
public enum PieceKind
{
    Base,
    Deleted,
    Inserted,

    /// <summary>Base text a rejected change would have replaced.</summary>
    Kept,
}

/// <summary>A piece of the text with changes in place; <paramref name="Alternative"/> for one of several insertions to choose from.</summary>
public sealed record ReviewPiece(PieceKind Kind, string Text, string? ChangeId = null, ChangeState State = ChangeState.Pending, bool Alternative = false);

/// <summary>
/// A review as the components show it (add-review-app, design D3): a proposal with the steps replayed on it, then the
/// report, the feedback for the agent and the rendered text with the origin of every span. Steps the library refuses, or
/// on ids that do not exist, are skipped; their <see cref="ReviewStep.Problem"/> says why. A view without a proposal says
/// why there is none. Immutable: a view can be shared between threads.
/// </summary>
public sealed record ReviewView
{
    /// <summary>Whether the texts are too long to show; <see cref="Message"/> says so.</summary>
    public bool TooLarge { get; init; }

    public string? Message { get; init; }

    public ImmutableArray<AgentEditParseError> ParseErrors { get; init; } = [];

    /// <summary>A problem other than the document's syntax: an edit the library refuses, a preserve pattern that is not a regular expression.</summary>
    public string? Error { get; init; }

    public Proposal? Proposal { get; private init; }

    public ReviewReport? Report { get; private init; }

    /// <summary>What <see cref="AnchorReport.ToFeedback"/> would send back to the agent.</summary>
    public string Feedback { get; private init; } = string.Empty;

    public AttributedText? Rendered { get; private init; }

    /// <summary>The steps in order, those that did nothing included.</summary>
    public ImmutableArray<ReviewStep> Steps { get; private init; } = [];

    /// <summary>The steps that did nothing.</summary>
    public IEnumerable<ReviewAction> Ignored => Steps.Where(step => step.Problem is not null).Select(step => step.Action);

    /// <summary>The base with every change in place.</summary>
    public ImmutableArray<ReviewPiece> Pieces { get; private init; } = [];

    /// <summary>The ids of the changes that have a place in the text, in its order.</summary>
    public ImmutableArray<string> Order { get; private init; } = [];

    /// <summary>Per change id, the text it replaces and its replacement, widened to whole words (design D2).</summary>
    public ImmutableDictionary<string, ShownChange> Shown { get; private init; } = ImmutableDictionary<string, ShownChange>.Empty;

    /// <summary>Null when the action is allowed on the shown proposal, else the library's reason.</summary>
    public string? Refusal(ReviewAction action) => Proposal is null ? "There is no proposal." : ReviewSteps.Check(Proposal, action);

    /// <summary>The view of a proposal after the steps, replayed on it in order.</summary>
    /// <param name="start">The proposal the review starts from: an anchored answer, or a stored proposal.</param>
    /// <param name="actions">The steps in the order they were taken.</param>
    /// <param name="applied">Whether <see cref="Rendered"/> is what accepting gives rather than the preview.</param>
    /// <param name="error">A problem to show with the proposal.</param>
    public static ReviewView From(Proposal start, ImmutableArray<ReviewAction> actions, bool applied = false, string? error = null)
    {
        var proposal = start;
        var steps = ImmutableArray.CreateBuilder<ReviewStep>(actions.Length);
        foreach (var action in actions)
        {
            (proposal, var step) = ReviewSteps.Take(proposal, action);
            steps.Add(step);
        }

        var (pieces, shown) = ReviewPieces.Of(proposal);
        return new ReviewView
        {
            Error = error,
            Proposal = proposal,
            Report = proposal.Review(),
            Feedback = proposal.AnchorReport.ToFeedback(),
            Rendered = proposal.Render(applied ? PendingPolicy.AsBase : PendingPolicy.AsProposed),
            Steps = steps.ToImmutable(),
            Pieces = pieces,
            Order = [.. pieces.Select(piece => piece.ChangeId).OfType<string>().Distinct()],
            Shown = shown,
        };
    }
}
