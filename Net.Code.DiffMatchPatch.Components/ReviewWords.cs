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

    /// <summary>What a marked piece of the text is.</summary>
    public static string PieceTitle(ReviewPiece piece) => piece.Kind switch
    {
        PieceKind.Deleted => "Would be replaced",
        PieceKind.Kept => "You kept this text",
        _ when piece.Alternative => "One of the alternatives",
        _ => piece.State == ChangeState.Pending ? "Proposed" : "Accepted",
    };

    /// <summary>The CSS classes of a marked piece of the text.</summary>
    public static string PieceClass(ReviewPiece piece, bool focus, bool isNew = false)
        => $"{piece.Kind.ToString().ToLowerInvariant()} {piece.State.ToString().ToLowerInvariant()}{(piece.Alternative ? " alternative" : "")}{(focus ? " focus" : "")}{(isNew ? " new" : "")}";

    internal static string Status(Proposal proposal, Intent intent, List<ProposedChange> changes) => proposal.GetIntentStatus(intent.Id) switch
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
    internal const string Waiting = "Waiting for the agent";

    /// <summary>Whether the agent has to answer before there is something to decide in an intent.</summary>
    internal static bool Waits(Proposal proposal, Intent intent, List<ProposedChange> changes)
        => proposal.RevisionRequests.Any(request => request.IntentId == intent.Id)
            || (changes.Where(change => change.State == ChangeState.Pending).ToList() is { Count: > 0 } pending
                && pending.All(change => proposal.RevisionRequests.Any(request => request.ChangeId == change.Id)));

    internal static string? State(ProposedChange change) => change.State switch
    {
        ChangeState.Pending => null,
        ChangeState.Modified => "Your wording",
        ChangeState.Superseded => "Not chosen",
        ChangeState.Stale => "Out of date",
        ChangeState.AlreadyApplied => "Already in the text",
        _ => change.State.ToString(),
    };

    internal static string? Requirement(Proposal proposal, Intent intent) => intent.Requires
        .Where(id => proposal.GetIntentStatus(id) is not (IntentStatus.Accepted or IntentStatus.Partial))
        .Select(id => proposal.GetIntent(id).Description).FirstOrDefault();

    internal static string Heading(ReviewItem item) => item.Kind switch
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
    internal static string Explain(ReviewView view, ReviewItem item)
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
