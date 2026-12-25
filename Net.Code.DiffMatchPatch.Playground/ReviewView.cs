using System.Collections.Immutable;
using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Playground;

/// <summary>What the reader does with a change or an intent in the Review tab.</summary>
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
}

/// <summary>
/// One step of the review: a decision with the change or intent id (and the new text of
/// <see cref="ReviewActionKind.Modify"/>), or a later round with its text (review-tab-walkthrough, design D1).
/// </summary>
public sealed record ReviewAction(ReviewActionKind Kind, string Id, string Text = "")
{
    /// <summary>Whether the step has a text of its own.</summary>
    public static bool HasText(ReviewActionKind kind)
        => kind is ReviewActionKind.Modify or ReviewActionKind.Correct or ReviewActionKind.Rebase or ReviewActionKind.SecondAgent;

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

/// <summary>A preserve pattern of the brief as the reader typed it: a name and a regular expression.</summary>
public sealed record PreserveInput(string Name, string Pattern);

/// <summary>
/// The Review tab's inputs (design D8): the base text, the agent's edit document as JSON, the anchor options, the brief,
/// and the decisions in the order the reader took them (replayed on the anchored proposal, so a link restores them).
/// </summary>
public sealed record ReviewInput(string Base, string Edits)
{
    public bool WhitespaceNormalization { get; init; } = new AnchorOptions().AllowWhitespaceNormalization;

    public bool Fuzzy { get; init; } = new AnchorOptions().AllowFuzzy;

    public double FuzzyThreshold { get; init; } = new AnchorOptions().MatchThreshold;

    public ImmutableArray<TextRange> Protect { get; init; } = [];

    public ImmutableArray<TextRange> Scope { get; init; } = [];

    public ImmutableArray<PreserveInput> Preserve { get; init; } = [];

    public ImmutableArray<ReviewAction> Actions { get; init; } = [];

    /// <summary>Whether the text shows what accepting gives (pending changes as base) rather than the preview.</summary>
    public bool Applied { get; init; }

    /// <summary>The input a sample opens with: a scenario's comes with its brief.</summary>
    public static ReviewInput From(VisualSample sample)
    {
        var input = new ReviewInput(sample.A, sample.B);
        return ReviewScenarios.Matching(input) is { } scenario ? input with { Protect = scenario.Protect, Preserve = scenario.Preserve } : input;
    }
}

/// <summary>
/// The Review tab's view model (design D8): the document parsed with <see cref="AgentEditJson.Parse"/>, anchored with
/// <see cref="Proposal.FromEdits(string, IEnumerable{Intent}, IEnumerable{AgentEdit}, AnchorOptions?, ProposalOptions?)"/>,
/// the brief set, the steps replayed; then the report, the feedback for the agent and the rendered text with the
/// origin of every span. Steps the library refuses, or on ids that do not exist, are skipped; their
/// <see cref="ReviewStep.Problem"/> says why.
/// </summary>
public sealed record ReviewView
{
    /// <summary>The proposal's id: the origin of the rendered spans.</summary>
    public const string ProposalId = "playground";

    public bool TooLarge { get; private init; }

    public string? Message { get; private init; }

    public ImmutableArray<AgentEditParseError> ParseErrors { get; private init; } = [];

    /// <summary>A problem other than the document's syntax: an edit the library refuses, a preserve pattern that is not a regular expression.</summary>
    public string? Error { get; private init; }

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

    /// <summary>Per change id, the text it replaces and its replacement, widened to whole words (design D2).</summary>
    public ImmutableDictionary<string, ShownChange> Shown { get; private init; } = ImmutableDictionary<string, ShownChange>.Empty;

    /// <summary>Null when the action is allowed on the shown proposal, else the library's reason.</summary>
    public string? Refusal(ReviewAction action) => Proposal is null ? "There is no proposal." : ReviewSteps.Check(Proposal, action);

    public static ReviewView Compute(ReviewInput input)
    {
        if (Limits.TooLarge(out var message, [input.Base, input.Edits, .. input.Actions.Select(action => action.Text)]))
        {
            return new ReviewView { TooLarge = true, Message = message };
        }

        var parsed = AgentEditJson.Parse(input.Edits);
        if (parsed.HasErrors)
        {
            return new ReviewView { ParseErrors = parsed.Errors };
        }

        Proposal proposal;
        try
        {
            var options = new AnchorOptions
            {
                AllowWhitespaceNormalization = input.WhitespaceNormalization,
                AllowFuzzy = input.Fuzzy,
                MatchThreshold = input.FuzzyThreshold,
            };
            proposal = Proposal.FromEdits(input.Base, parsed.Intents, parsed.Edits, options, new ProposalOptions { Id = ProposalId });
        }
        catch (ArgumentException e)
        {
            return new ReviewView { Error = e.Message };
        }

        var (brief, error) = Brief(input);
        try
        {
            proposal = proposal.WithBrief(brief);
        }
        catch (ArgumentException e)
        {
            error = e.Message;
        }

        var steps = ImmutableArray.CreateBuilder<ReviewStep>();
        foreach (var action in input.Actions)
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
            Rendered = proposal.Render(input.Applied ? PendingPolicy.AsBase : PendingPolicy.AsProposed),
            Steps = steps.ToImmutable(),
            Pieces = pieces,
            Shown = shown,
        };
    }

    private static (Brief Brief, string? Error) Brief(ReviewInput input)
    {
        var patterns = ImmutableArray.CreateBuilder<PreservePattern>();
        string? error = null;
        foreach (var pattern in input.Preserve)
        {
            try
            {
                patterns.Add(new PreservePattern(pattern.Name, pattern.Pattern));
            }
            catch (ArgumentException e)
            {
                error = $"The preserve pattern '{pattern.Name}' is not used: {e.Message}";
            }
        }

        return (new Brief { Protect = input.Protect, Scope = input.Scope, Preserve = patterns.ToImmutable() }, error);
    }
}
