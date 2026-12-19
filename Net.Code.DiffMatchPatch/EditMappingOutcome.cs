namespace Net.Code.DiffMatchPatch;

/// <summary>What <see cref="ChangeSet.MapThrough"/> found for one edit.</summary>
public enum EditMappingOutcome
{
    /// <summary>The edit conflicts with no edit of the other change set; <see cref="EditMapping.MappedEdit"/> is the same change at its new place.</summary>
    Mapped,

    /// <summary>
    /// The edit conflicts only with edits of the other change set that, together with it, produce the same text;
    /// the other change set already makes this change.
    /// </summary>
    AlreadyApplied,

    /// <summary>The edit conflicts with edits of the other change set that do not produce the same text.</summary>
    Conflict,
}
