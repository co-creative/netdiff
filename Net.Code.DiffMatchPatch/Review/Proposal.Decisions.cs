using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch.Review;

public sealed partial record Proposal
{
    /// <summary>Accept a change as proposed.</summary>
    /// <param name="changeId">The id of the change.</param>
    /// <param name="metadata">What the application records with the decision, or <see langword="null"/>.</param>
    /// <returns>The proposal with the change <see cref="ChangeState.Accepted"/>; this proposal when it already is accepted or modified.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="changeId"/> is null.</exception>
    /// <exception cref="ArgumentException">The proposal has no change with that id.</exception>
    /// <exception cref="InvalidOperationException">The decision is not allowed; <see cref="CanAccept"/> gives the reason.</exception>
    public Proposal Accept(string changeId, DecisionMetadata? metadata = null) => Commit(PlanAccept(ChangeIndexOf(changeId), metadata));

    /// <summary>Whether <see cref="Accept"/> is allowed for a change.</summary>
    /// <param name="changeId">The id of the change.</param>
    /// <param name="reason">When it is not allowed, why: the message of the exception <see cref="Accept"/> would throw.</param>
    /// <returns>Whether <see cref="Accept"/> would succeed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="changeId"/> is null.</exception>
    /// <exception cref="ArgumentException">The proposal has no change with that id.</exception>
    public bool CanAccept(string changeId, [NotNullWhen(false)] out string? reason) => Check(PlanAccept(ChangeIndexOf(changeId), null), out reason);

    /// <summary>Reject a change.</summary>
    /// <param name="changeId">The id of the change.</param>
    /// <param name="metadata">What the application records with the decision, or <see langword="null"/>.</param>
    /// <returns>
    /// The proposal with the change <see cref="ChangeState.Rejected"/>. When the change was the chosen change of a choice
    /// group, the group's superseded changes are pending again.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="changeId"/> is null.</exception>
    /// <exception cref="ArgumentException">The proposal has no change with that id.</exception>
    /// <exception cref="InvalidOperationException">The decision is not allowed; <see cref="CanReject"/> gives the reason.</exception>
    public Proposal Reject(string changeId, DecisionMetadata? metadata = null) => Commit(PlanReject(ChangeIndexOf(changeId), metadata));

    /// <summary>Whether <see cref="Reject"/> is allowed for a change.</summary>
    /// <param name="changeId">The id of the change.</param>
    /// <param name="reason">When it is not allowed, why: the message of the exception <see cref="Reject"/> would throw.</param>
    /// <returns>Whether <see cref="Reject"/> would succeed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="changeId"/> is null.</exception>
    /// <exception cref="ArgumentException">The proposal has no change with that id.</exception>
    public bool CanReject(string changeId, [NotNullWhen(false)] out string? reason) => Check(PlanReject(ChangeIndexOf(changeId), null), out reason);

    /// <summary>
    /// Accept a change with a replacement the reviewer wrote. The proposed replacement is kept as <see cref="ProposedChange.ProposedText"/>.
    /// </summary>
    /// <param name="changeId">The id of the change.</param>
    /// <param name="newText">The reviewer's replacement for the change's range.</param>
    /// <param name="metadata">What the application records with the decision, or <see langword="null"/>.</param>
    /// <returns>The proposal with the change <see cref="ChangeState.Modified"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="changeId"/> or <paramref name="newText"/> is null.</exception>
    /// <exception cref="ArgumentException">The proposal has no change with that id.</exception>
    /// <exception cref="InvalidOperationException">The decision is not allowed; <see cref="CanModify"/> gives the reason.</exception>
    public Proposal Modify(string changeId, string newText, DecisionMetadata? metadata = null)
    {
        var index = ChangeIndexOf(changeId);
        if (newText is null) throw new ArgumentNullException(nameof(newText));
        return Commit(PlanModify(index, newText, metadata));
    }

    /// <summary>Whether <see cref="Modify"/> is allowed for a change.</summary>
    /// <param name="changeId">The id of the change.</param>
    /// <param name="reason">When it is not allowed, why: the message of the exception <see cref="Modify"/> would throw.</param>
    /// <returns>Whether <see cref="Modify"/> would succeed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="changeId"/> is null.</exception>
    /// <exception cref="ArgumentException">The proposal has no change with that id.</exception>
    public bool CanModify(string changeId, [NotNullWhen(false)] out string? reason) => Check(PlanModify(ChangeIndexOf(changeId), string.Empty, null), out reason);

