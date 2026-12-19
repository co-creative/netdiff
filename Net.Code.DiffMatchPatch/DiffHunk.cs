namespace Net.Code.DiffMatchPatch;

/// <summary>
/// A group of changed lines with their context lines, as in a unified diff. Two hunks are equal when their ranges are
/// equal and their lines are equal in the same order.
/// </summary>
public sealed record DiffHunk
{
    internal DiffHunk(int oldStart, int oldCount, int newStart, int newCount, ImmutableArray<DiffLine> lines)
    {
        OldStart = oldStart;
        OldCount = oldCount;
        NewStart = newStart;
        NewCount = newCount;
        Lines = lines;
    }

    /// <summary>
    /// The 1-based number of the hunk's first line in the old text. When <see cref="OldCount"/> is 0, the number the
    /// next line of the old text has: the hunk's lines are inserted before it.
    /// </summary>
    public int OldStart { get; }

    /// <summary>The number of context and deleted lines: the hunk's lines in the old text.</summary>
    public int OldCount { get; }

    /// <summary>
    /// The 1-based number of the hunk's first line in the new text. When <see cref="NewCount"/> is 0, the number the
    /// next line of the new text has: the hunk's lines were deleted before it.
    /// </summary>
    public int NewStart { get; }

    /// <summary>The number of context and inserted lines: the hunk's lines in the new text.</summary>
    public int NewCount { get; }

    /// <summary>
    /// The lines, in order. In each change the deleted lines come before the inserted lines.
    /// </summary>
    public ImmutableArray<DiffLine> Lines { get; }

    /// <summary>Whether <paramref name="other"/> has equal ranges and equal lines in the same order.</summary>
    /// <param name="other">The hunk to compare with.</param>
    public bool Equals(DiffHunk? other)
        => other is not null && OldStart == other.OldStart && OldCount == other.OldCount && NewStart == other.NewStart
        && NewCount == other.NewCount && Lines.SequenceEqual(other.Lines);

    /// <summary>A hash code computed from the ranges and the lines.</summary>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(OldStart);
        hash.Add(OldCount);
        hash.Add(NewStart);
        hash.Add(NewCount);
        foreach (var line in Lines)
            hash.Add(line);
        return hash.ToHashCode();
    }
}
