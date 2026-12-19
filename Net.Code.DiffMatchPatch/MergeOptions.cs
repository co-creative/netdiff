namespace Net.Code.DiffMatchPatch;

/// <summary>Options for <see cref="Merge.Compute"/>.</summary>
public sealed record MergeOptions
{
    /// <summary>
    /// The unit in which both sides are compared with the base; every region boundary falls on a token boundary of it.
    /// The default is <see cref="DiffGranularity.Line"/>.
    /// </summary>
    public DiffGranularity Granularity { get; init; } = DiffGranularity.Line;

    /// <summary>
    /// Whether changes of the two sides whose base ranges only touch (one ends where the other starts, or an insertion at
    /// the start or end of the other side's change) conflict. The default is <see langword="true"/>, as in git and diff3.
    /// Two insertions at the same offset always conflict unless they insert the same text.
    /// </summary>
    public bool AdjacentChangesConflict { get; init; } = true;

    internal void Validate(string paramName)
    {
        if (Granularity is not (DiffGranularity.Character or DiffGranularity.Word or DiffGranularity.Line))
            throw new ArgumentOutOfRangeException(paramName, Granularity, $"{nameof(Granularity)} is not a defined value.");
    }
}
