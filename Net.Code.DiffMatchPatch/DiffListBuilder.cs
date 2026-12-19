namespace Net.Code.DiffMatchPatch;

internal static class DiffListBuilder
{
    /// <summary>
    /// Increase the context until it is unique,
    /// but don't let the pattern expand beyond Match_MaxBits.</summary>
    /// <param name="diffListBuilder">The diffs of the patch; the context is added to them.</param>
    /// <param name="text">Source text</param>
    /// <param name="start1">The start of the patch in the first text.</param>
    /// <param name="length1">The length of the patch in the first text.</param>
    /// <param name="start2">The start of the patch in the second text.</param>
    /// <param name="length2">The length of the patch in the second text.</param>
    /// <param name="patchMargin">The number of characters of context to add.</param>
    /// <returns>The start and length of the patch with its context.</returns>
    internal static (int start1, int length1, int start2, int length2) AddContext(
        this ImmutableArray<Diff>.Builder diffListBuilder,
        ReadOnlySpan<char> text, int start1, int length1, int start2, int length2, int patchMargin = 4)
    {
        if (text.Length == 0)
        {
            return (start1, length1, start2, length2);
        }

        var pattern = text.Slice(start2, length1);
        var padding = 0;

        // Look for the first and last matches of pattern in text.  If two
        // different matches are found, increase the pattern length.
        // With a margin of 0 the context can not grow (the original loops forever here), so the patch gets none.
        while (patchMargin > 0
               && (pattern.Length == 0 || text.IndexOf(pattern) != text.LastIndexOf(pattern))
               && pattern.Length < Constants.MatchMaxBits - patchMargin - patchMargin)
        {
            padding += patchMargin;
            var begin = Math.Max(0, start2 - padding);
            pattern = text.Slice(begin, Math.Min(text.Length, start2 + length1 + padding) - begin);
        }
        // Add one chunk for good luck.
        padding += patchMargin;

        // Add the prefix.
        var begin1 = Math.Max(0, start2 - padding);
        var prefix = text.Slice(begin1, start2 - begin1);
        if (prefix.Length != 0)
        {
            diffListBuilder.Insert(0, Diff.Equal(prefix));
        }
        // Add the suffix.
        var begin2 = start2 + length1;
        var length = Math.Min(text.Length, start2 + length1 + padding) - begin2;
        var suffix = text.Slice(begin2, length);
        if (suffix.Length != 0)
        {
            diffListBuilder.Add(Diff.Equal(suffix));
        }

        // Roll back the start points.
        start1 -= prefix.Length;
        start2 -= prefix.Length;
        // Extend the lengths.
        length1 = length1 + prefix.Length + suffix.Length;
        length2 = length2 + prefix.Length + suffix.Length;

        return (start1, length1, start2, length2);
    }
}
