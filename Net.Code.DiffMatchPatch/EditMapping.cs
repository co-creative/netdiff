namespace Net.Code.DiffMatchPatch;

/// <summary>
/// The result of <see cref="ChangeSet.MapThrough"/> for one edit.
/// Two mappings are equal when their edits, outcomes, mapped edits and conflicting edits are equal.
/// </summary>
public sealed record EditMapping
{
    internal EditMapping(TextEdit edit, EditMappingOutcome outcome, TextEdit? mappedEdit, ImmutableArray<TextEdit> conflictingEdits)
    {
        Edit = edit;
        Outcome = outcome;
        MappedEdit = mappedEdit;
        ConflictingEdits = conflictingEdits;
    }

    /// <summary>The edit of the change set that was mapped, over the base.</summary>
    public TextEdit Edit { get; }

    /// <summary>Whether the edit was mapped, is already applied by the other change set, or conflicts with it.</summary>
    public EditMappingOutcome Outcome { get; }

    /// <summary>
    /// For <see cref="EditMappingOutcome.Mapped"/>: the same change over the other change set's new text. Otherwise <see langword="null"/>.
    /// </summary>
    public TextEdit? MappedEdit { get; }

    /// <summary>
    /// The edits of the other change set that this edit conflicts with directly, in order; empty for <see cref="EditMappingOutcome.Mapped"/>.
    /// </summary>
    public ImmutableArray<TextEdit> ConflictingEdits { get; }

    /// <summary>Whether <paramref name="other"/> has the same edit, outcome and mapped edit, and equal conflicting edits.</summary>
    /// <param name="other">The mapping to compare with.</param>
    public bool Equals(EditMapping? other)
        => other is not null && Edit == other.Edit && Outcome == other.Outcome && MappedEdit == other.MappedEdit
        && ConflictingEdits.SequenceEqual(other.ConflictingEdits);

    /// <summary>A hash code computed from the values and the conflicting edits.</summary>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Edit);
        hash.Add(Outcome);
        hash.Add(MappedEdit);
        foreach (var edit in ConflictingEdits)
            hash.Add(edit);
        return hash.ToHashCode();
    }
}
