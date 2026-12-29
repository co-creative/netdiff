using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Text.Json;

namespace Net.Code.DiffMatchPatch.Review;

public sealed partial record Proposal
{
    /// <summary>The open requests for a revision, in the order they were made.</summary>
    public ImmutableArray<RevisionRequest> RevisionRequests => _details.Requests;

    /// <summary>
    /// Ask the agent for a better version of a pending change, or of an intent with pending changes. The changes stay
    /// <see cref="ChangeState.Pending"/>. The request is withdrawn by itself when none of its changes is left to decide,
    /// and asking again about the same change or intent replaces the request.
    /// </summary>
    /// <param name="targetId">The id of the intent or the change; when an intent and a change have the same id, the intent.</param>
    /// <param name="comment">What the revision should do, in words for the agent.</param>
    /// <param name="metadata">What the application records with the request, or <see langword="null"/>.</param>
    /// <returns>The proposal with the request in <see cref="RevisionRequests"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="targetId"/> or <paramref name="comment"/> is null.</exception>
    /// <exception cref="ArgumentException">The proposal has no intent or change with that id, or <paramref name="comment"/> is empty or white space.</exception>
    /// <exception cref="InvalidOperationException">Nothing is pending; <see cref="CanRequestRevision"/> gives the reason.</exception>
    public Proposal RequestRevision(string targetId, string comment, DecisionMetadata? metadata = null)
    {
        var target = RevisionTarget(targetId);
        if (comment is null) throw new ArgumentNullException(nameof(comment));
        if (string.IsNullOrWhiteSpace(comment)) throw new ArgumentException("Say what the revision should do.", nameof(comment));
        if (RevisionRefusal(target) is { } reason) throw new InvalidOperationException(reason);
        return WithDetails(_details with
        {
            Requests = _details.Requests.RemoveAll(target.HasTarget).Add(new RevisionRequest(target.IntentId, target.ChangeId, comment, metadata)),
        });
    }

    /// <summary>Whether <see cref="RequestRevision"/> is allowed for a change or an intent.</summary>
    /// <param name="targetId">The id of the intent or the change.</param>
    /// <param name="reason">When it is not allowed, why: the message of the exception <see cref="RequestRevision"/> would throw.</param>
    /// <returns>Whether <see cref="RequestRevision"/> would succeed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="targetId"/> is null.</exception>
    /// <exception cref="ArgumentException">The proposal has no intent or change with that id.</exception>
    public bool CanRequestRevision(string targetId, [NotNullWhen(false)] out string? reason)
    {
        reason = RevisionRefusal(RevisionTarget(targetId));
        return reason is null;
    }

    /// <summary>Withdraw the request for a revision of a change or an intent; its changes stay as they are.</summary>
    /// <param name="targetId">The id of the intent or the change.</param>
    /// <returns>The proposal without the request; this proposal when there is none.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="targetId"/> is null.</exception>
    /// <exception cref="ArgumentException">The proposal has no intent or change with that id.</exception>
    public Proposal WithdrawRevision(string targetId)
    {
        var target = RevisionTarget(targetId);
        var requests = _details.Requests.RemoveAll(target.HasTarget);
        return requests.Length == _details.Requests.Length ? this : WithDetails(_details with { Requests = requests });
    }

