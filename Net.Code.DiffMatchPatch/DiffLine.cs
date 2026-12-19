namespace Net.Code.DiffMatchPatch;

/// <summary>
/// One line of a <see cref="DiffHunk"/>. Two lines are equal when all their values are equal, with equal
/// <see cref="Changes"/> in the same order.
/// </summary>
public sealed record DiffLine
{
    internal DiffLine(DiffLineKind kind, int? oldLineNumber, int? newLineNumber, string text, string lineEnding, ImmutableArray<InlineChange> changes)
    {
        Kind = kind;
        OldLineNumber = oldLineNumber;
        NewLineNumber = newLineNumber;
        Text = text;
        LineEnding = lineEnding;
        Changes = changes;
    }

    /// <summary>Whether the line is unchanged, deleted or inserted.</summary>
    public DiffLineKind Kind { get; }

    /// <summary>The 1-based number of the line in the old text; <see langword="null"/> for an inserted line.</summary>
    public int? OldLineNumber { get; }

    /// <summary>The 1-based number of the line in the new text; <see langword="null"/> for a deleted line.</summary>
    public int? NewLineNumber { get; }

    /// <summary>The text of the line, without its line ending.</summary>
    public string Text { get; }

    /// <summary>
    /// The line ending: <c>"\r\n"</c>, <c>"\n"</c>, or <c>""</c> for the last line of a text that does not end with a
    /// line feed. A carriage return not followed by a line feed is part of <see cref="Text"/>.
    /// </summary>
    public string LineEnding { get; }

    /// <summary>
    /// The ranges of <see cref="Text"/> that were deleted from this deleted line or inserted into this inserted line, in
    /// order; they never include the line ending. Empty for context lines, when <see cref="UnifiedDiffOptions.InlineGranularity"/>
    /// is <see langword="null"/>, and for a block of deleted or inserted lines that has no counterpart on the other side.
    /// </summary>
    public ImmutableArray<InlineChange> Changes { get; }

    /// <summary>Whether <paramref name="other"/> has equal values and equal changes in the same order.</summary>
    /// <param name="other">The line to compare with.</param>
    public bool Equals(DiffLine? other)
        => other is not null && Kind == other.Kind && OldLineNumber == other.OldLineNumber && NewLineNumber == other.NewLineNumber
        && Text == other.Text && LineEnding == other.LineEnding && Changes.SequenceEqual(other.Changes);

    /// <summary>A hash code computed from all values and the changes.</summary>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Kind);
        hash.Add(OldLineNumber);
        hash.Add(NewLineNumber);
        hash.Add(Text);
        hash.Add(LineEnding);
        foreach (var change in Changes)
            hash.Add(change);
        return hash.ToHashCode();
    }
}
