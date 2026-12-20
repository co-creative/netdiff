using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch.Review;

public sealed partial record Proposal
{
    /// <summary>
    /// The status of an intent, derived from its changes and the intents it requires. Superseded changes are left out
    /// and stale changes count as pending; then the status is, in this order: <see cref="IntentStatus.Blocked"/> when a
    /// required intent is rejected, blocked or superseded; <see cref="IntentStatus.Superseded"/> when every change is
    /// superseded; <see cref="IntentStatus.Accepted"/> when every change is accepted, modified or already applied;
    /// <see cref="IntentStatus.Rejected"/> when every change is rejected; <see cref="IntentStatus.Pending"/> when every
    /// change is pending or stale, or the intent has no changes; otherwise <see cref="IntentStatus.Partial"/>.
    /// </summary>
    /// <param name="intentId">The id of the intent.</param>
    /// <returns>The status of the intent.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="intentId"/> is null.</exception>
    /// <exception cref="ArgumentException">The proposal has no intent with that id.</exception>
    public IntentStatus GetIntentStatus(string intentId) => StatusOf(IntentIndexOf(intentId), new Dictionary<int, IntentStatus>());

    /// <summary>
    /// Accept every pending change of an intent. The intent must have no stale change and no change in a choice group
    /// where nothing is chosen: the reviewer resolves those first. Rejected changes stay rejected.
    /// </summary>
    /// <param name="intentId">The id of the intent.</param>
    /// <param name="metadata">What the application records with the decision, or <see langword="null"/>.</param>
    /// <returns>The proposal with the intent's pending changes accepted; this proposal when it has none.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="intentId"/> is null.</exception>
    /// <exception cref="ArgumentException">The proposal has no intent with that id.</exception>
    /// <exception cref="InvalidOperationException">The decision is not allowed; <see cref="CanAcceptIntent"/> gives the reason.</exception>
    public Proposal AcceptIntent(string intentId, DecisionMetadata? metadata = null) => Commit(PlanAcceptIntent(IntentIndexOf(intentId), metadata));

    /// <summary>Whether <see cref="AcceptIntent"/> is allowed for an intent.</summary>
    /// <param name="intentId">The id of the intent.</param>
    /// <param name="reason">When it is not allowed, why: the message of the exception <see cref="AcceptIntent"/> would throw.</param>
    /// <returns>Whether <see cref="AcceptIntent"/> would succeed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="intentId"/> is null.</exception>
    /// <exception cref="ArgumentException">The proposal has no intent with that id.</exception>
    public bool CanAcceptIntent(string intentId, [NotNullWhen(false)] out string? reason) => Check(PlanAcceptIntent(IntentIndexOf(intentId), null), out reason);

    /// <summary>
    /// Reject every pending, accepted, modified and stale change of an intent. Superseded and already applied changes
    /// stay as they are.
    /// </summary>
    /// <param name="intentId">The id of the intent.</param>
    /// <param name="metadata">What the application records with the decision, or <see langword="null"/>.</param>
    /// <returns>The proposal with the intent's changes rejected; this proposal when there is nothing to reject.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="intentId"/> is null.</exception>
    /// <exception cref="ArgumentException">The proposal has no intent with that id.</exception>
    /// <exception cref="InvalidOperationException">The decision is not allowed; <see cref="CanRejectIntent"/> gives the reason.</exception>
    public Proposal RejectIntent(string intentId, DecisionMetadata? metadata = null) => Commit(PlanRejectIntent(IntentIndexOf(intentId), metadata));

    /// <summary>Whether <see cref="RejectIntent"/> is allowed for an intent.</summary>
    /// <param name="intentId">The id of the intent.</param>
    /// <param name="reason">When it is not allowed, why: the message of the exception <see cref="RejectIntent"/> would throw.</param>
    /// <returns>Whether <see cref="RejectIntent"/> would succeed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="intentId"/> is null.</exception>
    /// <exception cref="ArgumentException">The proposal has no intent with that id.</exception>
    public bool CanRejectIntent(string intentId, [NotNullWhen(false)] out string? reason) => Check(PlanRejectIntent(IntentIndexOf(intentId), null), out reason);

