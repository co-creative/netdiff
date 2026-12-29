using System.Collections.Immutable;
using System.Text.Json.Nodes;
using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Tool;

/// <summary>How an agent's operation runs.</summary>
internal sealed record AgentOptions
{
    /// <summary>The name of the agent, from the person's configuration.</summary>
    public string? Producer { get; init; }

    public string? Encoding { get; init; }

    /// <summary>Whether a stored proposal may be replaced.</summary>
    public bool Force { get; init; }

    /// <summary>Whether the proposal is stored; otherwise the edits are only checked.</summary>
    public bool Store { get; init; } = true;
}

/// <summary>
/// What an agent can do with a document (add-agent-review-loop): propose changes, answer the reviewer, and explain the
/// differences between two files. The commands and the MCP server share it. Nothing here decides on a change.
/// </summary>
internal static class AgentOperations
{
    /// <summary>Makes a proposal of an agent's edits (design D5: it never replaces a review).</summary>
    public static ShowReport Propose(ProposalStore store, string json, AgentOptions options)
    {
        var document = TextDocument.Read(store.Document, options.Encoding);
        var input = AgentInput.Parse(json, document.Text, options.Producer);
        if (input.Edits.IsEmpty)
        {
            throw new ToolException("There are no edits; nothing was stored.");
        }

        return Create(store, document, options, () => Proposal.FromEdits(document.Text, input.Intents, input.Edits));
    }

    /// <summary>Makes a proposal of the differences between two files, with an agent's reasons for them (design D10).</summary>
    public static ShowReport Explain(ProposalStore store, string other, string json, AgentOptions options)
    {
        var document = TextDocument.Read(store.Document, options.Encoding);
        var target = TextDocument.Read(other, options.Encoding);
        var input = AgentInput.Parse(json, document.Text, options.Producer);
        return Create(store, document, options, () => Proposal.FromText(document.Text, target.Text, input.Intents, input.Edits));
    }

    /// <summary>Corrects edits without a place and answers requests for a revision, in one step (design D4).</summary>
    public static ShowReport Revise(ProposalStore store, string json, AgentOptions options)
    {
        var document = TextDocument.Read(store.Document, options.Encoding);
        Proposal? revised = null;
        store.Update(stored =>
        {
            var proposal = stored is null ? store.Read() : store.Parse(stored);
            var input = AgentInput.Parse(json, proposal.Base, options.Producer);
            var (next, intents) = Checked(() => Answer(proposal, input));
            // The library has no way to change an intent of a proposal, and needs none: who wrote it is the tool's business.
            var changed = WithProducer(ProposalJson.Serialize(next), intents, options.Producer);
            revised = store.Parse(changed);
            return options.Store ? changed : null;
        });
        return ShowReport.Create(store, revised!, document.Text) with { Stored = options.Store };
    }

    private static ShowReport Create(ProposalStore store, TextDocument document, AgentOptions options, Func<Proposal> make)
    {
        if (!options.Force && store.Exists)
        {
            throw Reviewed(store);
        }

        var proposal = Checked(make);
        if (options.Store)
        {
            store.Create(proposal, options.Force, Reviewed);
        }

        return ShowReport.Create(store, proposal, document.Text) with { Stored = options.Store };
    }

    private static ToolException Reviewed(ProposalStore store)
        => new($"{store.Path} already holds a proposal for {store.Document}, and its decisions stay. Use 'revise' to correct its edits or to answer the reviewer; only a person removes or replaces a proposal.");

    // Every edit has something to answer, or nothing is changed. Gives the ids of the intents with new edits.
    private static (Proposal Proposal, HashSet<string> Intents) Answer(Proposal proposal, AgentInput input)
    {
        if (input.Edits.IsEmpty)
        {
            throw new ToolException("There are no edits; nothing was changed.");
        }

        var unanchored = proposal.UnanchoredEdits.Select(edit => edit.Edit.Id!).ToHashSet(StringComparer.Ordinal);
        var corrections = new List<AgentEdit>();
        var answers = new List<(string Target, AgentEdit Edit)>();
        foreach (var edit in input.Edits)
        {
            if (edit.Id is not null && unanchored.Contains(edit.Id))
            {
                corrections.Add(edit);
            }
            else
            {
                answers.Add((Target(proposal, edit), edit));
            }
        }

        // A change is part of its intent: when both are answered, the edits for the change are part of the intent's.
        var intents = answers.Select(answer => answer.Target).Where(target => IsIntent(proposal, target)).ToHashSet(StringComparer.Ordinal);
        var grouped = answers.Select(answer => IsIntent(proposal, answer.Target) || proposal.GetChange(answer.Target).IntentId is not { } intent || !intents.Contains(intent)
            ? answer
            : (Target: intent, Edit: answer.Edit with { IntentId = intent }));

        var touched = corrections.Select(edit => edit.IntentId).ToHashSet(StringComparer.Ordinal);
        var groups = grouped.GroupBy(answer => answer.Target, StringComparer.Ordinal)
            .Select(group => (Target: group.Key, Intent: IsIntent(proposal, group.Key) ? group.Key : proposal.GetChange(group.Key).IntentId, Edits: group.Select(answer => answer.Edit).ToList()))
            .ToList();
        var reasons = Reasons(proposal, input.Intents, groups.Select(group => group.Intent).OfType<string>().ToHashSet(StringComparer.Ordinal));
        foreach (var (target, intent, edits) in groups)
        {
            touched.Add(intent ?? "");
            proposal = proposal.Revise(target, edits, intent is null ? null : reasons.GetValueOrDefault(intent));
        }

        return (corrections.Count > 0 ? proposal.Reanchor(corrections) : proposal, touched);
    }

