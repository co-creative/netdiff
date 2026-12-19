namespace Net.Code.DiffMatchPatch.Review;

public sealed partial record Proposal
{
    /// <summary>
    /// Render the base with the decided changes applied: accepted and modified changes always; pending changes only with
    /// <see cref="PendingPolicy.AsProposed"/>, and not when they are in a choice group where nothing is chosen; rejected,
    /// superseded, stale and already applied changes never.
    /// </summary>
    /// <param name="policy">How pending changes are rendered.</param>
    /// <returns>
    /// The rendered text with the origin of every character: <see cref="ChangeOrigin"/> for the text of a rendered change,
    /// and for the rest the origin the base gives it (<see cref="BaseOrigin"/> for a base given as a string).
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="policy"/> is not a defined <see cref="PendingPolicy"/>.</exception>
    public AttributedText Render(PendingPolicy policy)
    {
        if (policy is not (PendingPolicy.AsBase or PendingPolicy.AsProposed))
            throw new ArgumentOutOfRangeException(nameof(policy), policy, "Unknown pending policy.");

        // The rendered changes do not overlap: changes outside choice groups never do, and a group renders at most one.
        var changes = Changes;
        var undecidedGroups = new bool[_index.GroupChanges.Length];
        for (var g = 0; g < undecidedGroups.Length; g++)
            undecidedGroups[g] = ChosenIn(g) < 0;

        var rendered = new List<ProposedChange>();
        var length = Base.Length;
        for (var c = 0; c < changes.Length; c++)
        {
            var change = changes[c];
            var render = change.State switch
            {
                ChangeState.Accepted or ChangeState.Modified => true,
                ChangeState.Pending => policy == PendingPolicy.AsProposed && (_index.ChangeGroup[c] < 0 || !undecidedGroups[_index.ChangeGroup[c]]),
                _ => false,
            };
            if (!render) continue;
            rendered.Add(change);
            length += change.NewText.Length - change.Length;
        }

        // One pass builds the text and its spans: a span per rendered change, and the base's spans between them.
        var text = new AttributedTextBuilder(_attributedBase, length, 2 * rendered.Count + _attributedBase.Spans.Length);
        var position = 0;
        foreach (var change in rendered)
        {
            text.AppendBase(position, change.Start - position);
            text.Append(change.NewText, new ChangeOrigin(Id, change.Id, change.IntentId, change.State, change.Decision));
            position = change.End;
        }
        text.AppendBase(position, Base.Length - position);
        return text.ToAttributedText();
    }

    /// <summary>The text the decisions so far give: <see cref="Render"/> with <see cref="PendingPolicy.AsBase"/>.</summary>
    /// <returns>The base with the accepted and modified changes applied.</returns>
    public string Apply() => Render(PendingPolicy.AsBase).Text;

    /// <summary>The text accepting every undecided change would give: <see cref="Render"/> with <see cref="PendingPolicy.AsProposed"/>.</summary>
    /// <returns>The base with the accepted, modified and pending changes applied, except pending changes of undecided choice groups.</returns>
    public string Preview() => Render(PendingPolicy.AsProposed).Text;
}
