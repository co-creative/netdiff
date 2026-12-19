namespace Net.Code.DiffMatchPatch;

/// <summary>How the edits of a change set affect a range, as reported by <see cref="ChangeSet.MapRange"/>.</summary>
public enum MappedRangeKind
{
    /// <summary>No edit overlaps, enters or touches the range; it may have moved.</summary>
    Unchanged,

    /// <summary>
    /// An edit touches the range at its start or end without entering it: an edit ends at its start, an edit starts at
    /// its end, or, for an empty range, text is inserted or replaced at its offset. The range does not grow to include the edit's text.
    /// </summary>
    Touched,

    /// <summary>
    /// An edit overlaps the range or lies strictly inside it (for an empty range: the range lies strictly inside a replaced range).
    /// The mapped range covers the replacement text of every such edit.
    /// </summary>
    Modified,

    /// <summary>The range is not empty and lies entirely inside deleted text with no replacement; the mapped range is empty.</summary>
    Deleted,
}