    /// <summary>
    /// Answer a request for a revision: remove the changes it is about (the change, or the changes of the intent that are
    /// pending or stale) and anchor the new edits in their place, by the rules of
    /// <see cref="FromEdits(string, IEnumerable{Intent}, IEnumerable{AgentEdit}, AnchorOptions?, ProposalOptions?)"/>, with the
    /// options this proposal was anchored with, against the changes that stay. The new changes are pending, belong to
    /// the same intent and have ids the proposal did not use before; every other change and decision stays the same. An
    /// edit that does not anchor is listed in <see cref="UnanchoredEdits"/> and can be corrected with <see cref="Reanchor"/>;
    /// the changes it was to replace are gone. Where a new edit without a choice key overlaps an alternative of a
    /// removed change, it takes that change's place in the choice group. With a <paramref name="reason"/>, the intent gets
    /// that description and rationale, and the ones it had are added to its <see cref="Intent.EarlierReasons"/>.
    /// </summary>
    /// <param name="targetId">The id of the intent or the change a revision was asked of.</param>
    /// <param name="edits">
    /// The new edits, at least one. Their <see cref="AgentEdit.IntentId"/> is the id of the intent, or
    /// <paramref name="targetId"/>; for a change without an intent it can only be <paramref name="targetId"/>. Edits
    /// without an id get the next free ids <c>"e&lt;n&gt;"</c>.
    /// </param>
    /// <param name="reason">
    /// The new reason of the intent, or <see langword="null"/> to leave it as it is. It cannot change while a change of
    /// the intent is accepted, modified or rejected: that was decided on the reason as it is. The same reason is always
    /// allowed and changes nothing.
    /// </param>
    /// <returns>The revised proposal, without the request.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="targetId"/> or <paramref name="edits"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// The proposal has no intent or change with that id; there are no edits, or none of them changes anything; an edit
    /// is null or names another intent; an edit has the id of another edit or of an unanchored edit; or there is a
    /// <paramref name="reason"/> for a change without an intent.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// No revision of the change or intent was asked for, or the reason cannot change because part of the intent is decided.
    /// </exception>
    public Proposal Revise(string targetId, IEnumerable<AgentEdit> edits, RevisedReason? reason = null)
    {
        var target = RevisionTarget(targetId);
        if (edits is null) throw new ArgumentNullException(nameof(edits));
        if (!_details.Requests.Any(target.HasTarget))
            throw new InvalidOperationException($"No revision of '{targetId}' was asked for; ask for one with RequestRevision.");

        var intentId = target.IntentId ?? _proposed[ChangeIndexOf(targetId)].IntentId;
        var intents = reason is null ? Intents : WithReason(targetId, intentId, reason);
        var answer = AnswerEdits(targetId, intentId, edits);

        var removed = new HashSet<string>(UndecidedChanges(target).Select(IdAt), StringComparer.Ordinal);
        var kept = _proposed.Where(c => !removed.Contains(c.Id)).ToList();
        var retired = _details.RetiredChanges.SetItems(_proposed.Where(c => removed.Contains(c.Id)).Select(c => new KeyValuePair<string, string?>(c.Id, c.IntentId)));
        var openKeys = new HashSet<string>(_proposed.Where(c => removed.Contains(c.Id)).Select(c => c.ChoiceKey).OfType<string>(), StringComparer.Ordinal);

        // Stale and already applied changes have no place in the base of their own: nothing can overlap them.
        var placed = kept.Where(c => c.StaleRange is null && StateAt(_index.ChangeIndex[c.Id]) is not (ChangeState.Stale or ChangeState.AlreadyApplied));
        var anchoring = new EditAnchoring(new EditAnchorer(Base, _details.Options), Intents.Select(i => i.Id), placed, retired, openKeys);
        foreach (var edit in answer)
            anchoring.Anchor(edit);
        var added = anchoring.Finish(UsedChangeIds(retired), out var unanchored);
        if (added.Count == 0 && unanchored.IsEmpty)
            throw new ArgumentException("The edits change nothing: each replaces a text by the same text.", nameof(edits));

        // An alternative that is left alone is no choice any more.
        var keyCounts = kept.Concat(added).Where(c => c.ChoiceKey is not null).GroupBy(c => c.ChoiceKey!).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
        var changes = kept.Concat(added).Select(c => c.ChoiceKey is { } key && keyCounts[key] == 1 ? c with { ChoiceKey = null } : c);

        var details = _details with
        {
            Requests = _details.Requests.RemoveAll(target.HasTarget),
            RetiredChanges = retired,
            Unanchored = _details.Unanchored.AddRange(unanchored),
            Unclaimed = _details.Unclaimed.RemoveAll(removed.Contains).AddRange(WithoutIntent(added)),
        };
        return Create(_attributedBase, intents, changes, Id, details, _decisions.RemoveRange(removed)).WithoutSettledRequests();
    }

