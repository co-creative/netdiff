namespace Net.Code.DiffMatchPatch;

/// <summary>Options for <see cref="ChangeSet.MapThrough"/>.</summary>
public sealed record MapThroughOptions
{
    /// <summary>
    /// The base text both change sets apply to, or <see langword="null"/> (the default). With the text, a group of
    /// conflicting edits is <see cref="EditMappingOutcome.AlreadyApplied"/> when both sides' edits give the same text;
    /// without it, only when the group is one edit on each side and the two edits are equal.
    /// </summary>
    public string? BaseText { get; init; }

    /// <summary>
    /// Whether edits whose ranges only touch (one ends where the other starts, or an insertion at the start or end of
    /// the other's range) conflict. The default is <see langword="true"/>. Two insertions at the same offset always conflict.
    /// </summary>
    public bool AdjacentEditsConflict { get; init; } = true;

    /// <summary>
    /// The association a mapped insertion's offset is mapped with, which decides on which side of text the other change
    /// set inserts or replaces at that offset it ends up. The default is <see cref="Association.Before"/>.
    /// </summary>
    public Association InsertionAssociation { get; init; } = Association.Before;
}
