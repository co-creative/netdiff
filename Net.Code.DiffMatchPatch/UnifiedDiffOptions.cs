namespace Net.Code.DiffMatchPatch;

/// <summary>Options for <see cref="UnifiedDiff.Create"/>.</summary>
public sealed record UnifiedDiffOptions
{
    /// <summary>
    /// The number of unchanged lines shown before and after each change. Two changes share a hunk when at most twice
    /// this number of unchanged lines lie between them. The default is 3, as in GNU <c>diff -u</c>. Must not be negative.
    /// </summary>
    public int ContextLines { get; init; } = 3;

    /// <summary>
    /// The unit in which each block of deleted lines is compared with the inserted lines that follow it, to find
    /// <see cref="DiffLine.Changes"/>: <see cref="DiffGranularity.Word"/> (the default) or <see cref="DiffGranularity.Character"/>;
    /// <see langword="null"/> for no inline changes. <see cref="DiffGranularity.Line"/> is not allowed: it would mark whole lines.
    /// </summary>
    public DiffGranularity? InlineGranularity { get; init; } = DiffGranularity.Word;

    internal void Validate(string paramName)
    {
        if (ContextLines < 0)
            throw new ArgumentOutOfRangeException(paramName, ContextLines, $"{nameof(ContextLines)} must not be negative.");
        if (InlineGranularity is not (null or DiffGranularity.Word or DiffGranularity.Character))
            throw new ArgumentOutOfRangeException(paramName, InlineGranularity, $"{nameof(InlineGranularity)} must be {nameof(DiffGranularity.Word)}, {nameof(DiffGranularity.Character)} or null.");
    }
}
