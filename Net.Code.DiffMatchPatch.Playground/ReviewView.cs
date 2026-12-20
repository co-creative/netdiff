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
}

/// <summary>One decision: its kind, the change or intent id, and for <see cref="ReviewActionKind.Modify"/> the new text.</summary>
public sealed record ReviewAction(ReviewActionKind Kind, string Id, string Text = "");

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
}

/// <summary>
/// The Review tab's view model (design D8): the document parsed with <see cref="AgentEditJson.Parse"/>, anchored with
/// <see cref="Proposal.FromEdits(string, IEnumerable{Intent}, IEnumerable{AgentEdit}, AnchorOptions?, ProposalOptions?)"/>,
/// the brief set, the decisions replayed; then the report, the feedback for the agent and the rendered text with the
/// origin of every span. Decisions the library refuses, or on ids that do not exist, are skipped and listed in
/// <see cref="Ignored"/>.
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

    public ImmutableArray<ReviewAction> Ignored { get; private init; } = [];

    /// <summary>Null when the action is allowed on the shown proposal, else the library's reason.</summary>
    public string? Refusal(ReviewAction action) => Proposal is null ? "There is no proposal." : Check(Proposal, action);

    public static ReviewView Compute(ReviewInput input)
    {
        if (Limits.TooLarge(out var message, input.Base, input.Edits))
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

        var ignored = ImmutableArray.CreateBuilder<ReviewAction>();
        foreach (var action in input.Actions)
        {
            if (Check(proposal, action) is null)
            {
                proposal = Apply(proposal, action);
            }
            else
            {
                ignored.Add(action);
            }
        }

        return new ReviewView
        {
            Error = error,
            Proposal = proposal,
            Report = proposal.Review(),
            Feedback = proposal.AnchorReport.ToFeedback(),
            Rendered = proposal.Render(input.Applied ? PendingPolicy.AsBase : PendingPolicy.AsProposed),
            Ignored = ignored.ToImmutable(),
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

    private static bool Exists(Proposal proposal, ReviewAction action) => action.Kind switch
    {
        ReviewActionKind.AcceptIntent or ReviewActionKind.RejectIntent or ReviewActionKind.ReopenIntent or ReviewActionKind.Split
            => proposal.Intents.Any(intent => intent.Id == action.Id),
        _ => proposal.Changes.Any(change => change.Id == action.Id),
    };

    private static string? Check(Proposal proposal, ReviewAction action)
    {
        if (!Exists(proposal, action))
        {
            return $"There is no {(action.Kind >= ReviewActionKind.AcceptIntent ? "intent" : "change")} '{action.Id}'.";
        }

        string? reason;
        var allowed = action.Kind switch
        {
            ReviewActionKind.Accept => proposal.CanAccept(action.Id, out reason),
            ReviewActionKind.Reject => proposal.CanReject(action.Id, out reason),
            ReviewActionKind.Modify => proposal.CanModify(action.Id, out reason),
            ReviewActionKind.Reopen => proposal.CanReopen(action.Id, out reason),
            ReviewActionKind.Choose => proposal.CanChoose(action.Id, out reason),
            ReviewActionKind.AcceptIntent => proposal.CanAcceptIntent(action.Id, out reason),
            ReviewActionKind.RejectIntent => proposal.CanRejectIntent(action.Id, out reason),
            ReviewActionKind.ReopenIntent => proposal.CanReopenIntent(action.Id, out reason),
            _ => proposal.CanSplit(action.Id, out reason),
        };
        return allowed ? null : reason;
    }

    private static Proposal Apply(Proposal proposal, ReviewAction action) => action.Kind switch
    {
        ReviewActionKind.Accept => proposal.Accept(action.Id),
        ReviewActionKind.Reject => proposal.Reject(action.Id),
        ReviewActionKind.Modify => proposal.Modify(action.Id, action.Text),
        ReviewActionKind.Reopen => proposal.Reopen(action.Id),
        ReviewActionKind.Choose => proposal.Choose(action.Id),
        ReviewActionKind.AcceptIntent => proposal.AcceptIntent(action.Id),
        ReviewActionKind.RejectIntent => proposal.RejectIntent(action.Id),
        ReviewActionKind.ReopenIntent => proposal.ReopenIntent(action.Id),
        _ => proposal.Split(action.Id),
    };
}