    /// <summary>
    /// Take back the decisions on every accepted, modified and rejected change of an intent. Superseded, stale and
    /// already applied changes stay as they are; when a change was the chosen change of a choice group, the whole group
    /// is pending again, and a rejected change of a group in which another change is chosen becomes
    /// <see cref="ChangeState.Superseded"/>.
    /// </summary>
    /// <param name="intentId">The id of the intent.</param>
    /// <param name="metadata">What the application records with the decision, or <see langword="null"/>.</param>
    /// <returns>The proposal with the intent's changes pending; this proposal when there is nothing to reopen.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="intentId"/> is null.</exception>
    /// <exception cref="ArgumentException">The proposal has no intent with that id.</exception>
    /// <exception cref="InvalidOperationException">The decision is not allowed; <see cref="CanReopenIntent"/> gives the reason.</exception>
    public Proposal ReopenIntent(string intentId, DecisionMetadata? metadata = null) => Commit(PlanReopenIntent(IntentIndexOf(intentId), metadata));

    /// <summary>Whether <see cref="ReopenIntent"/> is allowed for an intent.</summary>
    /// <param name="intentId">The id of the intent.</param>
    /// <param name="reason">When it is not allowed, why: the message of the exception <see cref="ReopenIntent"/> would throw.</param>
    /// <returns>Whether <see cref="ReopenIntent"/> would succeed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="intentId"/> is null.</exception>
    /// <exception cref="ArgumentException">The proposal has no intent with that id.</exception>
    public bool CanReopenIntent(string intentId, [NotNullWhen(false)] out string? reason) => Check(PlanReopenIntent(IntentIndexOf(intentId), null), out reason);

    /// <summary>
    /// Make an atomic intent divisible, so that its changes are decided one by one, and record that the reviewer split it
    /// in <see cref="Intent.SplitBy"/>.
    /// </summary>
    /// <param name="intentId">The id of the intent.</param>
    /// <param name="metadata">What the application records with the decision, or <see langword="null"/> for empty metadata.</param>
    /// <returns>The proposal with the intent divisible; this proposal when it already is.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="intentId"/> is null.</exception>
    /// <exception cref="ArgumentException">The proposal has no intent with that id.</exception>
    /// <exception cref="InvalidOperationException">The decision is not allowed; <see cref="CanSplit"/> gives the reason.</exception>
    public Proposal Split(string intentId, DecisionMetadata? metadata = null) => Commit(PlanSplit(IntentIndexOf(intentId), metadata));

    /// <summary>Whether <see cref="Split"/> is allowed for an intent.</summary>
    /// <param name="intentId">The id of the intent.</param>
    /// <param name="reason">When it is not allowed, why: the message of the exception <see cref="Split"/> would throw.</param>
    /// <returns>Whether <see cref="Split"/> would succeed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="intentId"/> is null.</exception>
    /// <exception cref="ArgumentException">The proposal has no intent with that id.</exception>
    public bool CanSplit(string intentId, [NotNullWhen(false)] out string? reason) => Check(PlanSplit(IntentIndexOf(intentId), null), out reason);

    private Outcome PlanAcceptIntent(int intent, DecisionMetadata? metadata)
    {
        var updates = new List<(int, ChangeState, string?)>();
        foreach (var c in _index.IntentChanges[intent])
        {
            var state = StateAt(c);
            if (state == ChangeState.Stale)
                return Refuse($"The intent '{Intents[intent].Id}' has the stale change '{IdAt(c)}'; reject it before accepting the intent.");
            var group = _index.ChangeGroup[c];
            if (group >= 0 && ChosenIn(group) < 0)
                return Refuse($"The intent '{Intents[intent].Id}' has the change '{IdAt(c)}' in the choice group '{_proposed[c].ChoiceKey}', where nothing is chosen; use Choose before accepting the intent.");
            if (state == ChangeState.Pending)
                updates.Add((c, ChangeState.Accepted, null));
        }
        return Decide(metadata, updates);
    }

    private Outcome PlanRejectIntent(int intent, DecisionMetadata? metadata)
    {
        var updates = new List<(int, ChangeState, string?)>();
        foreach (var c in _index.IntentChanges[intent])
        {
            var state = StateAt(c);
            if (state is ChangeState.Pending or ChangeState.Accepted or ChangeState.Modified or ChangeState.Stale)
                updates.Add((c, ChangeState.Rejected, null));
            if (state is ChangeState.Accepted or ChangeState.Modified)
                ReopenSuperseded(c, updates);
        }
        return Decide(metadata, updates);
    }