    /// <summary>Take back the decision on a change.</summary>
    /// <param name="changeId">The id of the change.</param>
    /// <param name="metadata">What the application records with the decision, or <see langword="null"/>.</param>
    /// <returns>
    /// The proposal with the change <see cref="ChangeState.Pending"/> and its proposed replacement; this proposal when it
    /// already is pending. When the change was the chosen change of a choice group, the whole group is pending again.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="changeId"/> is null.</exception>
    /// <exception cref="ArgumentException">The proposal has no change with that id.</exception>
    /// <exception cref="InvalidOperationException">The decision is not allowed; <see cref="CanReopen"/> gives the reason.</exception>
    public Proposal Reopen(string changeId, DecisionMetadata? metadata = null) => Commit(PlanReopen(ChangeIndexOf(changeId), metadata));

    /// <summary>Whether <see cref="Reopen"/> is allowed for a change.</summary>
    /// <param name="changeId">The id of the change.</param>
    /// <param name="reason">When it is not allowed, why: the message of the exception <see cref="Reopen"/> would throw.</param>
    /// <returns>Whether <see cref="Reopen"/> would succeed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="changeId"/> is null.</exception>
    /// <exception cref="ArgumentException">The proposal has no change with that id.</exception>
    public bool CanReopen(string changeId, [NotNullWhen(false)] out string? reason) => Check(PlanReopen(ChangeIndexOf(changeId), null), out reason);

    /// <summary>
    /// Choose one change of a choice group: the change is accepted, and the group's other pending, accepted and modified
    /// changes become <see cref="ChangeState.Superseded"/>. Rejected changes stay rejected.
    /// </summary>
    /// <param name="changeId">The id of the change.</param>
    /// <param name="metadata">What the application records with the decision, or <see langword="null"/>.</param>
    /// <returns>The proposal with the change chosen; this proposal when it already is.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="changeId"/> is null.</exception>
    /// <exception cref="ArgumentException">The proposal has no change with that id.</exception>
    /// <exception cref="InvalidOperationException">The decision is not allowed; <see cref="CanChoose"/> gives the reason.</exception>
    public Proposal Choose(string changeId, DecisionMetadata? metadata = null) => Commit(PlanChoose(ChangeIndexOf(changeId), metadata));

    /// <summary>Whether <see cref="Choose"/> is allowed for a change.</summary>
    /// <param name="changeId">The id of the change.</param>
    /// <param name="reason">When it is not allowed, why: the message of the exception <see cref="Choose"/> would throw.</param>
    /// <returns>Whether <see cref="Choose"/> would succeed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="changeId"/> is null.</exception>
    /// <exception cref="ArgumentException">The proposal has no change with that id.</exception>
    public bool CanChoose(string changeId, [NotNullWhen(false)] out string? reason) => Check(PlanChoose(ChangeIndexOf(changeId), null), out reason);

    /// <summary>Set the state of a change without the decision rules; for the states only a rebase sets.</summary>
    internal Proposal WithState(string changeId, ChangeState state)
    {
        var index = ChangeIndexOf(changeId);
        return WithDecisions(_decisions.SetItem(_proposed[index].Id, new ChangeDecision(state, null, null)));
    }

    private Outcome PlanAccept(int c, DecisionMetadata? metadata)
    {
        var state = StateAt(c);
        if (state is ChangeState.Stale or ChangeState.AlreadyApplied or ChangeState.Superseded)
            return Refuse($"The change '{IdAt(c)}' is {state} and cannot be accepted.");
        if (state is ChangeState.Accepted or ChangeState.Modified)
            return Unchanged;
        if (_index.ChangeGroup[c] >= 0)
            return Refuse($"The change '{IdAt(c)}' is in the choice group '{_proposed[c].ChoiceKey}'; use Choose to accept one of its alternatives.");
        return Decide(metadata, [(c, ChangeState.Accepted, null)]);
    }

    private Outcome PlanReject(int c, DecisionMetadata? metadata)
    {
        var state = StateAt(c);
        if (state is ChangeState.AlreadyApplied or ChangeState.Superseded)
            return Refuse($"The change '{IdAt(c)}' is {state} and cannot be rejected.");
        if (state is ChangeState.Rejected)
            return Unchanged;
        var updates = new List<(int, ChangeState, string?)> { (c, ChangeState.Rejected, null) };
        if (state is ChangeState.Accepted or ChangeState.Modified)
            ReopenSuperseded(c, updates);
        return Decide(metadata, updates);
    }