    // The reason that each answered intent gets. An agent does not think of the reason by itself, and once the request is
    // answered it is too late to ask: an answer without one is refused (readable-changes-and-reasons, design D8).
    private static Dictionary<string, RevisedReason> Reasons(Proposal proposal, ImmutableArray<Intent> given, HashSet<string> answered)
    {
        var reasons = new Dictionary<string, RevisedReason>(StringComparer.Ordinal);
        foreach (var intent in given)
        {
            if (!IsIntent(proposal, intent.Id))
            {
                throw new ToolException($"The proposal has no intent '{intent.Id}'; nothing was changed. A revision cannot add one.");
            }

            var current = proposal.GetIntent(intent.Id);
            // Who repeats the description means the same reason, also without its rationale.
            var reason = new RevisedReason(intent.Description) { Rationale = intent.Rationale ?? (intent.Description == current.Description ? current.Rationale : null) };
            if (!answered.Contains(intent.Id) && (reason.Description, reason.Rationale) != (current.Description, current.Rationale))
            {
                throw new ToolException($"The reason of '{intent.Id}' can only change with an answer to a request about it; nothing was changed.");
            }

            if (!reasons.TryAdd(intent.Id, reason))
            {
                throw new ToolException($"There are two reasons for '{intent.Id}'; nothing was changed.");
            }
        }

        var missing = answered.Where(id => !reasons.ContainsKey(id) && !IsDecidedInPart(proposal, id)).Select(proposal.GetIntent).ToList();
        return missing.Count == 0 ? reasons : throw new ToolException(
            "The answer needs the reason of what it changes; nothing was changed. Send the edits again with \"intents\", changed where the reason no longer fits the new text, or as it is:\n"
            + string.Join('\n', missing.Select(intent => $"  {intent.Id}: {intent.Description}{(intent.Rationale is null ? "" : $"\n      {intent.Rationale}")}")));
    }

    // Then the reason is that of a decision, and stays.
    private static bool IsDecidedInPart(Proposal proposal, string intentId)
        => proposal.Changes.Any(change => change.IntentId == intentId && change.State is ChangeState.Accepted or ChangeState.Modified or ChangeState.Rejected);

    // What an edit answers: the request it names, or the only request about a change of the intent it names.
    private static string Target(Proposal proposal, AgentEdit edit)
    {
        var requests = proposal.RevisionRequests;
        if (requests.Any(request => request.TargetId == edit.IntentId))
        {
            return edit.IntentId;
        }

        var changes = requests.Where(request => request.ChangeId is { } id && proposal.GetChange(id).IntentId == edit.IntentId)
            .Select(request => request.TargetId).Distinct(StringComparer.Ordinal).ToList();
        if (changes.Count == 1)
        {
            return changes[0];
        }

        var name = edit.Id is null ? $"An edit for '{edit.IntentId}'" : $"The edit '{edit.Id}' for '{edit.IntentId}'";
        var open = requests.Select(request => request.TargetId).Distinct(StringComparer.Ordinal).ToList();
        var ids = proposal.UnanchoredEdits.Select(unanchored => unanchored.Edit.Id!).ToList();
        throw new ToolException($"{name} answers nothing; nothing was changed. "
            + (open.Count == 0 ? "No revision was asked for" : $"To answer a request, set \"intentId\" to one of {string.Join(", ", open)}")
            + (ids.Count == 0 ? ", and every edit has its place." : $"; to correct an edit without a place, send it with its \"id\", one of {string.Join(", ", ids)}."));
    }

    private static bool IsIntent(Proposal proposal, string id) => proposal.Intents.Any(intent => intent.Id == id);

    private static string WithProducer(string json, HashSet<string> intents, string? producer)
    {
        var root = JsonNode.Parse(json)!;
        foreach (var intent in root["intents"]?.AsArray() ?? [])
        {
            if (intents.Contains((string)intent!["id"]!))
            {
                intent["producer"] = producer;
            }
        }

        return ProposalJson.Serialize(ProposalJson.Deserialize(root.ToJsonString()));
    }

    // The library refuses what does not fit together, such as two intents with one id: that is a mistake in the input.
    private static T Checked<T>(Func<T> action)
    {
        try
        {
            return action();
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException)
        {
            throw new ToolException($"{(e is ArgumentException { ParamName: { } name } ? e.Message.Replace($" (Parameter '{name}')", "", StringComparison.Ordinal) : e.Message)} Nothing was changed.", inner: e);
        }
    }
}
