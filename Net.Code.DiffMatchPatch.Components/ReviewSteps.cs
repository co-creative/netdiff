using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Components;

/// <summary>Replays the steps of a review on its proposal and says what each did (review-tab-walkthrough, design D1).</summary>
public static class ReviewSteps
{
    private static readonly JsonWriterOptions Indented = new() { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>The proposal after a step, or the same proposal with the reason when the step does nothing.</summary>
    public static (Proposal Proposal, ReviewStep Step) Take(Proposal proposal, ReviewAction action)
    {
        var title = Title(proposal, action);
        if (action.Kind is not (ReviewActionKind.Correct or ReviewActionKind.Rebase or ReviewActionKind.SecondAgent))
        {
            return Check(proposal, action) is { } refusal
                ? (proposal, new ReviewStep(action, title, Problem: refusal))
                : (Apply(proposal, action), new ReviewStep(action, title));
        }

        try
        {
            var (next, note) = action.Kind switch
            {
                ReviewActionKind.Correct => Correct(proposal, action.Text),
                ReviewActionKind.Rebase => Rebase(proposal, action.Text),
                _ => SecondAgent(proposal, action.Text),
            };
            return (next, new ReviewStep(action, title, note));
        }
        catch (ArgumentException e)
        {
            return (proposal, new ReviewStep(action, title, Problem: e.Message));
        }
    }

    /// <summary>The prefix of the next agent's ids: <c>a2-</c> for the second agent, <c>a3-</c> for the third.</summary>
    public static string NextPrefix(Proposal proposal)
    {
        var n = 2;
        while (proposal.Intents.Any(intent => intent.Id.StartsWith(Prefix(n), StringComparison.Ordinal)))
        {
            n++;
        }

        return Prefix(n);

        static string Prefix(int n) => string.Create(CultureInfo.InvariantCulture, $"a{n}-");
    }

    /// <summary>What the reader starts from for an agent of their own.</summary>
    public const string AnswerDraft = """
        {
          "intents": [
            { "id": "i1", "description": "Why the text should change" }
          ],
          "edits": [
            { "intentId": "i1", "find": "text to replace", "replace": "new text" }
          ]
        }

        """;

    /// <summary>The edits without a place, as the agent wrote them, for the reader to correct.</summary>
    public static string CorrectionDraft(Proposal proposal)
    {
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer, Indented))
        {
            json.WriteStartObject();
            json.WriteStartArray("edits");
            foreach (var edit in proposal.UnanchoredEdits.Select(unanchored => unanchored.Edit))
            {
                json.WriteStartObject();
                json.WriteString("id", edit.Id);
                json.WriteString("intentId", edit.IntentId);
                Optional("before", edit.Before);
                json.WriteString("find", edit.Find);
                Optional("after", edit.After);
                json.WriteString("replace", edit.Replace);
                Optional("occurrence", edit.Occurrence == Occurrence.One ? null : edit.Occurrence.ToString());
                Optional("choiceKey", edit.ChoiceKey);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteEndObject();

            void Optional(string name, string? value)
            {
                if (value is not null)
                {
                    json.WriteString(name, value);
                }
            }
        }

        return Encoding.UTF8.GetString(buffer.ToArray()).ReplaceLineEndings("\n") + "\n";
    }

    private static (Proposal, string) Correct(Proposal proposal, string document)
    {
        var next = proposal.Reanchor(Parse(document).Edits);
        var placed = proposal.UnanchoredEdits.Length - next.UnanchoredEdits.Length;
        return (next, next.UnanchoredEdits.IsEmpty
            ? $"{Count(placed, "edit")} placed; every edit now has its place."
            : $"{Count(placed, "edit")} placed, {next.UnanchoredEdits.Length} still without a place.");
    }

