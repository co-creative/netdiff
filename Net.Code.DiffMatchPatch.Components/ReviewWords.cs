using System.Collections.Immutable;
using System.Globalization;
using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Components;

/// <summary>What the components say about a piece, a change or an intent.</summary>
public static class ReviewWords
{
    /// <summary>The value of an ARIA state.</summary>
    internal static string Aria(bool value) => value ? "true" : "false";

    /// <summary>A text cut to what a card shows.</summary>
    public static string Short(string text) => text.Length > 240 ? text[..237] + "…" : text;

    /// <summary>A count with its noun: "1 change", "2 changes".</summary>
    public static string Plural(int n, string noun) => string.Create(CultureInfo.InvariantCulture, $"{n} {noun}{(n == 1 ? "" : "s")}");

    /// <summary>How the edit of a change was placed, when its text was not there literally.</summary>
    public static string? Placed(ProposedChange change) => change.Origin switch
    {
        { Method: AnchorMethod.Fuzzy } origin => $"Placed by a close match ({origin.Score.ToString("P0", CultureInfo.InvariantCulture)} errors)",
        { Method: not AnchorMethod.Exact } => "Placed ignoring white space",
        _ => null,
    };

    /// <summary>What a marked piece of the text is.</summary>
    public static string PieceTitle(ReviewPiece piece) => piece.Kind switch
    {
        PieceKind.Deleted => "Would be replaced",
        PieceKind.Kept => "You kept this text",
        _ when piece.Alternative => "One of the alternatives",
        _ => piece.State == ChangeState.Pending ? "Proposed" : "Accepted",
    };

    /// <summary>The CSS classes of a marked piece of the text.</summary>
    public static string PieceClass(ReviewPiece piece, bool focus, bool isNew = false, bool related = false)
        => $"{piece.Kind.ToString().ToLowerInvariant()} {piece.State.ToString().ToLowerInvariant()}{(piece.Alternative ? " alternative" : "")}{(focus ? " focus" : related ? " related" : "")}{(isNew ? " new" : "")}";

    /// <summary>How far the decisions about a reason are.</summary>
    public static string Status(Proposal proposal, ReviewGroup group) => group.Intent is { } intent
        ? Status(proposal, intent, group.Changes)
        : group.Pending > 0 ? "To decide" : "Decided";

    private static string Status(Proposal proposal, Intent intent, ImmutableArray<ProposedChange> changes) => proposal.GetIntentStatus(intent.Id) switch
    {
        _ when changes.Any(change => change.State == ChangeState.Stale) => "Out of date",
        _ when changes.All(change => change.State == ChangeState.AlreadyApplied) => "Already in the text",
        IntentStatus.Pending or IntentStatus.Partial or IntentStatus.Blocked when Waits(proposal, intent, changes) => Waiting,
        IntentStatus.Pending => "To decide",
        IntentStatus.Accepted => "Accepted",
        IntentStatus.Rejected => "Rejected",
        IntentStatus.Partial => "Partly accepted",
        IntentStatus.Blocked => "Blocked",
        _ => "Not chosen",
    };

    /// <summary>What a change or an intent with an open request says.</summary>
    public const string Waiting = "Waiting for the agent";

    /// <summary>Whether the agent has to answer before there is something to decide in an intent.</summary>
    private static bool Waits(Proposal proposal, Intent intent, ImmutableArray<ProposedChange> changes)
        => proposal.RevisionRequests.Any(request => request.IntentId == intent.Id)
            || (changes.Where(change => change.State == ChangeState.Pending).ToList() is { Count: > 0 } pending
                && pending.All(change => proposal.RevisionRequests.Any(request => request.ChangeId == change.Id)));

    /// <summary>Whether the agent has to answer before a person decides on a change.</summary>
    public static bool Waits(Proposal proposal, ProposedChange change)
        => change.State == ChangeState.Pending && proposal.RevisionRequests.Any(request => request.ChangeId == change.Id || (request.IntentId is { } intent && request.ChangeId is null && intent == change.IntentId));