    /// <summary>
    /// The open requests as plain text an agent can act on: for each, what it is about, the reviewer's comment, the
    /// current old and new text of its changes (line breaks and tabs escaped as in JSON), and how to answer. An empty
    /// string when there is no open request.
    /// </summary>
    /// <returns>The feedback.</returns>
    public string GetRevisionFeedback()
    {
        if (_details.Requests.IsEmpty) return "";
        var text = new StringBuilder();
        text.Append(_details.Requests.Length == 1 ? "1 revision was" : $"{_details.Requests.Length.ToString(CultureInfo.InvariantCulture)} revisions were")
            .Append(" asked for. The new edits you send for a request replace all of its changes. Make them on the text as it is, without the proposed changes.\n");
        foreach (var request in _details.Requests)
        {
            text.Append('\n').Append(request.IntentId is null ? "Change " : "Intent ").Append(request.TargetId).Append(": ");
            AnchorReport.AppendQuoted(text, request.Comment);
            text.Append('\n');
            foreach (var change in UndecidedChanges(request).Select(ChangeAt))
            {
                text.Append("  change ").Append(change.Id).Append(", ").Append(Position(change)).Append(": ");
                AnchorReport.AppendQuoted(text, Base.Substring(change.Start, change.Length));
                text.Append(" -> ");
                AnchorReport.AppendQuoted(text, change.NewText);
                if (change.State == ChangeState.Stale) text.Append(" (out of date: the text changed here)");
                text.Append('\n');
            }
            text.Append("  To answer: send edits with \"intentId\": \"").Append(request.TargetId).Append('"');
            if (IntentIdOf(request) is { } intentId && DecidedChangeOf(intentId) is null)
            {
                text.Append(", and the reason of ").Append(intentId).Append(", changed where it no longer fits. It is now: ");
                AnchorReport.AppendQuoted(text, Intents[_index.IntentIndex[intentId]].Description);
            }
            text.Append(".\n");
        }
        return text.ToString();
    }

