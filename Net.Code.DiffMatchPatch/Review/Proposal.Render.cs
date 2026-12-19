namespace Net.Code.DiffMatchPatch.Review;

public sealed partial record Proposal
{
    /// <summary>
    /// Render the base with the decided changes applied: accepted and modified changes always; pending changes only with
    /// <see cref="PendingPolicy.AsProposed"/>, and not when they are in a choice group where nothing is chosen; rejected,
    /// superseded, stale and already applied changes never.
    /// </summary>
    /// <param name="policy">How pending changes are rendered.</param>
    /// <returns>The rendered text.</returns>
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

        var text = new StringBuilder(length);
        var position = 0;
        foreach (var change in rendered)
        {
            text.Append(Base, position, change.Start - position);
            text.Append(change.NewText);
            position = change.End;
        }
        text.Append(Base, position, Base.Length - position);
        return new AttributedText(text.ToString());
    }

    /// <summary>The text the decisions so far give: <see cref="Render"/> with <see cref="PendingPolicy.AsBase"/>.</summary>
    /// <returns>The base with the accepted and modified changes applied.</returns>
    public string Apply() => Render(PendingPolicy.AsBase).Text;

    /// <summary>The text accepting every undecided change would give: <see cref="Render"/> with <see cref="PendingPolicy.AsProposed"/>.</summary>
    /// <returns>The base with the accepted, modified and pending changes applied, except pending changes of undecided choice groups.</returns>
    public string Preview() => Render(PendingPolicy.AsProposed).Text;
}