    private static (Proposal, string) Rebase(Proposal proposal, string newBase)
    {
        var result = proposal.Rebase(newBase);
        var parts = new[]
        {
            Outcome(ChangeRebaseOutcome.Mapped, "kept"),
            Outcome(ChangeRebaseOutcome.Reanchored, "found again elsewhere"),
            Outcome(ChangeRebaseOutcome.AlreadyApplied, "already in the new text"),
            Outcome(ChangeRebaseOutcome.Stale, "out of date"),
        }.OfType<string>();
        return (result.Proposal, result.Changes.IsEmpty ? "No changes to move." : string.Join(", ", parts) + ".");

        string? Outcome(ChangeRebaseOutcome outcome, string text)
            => result.Changes.Count(change => change.Outcome == outcome) is var n and > 0 ? $"{Count(n, "change")} {text}" : null;
    }

    // FromEdits numbers every proposal's changes c1, c2, ..., and Merge refuses equal ids: the other agent's intents, changes
    // and edits get a prefix.
    private static (Proposal, string) SecondAgent(Proposal proposal, string document)
    {
        var answer = Parse(document);
        var prefix = NextPrefix(proposal);
        var other = Proposal.FromEdits(proposal.Base, answer.Intents, answer.Edits).WithIdPrefix(prefix);
        var before = proposal.ChoiceGroups.Length;
        var result = proposal.Merge(other);
        var added = other.Changes.Length - result.Duplicates.Length;
        var parts = new List<string> { $"{Count(added, "change")} added" };
        if (!result.Duplicates.IsEmpty)
        {
            parts.Add($"{result.Duplicates.Length} the same as before");
        }

        if (result.Proposal.ChoiceGroups.Length - before is var choices and > 0)
        {
            parts.Add($"{Count(choices, "conflict")} for you to choose");
        }

        if (!other.UnanchoredEdits.IsEmpty)
        {
            parts.Add($"{Count(other.UnanchoredEdits.Length, "edit")} without a place");
        }

        return (result.Proposal, string.Join(", ", parts) + ".");
    }

    private static AgentEditParseResult Parse(string document)
    {
        var parsed = AgentEditJson.Parse(document);
        return parsed.HasErrors ? throw new ArgumentException(string.Join(" ", parsed.Errors)) : parsed;
    }

    private static string Count(int n, string noun) => string.Create(CultureInfo.InvariantCulture, $"{n} {noun}{(n == 1 ? "" : "s")}");

    private static string Title(Proposal proposal, ReviewAction action)
    {
        return action.Kind switch
        {
            ReviewActionKind.Accept => $"Accepted {Change()}",
            ReviewActionKind.Reject => $"Rejected {Change()}",
            ReviewActionKind.Modify => $"Rewrote {Change()}",
            ReviewActionKind.Reopen => $"Reopened {Change()}",
            ReviewActionKind.Choose => $"Chose {Change()}",
            ReviewActionKind.AcceptIntent => $"Accepted all of {Intent()}",
            ReviewActionKind.RejectIntent => $"Rejected all of {Intent()}",
            ReviewActionKind.ReopenIntent => $"Reopened {Intent()}",
            ReviewActionKind.Split => $"Split {Intent()}",
            ReviewActionKind.Correct => "The agent corrected its edits",
            ReviewActionKind.Rebase => "The text changed",
            ReviewActionKind.SecondAgent => "Another agent answered",
            ReviewActionKind.AcceptUnexplained => "Accepted the changes without a reason",
            ReviewActionKind.RejectUnexplained => "Rejected the changes without a reason",
            ReviewActionKind.RequestRevision => $"Asked for a revision of {Target()}",
            ReviewActionKind.WithdrawRevision => $"Withdrew the request about {Target()}",
            _ => "Reopened the changes without a reason",
        };

        string Target() => proposal.Intents.Any(intent => intent.Id == action.Id) ? Intent() : Change();

        string Intent() => proposal.Intents.FirstOrDefault(intent => intent.Id == action.Id) is { } intent ? $"“{intent.Description}”" : action.Id;

        string Change() => ReviewPieces.Of(proposal).Shown.TryGetValue(action.Id, out var shown)
            ? shown.New.Length == 0 ? $"deleting “{Short(shown.Old)}”" : $"“{Short(shown.New)}”"
            : action.Id;
    }