    private Outcome PlanReopenIntent(int intent, DecisionMetadata? metadata)
    {
        var updates = new List<(int, ChangeState, string?)>();
        foreach (var c in _index.IntentChanges[intent])
        {
            var state = StateAt(c);
            if (state is ChangeState.Accepted or ChangeState.Modified || (state == ChangeState.Rejected && !WasStale(c)))
                updates.Add((c, ChangeState.Pending, null));
            if (state is ChangeState.Accepted or ChangeState.Modified)
                ReopenSuperseded(c, updates);
        }
        SupersedeWhereChosen(updates);
        return Decide(metadata, updates);
    }

    private Outcome PlanSplit(int intent, DecisionMetadata? metadata)
    {
        if (Intents[intent].Cohesion == Cohesion.Divisible)
            return Unchanged;
        foreach (var dependant in _index.IntentDependants[intent])
        {
            if (HasAcceptedChanges(dependant))
                return Refuse(RequiredByAccepted(intent, dependant));
        }
        var split = Intents[intent] with { Cohesion = Cohesion.Divisible, SplitBy = metadata ?? new DecisionMetadata() };
        return new Outcome(null, new Proposal(Id, _attributedBase, BaseHash, Intents.SetItem(intent, split), _proposed, ChoiceGroups, _index, _decisions, _details));
    }

    /// <summary>
    /// Check the requirements after a decision: an intent that accepts changes needs each intent it requires to be
    /// accepted or partial, and so does every intent with accepted changes that requires a decided intent, directly or
    /// through other intents.
    /// </summary>
    private string? CheckRequirements(IEnumerable<int> accepting, IReadOnlyCollection<int> decided)
    {
        var statuses = new Dictionary<int, IntentStatus>();
        foreach (var intent in accepting)
        {
            foreach (var required in _index.IntentRequires[intent])
            {
                var status = StatusOf(required, statuses);
                if (status is not (IntentStatus.Accepted or IntentStatus.Partial))
                    return $"The intent '{Intents[intent].Id}' requires the intent '{Intents[required].Id}', which is {status}; accept '{Intents[required].Id}' first.";
            }
        }

        var seen = new HashSet<int>(decided);
        var queue = new Queue<int>(decided);
        while (queue.Count > 0)
        {
            var intent = queue.Dequeue();
            foreach (var dependant in _index.IntentDependants[intent])
            {
                if (HasAcceptedChanges(dependant) && StatusOf(intent, statuses) is not (IntentStatus.Accepted or IntentStatus.Partial))
                    return RequiredByAccepted(intent, dependant);
                if (seen.Add(dependant))
                    queue.Enqueue(dependant);
            }
        }
        return null;
    }

    private string RequiredByAccepted(int intent, int dependant)
        => $"The intent '{Intents[intent].Id}' is required by the intent '{Intents[dependant].Id}', which has accepted changes; reject or reopen '{Intents[dependant].Id}' first.";

    private bool HasAcceptedChanges(int intent)
        => _index.IntentChanges[intent].Any(c => StateAt(c) is ChangeState.Accepted or ChangeState.Modified);

    // The chosen change of a group, or -1 when nothing is chosen.
    private int ChosenIn(int group)
    {
        foreach (var c in _index.GroupChanges[group])
        {
            if (StateAt(c) is ChangeState.Accepted or ChangeState.Modified)
                return c;
        }
        return -1;
    }

    private IntentStatus StatusOf(int intent, Dictionary<int, IntentStatus> statuses)
    {
        if (statuses.TryGetValue(intent, out var known)) return known;

        var status = Compute();
        statuses[intent] = status;
        return status;

        IntentStatus Compute()
        {
            foreach (var required in _index.IntentRequires[intent])
            {
                if (StatusOf(required, statuses) is IntentStatus.Rejected or IntentStatus.Blocked or IntentStatus.Superseded)
                    return IntentStatus.Blocked;
            }

            var changes = _index.IntentChanges[intent];
            if (changes.Length == 0) return IntentStatus.Pending;
            int left = 0, accepted = 0, rejected = 0, pending = 0;
            foreach (var c in changes)
            {
                switch (StateAt(c))
                {
                    case ChangeState.Superseded: continue;
                    case ChangeState.Accepted or ChangeState.Modified or ChangeState.AlreadyApplied: accepted++; break;
                    case ChangeState.Rejected: rejected++; break;
                    default: pending++; break;
                }
                left++;
            }
            return left == 0 ? IntentStatus.Superseded
                : accepted == left ? IntentStatus.Accepted
                : rejected == left ? IntentStatus.Rejected
                : pending == left ? IntentStatus.Pending
                : IntentStatus.Partial;
        }
    }
}