    private Outcome PlanModify(int c, string newText, DecisionMetadata? metadata)
    {
        var state = StateAt(c);
        if (state is ChangeState.Stale or ChangeState.AlreadyApplied or ChangeState.Superseded)
            return Refuse($"The change '{IdAt(c)}' is {state} and cannot be modified.");
        var accepted = state is ChangeState.Accepted or ChangeState.Modified;
        if (_index.ChangeGroup[c] >= 0 && !accepted)
            return Refuse($"The change '{IdAt(c)}' is in the choice group '{_proposed[c].ChoiceKey}' and is not chosen; choose it with Choose before modifying it.");
        return Decide(metadata, [(c, ChangeState.Modified, newText)]);
    }

    private Outcome PlanReopen(int c, DecisionMetadata? metadata)
    {
        var state = StateAt(c);
        if (state is ChangeState.Stale or ChangeState.AlreadyApplied)
            return Refuse($"The change '{IdAt(c)}' is {state} and cannot be reopened.");
        if (state is ChangeState.Superseded)
            return Refuse($"The change '{IdAt(c)}' is Superseded; reopen the chosen change of the choice group '{_proposed[c].ChoiceKey}' instead.");
        if (state is ChangeState.Pending)
            return Unchanged;
        var updates = new List<(int, ChangeState, string?)> { (c, ChangeState.Pending, null) };
        if (state is ChangeState.Accepted or ChangeState.Modified)
            ReopenSuperseded(c, updates);
        return Decide(metadata, updates);
    }

    private Outcome PlanChoose(int c, DecisionMetadata? metadata)
    {
        var group = _index.ChangeGroup[c];
        if (group < 0)
            return Refuse($"The change '{IdAt(c)}' is not in a choice group; use Accept.");
        var state = StateAt(c);
        if (state is ChangeState.Stale or ChangeState.AlreadyApplied)
            return Refuse($"The change '{IdAt(c)}' is {state} and cannot be chosen.");
        if (state is ChangeState.Accepted or ChangeState.Modified)
            return Unchanged;
        var updates = new List<(int, ChangeState, string?)> { (c, ChangeState.Accepted, null) };
        foreach (var other in _index.GroupChanges[group])
        {
            if (other != c && StateAt(other) is ChangeState.Pending or ChangeState.Accepted or ChangeState.Modified)
                updates.Add((other, ChangeState.Superseded, null));
        }
        return Decide(metadata, updates);
    }

    // When the chosen change of a group is taken back, nothing in the group is chosen, so nothing is superseded.
    private void ReopenSuperseded(int chosen, List<(int, ChangeState, string?)> updates)
    {
        var group = _index.ChangeGroup[chosen];
        if (group < 0) return;
        foreach (var other in _index.GroupChanges[group])
        {
            if (StateAt(other) == ChangeState.Superseded)
                updates.Add((other, ChangeState.Pending, null));
        }
    }

    private Outcome Decide(DecisionMetadata? metadata, IEnumerable<(int Change, ChangeState State, string? NewText)> updates)
    {
        var decisions = _decisions.ToBuilder();
        foreach (var (change, state, newText) in updates)
        {
            var id = IdAt(change);
            if (state == ChangeState.Pending && metadata is null)
                decisions.Remove(id);
            else
                decisions[id] = new ChangeDecision(state, newText, metadata);
        }
        return new Outcome(null, WithDecisions(decisions.ToImmutable()));
    }

    private Proposal WithDecisions(ImmutableDictionary<string, ChangeDecision> decisions)
        => new(Id, Base, BaseHash, Intents, _proposed, ChoiceGroups, _index, decisions);

    private Outcome Unchanged => new(null, this);

    private static Outcome Refuse(string reason) => new(reason, null);

    private static Proposal Commit(Outcome outcome) => outcome.Result ?? throw new InvalidOperationException(outcome.Reason);

    private static bool Check(Outcome outcome, [NotNullWhen(false)] out string? reason)
    {
        reason = outcome.Reason;
        return reason is null;
    }

    private ChangeState StateAt(int c) => _decisions.TryGetValue(_proposed[c].Id, out var decision) ? decision.State : ChangeState.Pending;

    private string IdAt(int c) => _proposed[c].Id;

    /// <summary>The result of planning a decision: the new proposal, or why the decision is refused.</summary>
    private readonly record struct Outcome(string? Reason, Proposal? Result);
}
