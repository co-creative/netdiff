namespace Net.Code.DiffMatchPatch;

/// <summary>
/// Options for <see cref="Patch.Compute"/>. The defaults are those of the original diff-match-patch's
/// <c>patch_make</c>, except that there is no time limit.
/// </summary>
public sealed record PatchOptions
{
    /// <summary>
    /// The time to spend looking for a minimal diff, or <see langword="null"/> (the default) for no limit.
    /// See <see cref="DiffOptions.Timeout"/>. Must be positive.
    /// </summary>
    public TimeSpan? Timeout { get; init; }

    /// <summary>
    /// The cost of an edit, in characters, for the efficiency cleanup run before the patches are made.
    /// See <see cref="DiffOptions.EditCost"/>. The default is 4. Must not be negative.
    /// </summary>
    public int EditCost { get; init; } = 4;

    /// <summary>
    /// The number of characters of context around each change in a patch (the original's <c>Patch_Margin</c>).
    /// The default is 4. Must not be negative.
    /// </summary>
    public int Margin { get; init; } = 4;

    internal void Validate(string paramName)
    {
        if (Timeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(paramName, Timeout, $"{nameof(Timeout)} must be positive.");
        if (EditCost < 0)
            throw new ArgumentOutOfRangeException(paramName, EditCost, $"{nameof(EditCost)} must not be negative.");
        if (Margin < 0)
            throw new ArgumentOutOfRangeException(paramName, Margin, $"{nameof(Margin)} must not be negative.");
    }
}
