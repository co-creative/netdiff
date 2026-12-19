namespace Net.Code.DiffMatchPatch;

/// <summary>
/// Options for <see cref="Diff.Compute"/>. The defaults give the minimal character diff of the original
/// diff-match-patch's <c>diff_main</c> with the line speed-up and no time limit.
/// </summary>
public sealed record DiffOptions
{
    /// <summary>The unit of comparison. The default is <see cref="DiffGranularity.Character"/>.</summary>
    public DiffGranularity Granularity { get; init; } = DiffGranularity.Character;

    /// <summary>
    /// The cleanup to run on the result. The default is <see cref="DiffCleanup.None"/>. For <see cref="DiffGranularity.Word"/>
    /// and <see cref="DiffGranularity.Line"/> it runs on the tokens, so the result keeps its token boundaries.
    /// </summary>
    public DiffCleanup Cleanup { get; init; } = DiffCleanup.None;

    /// <summary>
    /// The cost of an edit for <see cref="DiffCleanup.Efficiency"/>: an equality shorter than this between edits is
    /// merged into them when that removes edits. Counted in characters, or in tokens for <see cref="DiffGranularity.Word"/>
    /// and <see cref="DiffGranularity.Line"/>. The default is 4. Must not be negative.
    /// </summary>
    public int EditCost { get; init; } = 4;

    /// <summary>
    /// For <see cref="DiffGranularity.Character"/>: on long texts, first diff the lines and then the changed lines
    /// character by character. Faster, and can give a slightly longer diff. The default is <see langword="true"/>
    /// (the original's <c>checklines</c>).
    /// </summary>
    public bool LineSpeedup { get; init; } = true;

    /// <summary>
    /// The time to spend looking for a minimal diff, or <see langword="null"/> (the default) for no limit.
    /// When the time is up, the rest of the texts is diffed coarsely; the result is valid but may not be minimal.
    /// As with the original's <c>Diff_Timeout</c>, a time limit also enables the half-match speed-up.
    /// Must be positive.
    /// </summary>
    public TimeSpan? Timeout { get; init; }

    internal void Validate(string paramName)
    {
        if (Granularity is not (DiffGranularity.Character or DiffGranularity.Word or DiffGranularity.Line))
            throw new ArgumentOutOfRangeException(paramName, Granularity, $"{nameof(Granularity)} is not a defined value.");
        if (Cleanup is not (DiffCleanup.None or DiffCleanup.Semantic or DiffCleanup.Efficiency))
            throw new ArgumentOutOfRangeException(paramName, Cleanup, $"{nameof(Cleanup)} is not a defined value.");
        if (EditCost < 0)
            throw new ArgumentOutOfRangeException(paramName, EditCost, $"{nameof(EditCost)} must not be negative.");
        if (Timeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(paramName, Timeout, $"{nameof(Timeout)} must be positive.");
    }
}