    /// <summary>What a decided change says; null while it is pending.</summary>
    public static string? State(ProposedChange change) => change.State switch
    {
        ChangeState.Pending => null,
        ChangeState.Modified => "Your wording",
        ChangeState.Superseded => "Not chosen",
        ChangeState.Stale => "Out of date",
        ChangeState.AlreadyApplied => "Already in the text",
        _ => change.State.ToString(),
    };

    /// <summary>The reason to decide on before this one, when this one cannot be accepted yet.</summary>
    public static string? Blocked(ReviewView view, ReviewGroup group)
        => group is { Intent: { } intent, Pending: > 0, IsChoice: false } && view.Refusal(new ReviewAction(ReviewActionKind.AcceptIntent, intent.Id)) is not null
            ? Requirement(view.Proposal!, intent)
            : null;

    private static string? Requirement(Proposal proposal, Intent intent) => intent.Requires
        .Where(id => proposal.GetIntentStatus(id) is not (IntentStatus.Accepted or IntentStatus.Partial))
        .Select(id => proposal.GetIntent(id).Description).FirstOrDefault();

    /// <summary>The items of the report that need a look, without the changes that are only pending or have no reason.</summary>
    public static List<ReviewItem> Attention(ReviewView view)
        => [.. view.Report!.Items.Where(item => item.Kind is not (ReviewItemKind.Pending or ReviewItemKind.Unclaimed))];

    /// <summary>What an item of the report is about.</summary>
    public static string Heading(ReviewItem item) => item.Kind switch
    {
        ReviewItemKind.Protected => "Touches protected text",
        ReviewItemKind.OutOfScope => "Outside what may change",
        ReviewItemKind.PatternChanged => "Changes text that must stay",
        ReviewItemKind.OutsideIntentRegion => "Outside the place its reason names",
        ReviewItemKind.UnanchoredEdit => "An edit without a place",
        ReviewItemKind.UnanchoredRegion => "A reason names a place that is not in the text",
        ReviewItemKind.Stale => "Out of date: the text changed here",
        ReviewItemKind.Fuzzy => "Placed by a close match",
        ReviewItemKind.WhitespaceNormalized => "Placed ignoring white space",
        _ => "Check this",
    };

    // An item on a change: quote the change, and name the rule of the brief. An edit without a place is nowhere in the
    // text or the changes: say what it wanted.
    /// <summary>An item of the report in words.</summary>
    public static string Explain(ReviewView view, ReviewItem item)
    {
        if (item.ChangeIds.Length > 0 && item.Kind is ReviewItemKind.Protected or ReviewItemKind.OutOfScope or ReviewItemKind.PatternChanged
            or ReviewItemKind.Stale or ReviewItemKind.Fuzzy or ReviewItemKind.WhitespaceNormalized or ReviewItemKind.OutsideIntentRegion)
        {
            var (old, proposed, _, _) = view.Shown[item.ChangeIds[0]];
            var rule = item.Kind == ReviewItemKind.PatternChanged ? $" ({item.Violation!.RuleName})" : "";
            return $"“{Short(old)}” → “{Short(proposed)}”{rule}";
        }

        if (item.Kind != ReviewItemKind.UnanchoredEdit || view.Proposal!.UnanchoredEdits.FirstOrDefault(edit => edit.Edit.Id == item.EditId) is not { } unanchored)
        {
            return item.Message;
        }

        var find = $"“{Short(unanchored.Edit.Find)}”";
        var problem = unanchored.Reason switch
        {
            UnanchoredReason.Ambiguous => $"{find} is in the text more than once, and the agent did not say which one it means",
            UnanchoredReason.NotFound => $"{find} is not in the text",
            UnanchoredReason.OccurrenceOutOfRange => $"{find} is not in the text that many times",
            UnanchoredReason.Overlaps => $"{find} overlaps another change",
            _ => $"the change of {find} names a reason the agent did not give",
        };
        return $"Edit {item.EditId}: {problem}.";
    }

    /// <summary>The reason and the id of the change that wrote a part of the result.</summary>
    public static string OriginOf(Proposal proposal, ChangeOrigin origin)
        => (origin.IntentId is { } id && proposal.Intents.FirstOrDefault(intent => intent.Id == id) is { } intent ? intent.Description : "No reason given") + $" ({origin.ChangeId})";
}