    private static string Short(string text) => text.Length > 40 ? text[..37] + "…" : text;

    private static bool Exists(Proposal proposal, ReviewAction action) => action.Kind switch
    {
        ReviewActionKind.AcceptIntent or ReviewActionKind.RejectIntent or ReviewActionKind.ReopenIntent or ReviewActionKind.Split
            => proposal.Intents.Any(intent => intent.Id == action.Id),
        ReviewActionKind.RequestRevision or ReviewActionKind.WithdrawRevision
            => proposal.Intents.Any(intent => intent.Id == action.Id) || proposal.Changes.Any(change => change.Id == action.Id),
        _ => proposal.Changes.Any(change => change.Id == action.Id),
    };

    /// <summary>Null when the action is allowed on the proposal, else the reason.</summary>
    public static string? Check(Proposal proposal, ReviewAction action)
    {
        if (action.Kind is ReviewActionKind.AcceptUnexplained or ReviewActionKind.RejectUnexplained or ReviewActionKind.ReopenUnexplained)
        {
            return Unexplained(proposal, action.Kind).Count > 0 ? null : "There is no such change without a reason.";
        }

        if (!Exists(proposal, action))
        {
            return $"There is no {(action.Kind is ReviewActionKind.AcceptIntent or ReviewActionKind.RejectIntent or ReviewActionKind.ReopenIntent or ReviewActionKind.Split ? "intent" : "change")} '{action.Id}'.";
        }

        if (action.Kind == ReviewActionKind.WithdrawRevision)
        {
            return proposal.RevisionRequests.Any(request => request.TargetId == action.Id) ? null : $"No revision of '{action.Id}' was asked for.";
        }

        if (action.Kind == ReviewActionKind.RequestRevision)
        {
            return !proposal.CanRequestRevision(action.Id, out var refusal) ? refusal
                : string.IsNullOrWhiteSpace(action.Text) ? "Say what the revision should do." : null;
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

    // The changes without an intent the step decides: those the library lets a person decide one by one.
    private static List<string> Unexplained(Proposal proposal, ReviewActionKind kind) => [.. proposal.Changes
        .Where(change => change.IntentId is null && kind switch
        {
            ReviewActionKind.AcceptUnexplained => change.State == ChangeState.Pending && change.ChoiceKey is null,
            ReviewActionKind.RejectUnexplained => change.State == ChangeState.Pending,
            _ => change.State is ChangeState.Accepted or ChangeState.Modified or ChangeState.Rejected && change.StaleRange is null,
        })
        .Select(change => change.Id)];

    private static Proposal Apply(Proposal proposal, ReviewAction action)
    {
        var by = action.Decision;
        return action.Kind switch
        {
            ReviewActionKind.Accept => proposal.Accept(action.Id, by),
            ReviewActionKind.Reject => proposal.Reject(action.Id, by),
            ReviewActionKind.Modify => proposal.Modify(action.Id, action.Text, by),
            ReviewActionKind.Reopen => proposal.Reopen(action.Id, by),
            ReviewActionKind.Choose => proposal.Choose(action.Id, by),
            ReviewActionKind.AcceptIntent => proposal.AcceptIntent(action.Id, by),
            ReviewActionKind.RejectIntent => proposal.RejectIntent(action.Id, by),
            ReviewActionKind.ReopenIntent => proposal.ReopenIntent(action.Id, by),
            ReviewActionKind.Split => proposal.Split(action.Id, by),
            ReviewActionKind.RequestRevision => proposal.RequestRevision(action.Id, action.Text, by),
            ReviewActionKind.WithdrawRevision => proposal.WithdrawRevision(action.Id),
            ReviewActionKind.AcceptUnexplained => Unexplained(proposal, action.Kind).Aggregate(proposal, (next, id) => next.Accept(id, by)),
            ReviewActionKind.RejectUnexplained => Unexplained(proposal, action.Kind).Aggregate(proposal, (next, id) => next.Reject(id, by)),
            _ => Unexplained(proposal, action.Kind).Aggregate(proposal, (next, id) => next.Reopen(id, by)),
        };
    }
}