    /// <summary>
    /// The open requests as JSON for agents that take structured feedback:
    /// <c>{ "revisionRequests": [ { "target", "intentId", "changeId", "comment", "by", "changes": [ { "id", "line", "column", "old", "new", "choiceKey", "stale" } ] } ] }</c>.
    /// <c>target</c> is what the new edits name as their <c>intentId</c>; <c>intentId</c> or <c>changeId</c> says which of
    /// the two it is, <c>by</c> is the actor of the metadata, and <c>choiceKey</c> and <c>stale</c> are present when the
    /// change has a choice key or is stale. The array is empty when there is no open request.
    /// </summary>
    /// <returns>The feedback as a JSON object.</returns>
    public string GetRevisionFeedbackJson()
    {
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream))
        {
            json.WriteStartObject();
            json.WriteStartArray("revisionRequests");
            foreach (var request in _details.Requests)
            {
                json.WriteStartObject();
                json.WriteString("target", request.TargetId);
                json.WriteString(request.IntentId is null ? "changeId" : "intentId", request.TargetId);
                json.WriteString("comment", request.Comment);
                if (request.Metadata?.Actor is { } actor) json.WriteString("by", actor);
                json.WriteStartArray("changes");
                foreach (var change in UndecidedChanges(request).Select(ChangeAt))
                {
                    var (line, column) = LineAndColumn(change.Start);
                    json.WriteStartObject();
                    json.WriteString("id", change.Id);
                    json.WriteNumber("line", line);
                    json.WriteNumber("column", column);
                    json.WriteString("old", Base.AsSpan(change.Start, change.Length));
                    json.WriteString("new", change.NewText);
                    if (change.ChoiceKey is { } key) json.WriteString("choiceKey", key);
                    if (change.State == ChangeState.Stale) json.WriteBoolean("stale", true);
                    json.WriteEndObject();
                }
                json.WriteEndArray();
                json.WriteEndObject();
            }
            json.WriteEndArray();
            json.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>The intents with another reason for one of them; the same intents when it is the reason it has.</summary>
    private ImmutableArray<Intent> WithReason(string targetId, string? intentId, RevisedReason reason)
    {
        if (intentId is null)
            throw new ArgumentException($"The change '{targetId}' has no intent, so there is no reason to change.", nameof(reason));

        var intent = Intents[_index.IntentIndex[intentId]];
        var current = new RevisedReason(intent.Description) { Rationale = intent.Rationale };
        if (reason == current) return Intents;
        if (DecidedChangeOf(intentId) is { } decided)
            throw new InvalidOperationException($"The change '{decided}' of '{intentId}' is {StateAt(_index.ChangeIndex[decided])}, and that was decided on the reason as it is: keep the reason, or reopen the change first.");
        return Intents.Replace(intent, intent with { Description = reason.Description, Rationale = reason.Rationale, EarlierReasons = intent.EarlierReasons.Add(current) });
    }

    private string? IntentIdOf(RevisionRequest request) => request.IntentId ?? _proposed[_index.ChangeIndex[request.ChangeId!]].IntentId;

    /// <summary>A change of the intent someone decided on, or <see langword="null"/>.</summary>
    private string? DecidedChangeOf(string intentId)
        => _index.IntentChanges[_index.IntentIndex[intentId]].Where(c => StateAt(c) is ChangeState.Accepted or ChangeState.Modified or ChangeState.Rejected).Select(IdAt).FirstOrDefault();

    /// <summary>A request without its comment: what an id is about.</summary>
    private RevisionRequest RevisionTarget(string targetId)
    {
        if (targetId is null) throw new ArgumentNullException(nameof(targetId));
        return _index.IntentIndex.ContainsKey(targetId) ? new RevisionRequest(targetId, null, "", null)
            : _index.ChangeIndex.ContainsKey(targetId) ? new RevisionRequest(null, targetId, "", null)
            : throw new ArgumentException($"The proposal has no intent or change '{targetId}'.", nameof(targetId));
    }

    private string? RevisionRefusal(RevisionRequest target)
    {
        if (target.IntentId is { } intentId)
        {
            return _index.IntentChanges[_index.IntentIndex[intentId]].Any(c => StateAt(c) == ChangeState.Pending)
                ? null
                : $"The intent '{intentId}' has no pending change; reopen it before asking for a revision.";
        }

        var change = _index.ChangeIndex[target.ChangeId!];
        var state = StateAt(change);
        if (state == ChangeState.Pending) return null;
        // What can be reopened is decided in one place; its reason says why this change cannot.
        return PlanReopen(change, null).Reason
            ?? $"The change '{target.ChangeId}' is {state}; reopen the change before asking for a revision.";
    }

    /// <summary>The changes a request is about: its change, or those of its intent, that are pending or stale.</summary>
    private IEnumerable<int> UndecidedChanges(RevisionRequest request)
    {
        var changes = request.IntentId is { } intentId ? _index.IntentChanges[_index.IntentIndex[intentId]]
            : _index.ChangeIndex.TryGetValue(request.ChangeId!, out var change) ? [change]
            : Array.Empty<int>();
        return changes.Where(c => StateAt(c) is ChangeState.Pending or ChangeState.Stale);
    }

    /// <summary>This proposal without the requests that have nothing left to decide.</summary>
    private Proposal WithoutSettledRequests()
    {
        if (_details.Requests.IsEmpty) return this;
        var open = _details.Requests.RemoveAll(request => !UndecidedChanges(request).Any());
        return open.Length == _details.Requests.Length ? this : WithDetails(_details with { Requests = open });
    }

    /// <summary>The edits of an answer, checked, with an id and with the intent of what they revise.</summary>
    private List<AgentEdit> AnswerEdits(string targetId, string? intentId, IEnumerable<AgentEdit> edits)
    {
        var answer = edits.ToList();
        if (answer.Count == 0) throw new ArgumentException("There are no edits; a revision needs at least one.", nameof(edits));
        if (answer.Contains(null!)) throw new ArgumentException("The edits contain null.", nameof(edits));

        var ids = new HashSet<string>(_details.Unanchored.Select(u => u.Edit.Id!), StringComparer.Ordinal);
        foreach (var id in answer.Select(edit => edit.Id).OfType<string>())
        {
            if (!ids.Add(id)) throw new ArgumentException($"The proposal has an unanchored edit '{id}', or two edits have that id; correct an unanchored edit with Reanchor.", nameof(edits));
        }
        ids.UnionWith(_proposed.Select(c => c.Origin?.EditId).OfType<string>());

        var number = 0;
        for (var i = 0; i < answer.Count; i++)
        {
            var edit = answer[i];
            if (edit.IntentId != targetId && edit.IntentId != intentId)
                throw new ArgumentException($"An edit names '{edit.IntentId}', but this revises '{targetId}'.", nameof(edits));
            var id = edit.Id;
            while (id is null)
            {
                var free = "e" + (++number).ToString(CultureInfo.InvariantCulture);
                if (ids.Add(free)) id = free;
            }
            answer[i] = edit with { Id = id, IntentId = intentId ?? targetId };
        }
        return answer;
    }

    /// <summary>The ids no new change may get: those of the changes, and those a revision removed.</summary>
    private HashSet<string> UsedChangeIds(ImmutableDictionary<string, string?> retired)
        => new(_proposed.Select(c => c.Id).Concat(retired.Keys), StringComparer.Ordinal);

    private static IEnumerable<string> WithoutIntent(IEnumerable<ProposedChange> changes) => changes.Where(c => c.IntentId is null).Select(c => c.Id);
}
