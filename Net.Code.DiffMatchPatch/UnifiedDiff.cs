namespace Net.Code.DiffMatchPatch;

/// <summary>
/// A line diff of two texts as hunks of changed lines with context, line numbers and inline changes, ready to present
/// or to write as a unified diff with <see cref="ToText()"/>. Two unified diffs are equal when their hunks are equal in
/// the same order.
/// </summary>
public sealed record UnifiedDiff
{
    private static readonly UnifiedDiffOptions DefaultOptions = new();
    private const string NoNewlineMarker = "\\ No newline at end of file\n";

    private UnifiedDiff(ImmutableArray<DiffHunk> hunks) => Hunks = hunks;

    /// <summary>The hunks, in text order; empty when the texts are equal.</summary>
    public ImmutableArray<DiffHunk> Hunks { get; }

    /// <summary>Compare two texts line by line and group the changes into hunks.</summary>
    /// <remarks>
    /// The lines are compared with a minimal line diff (<see cref="DiffGranularity.Line"/>, no cleanup), as GNU diff does.
    /// A line runs up to and including a line feed. Two changes share a hunk when at most twice
    /// <see cref="UnifiedDiffOptions.ContextLines"/> unchanged lines lie between them. Each block of deleted lines followed
    /// by inserted lines is then diffed as a whole at <see cref="UnifiedDiffOptions.InlineGranularity"/> with
    /// <see cref="DiffCleanup.Semantic"/>, and the changed ranges are recorded on each line as <see cref="DiffLine.Changes"/>.
    /// No diff has a time limit, so equal arguments give equal results.
    /// </remarks>
    /// <param name="oldText">The old text.</param>
    /// <param name="newText">The new text.</param>
    /// <param name="options">The context lines and the inline granularity; <see langword="null"/> for the defaults.</param>
    /// <param name="cancellationToken">Cancels the computation; cancellation throws, it never gives a partial result.</param>
    /// <returns>The hunks that turn <paramref name="oldText"/> into <paramref name="newText"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="oldText"/> or <paramref name="newText"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <see cref="UnifiedDiffOptions.ContextLines"/> is negative, or <see cref="UnifiedDiffOptions.InlineGranularity"/> is
    /// not <see cref="DiffGranularity.Word"/>, <see cref="DiffGranularity.Character"/> or <see langword="null"/>.
    /// </exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public static UnifiedDiff Create(string oldText, string newText, UnifiedDiffOptions? options = null, CancellationToken cancellationToken = default)
    {
        if (oldText is null) throw new ArgumentNullException(nameof(oldText));
        if (newText is null) throw new ArgumentNullException(nameof(newText));
        options ??= DefaultOptions;
        options.Validate(nameof(options));
        cancellationToken.ThrowIfCancellationRequested();

        var diffs = Diff.Compute(oldText, newText, new DiffOptions { Granularity = DiffGranularity.Line }, cancellationToken);
        var changes = FindChanges(diffs);
        var oldLines = new Lines(oldText);
        var newLines = new Lines(newText);
        var context = options.ContextLines;

        var hunks = ImmutableArray.CreateBuilder<DiffHunk>();
        for (var first = 0; first < changes.Count;)
        {
            var last = first;
            while (last + 1 < changes.Count && changes[last + 1].OldStart - changes[last].OldEnd <= 2L * context)
                last++;

            var oldFrom = changes[first].OldStart - Math.Min(changes[first].OldStart, context);
            var oldTo = changes[last].OldEnd + Math.Min(oldLines.Count - changes[last].OldEnd, context);
            var newFrom = changes[first].NewStart - (changes[first].OldStart - oldFrom);
            var newTo = changes[last].NewEnd + (oldTo - changes[last].OldEnd);

            var lines = ImmutableArray.CreateBuilder<DiffLine>();
            var oldLine = oldFrom;
            for (var c = first; c <= last; c++)
            {
                var change = changes[c];
                AddContext(lines, oldLines, oldLine, change.OldStart, change.NewStart - change.OldStart);
                AddChange(lines, oldLines, newLines, change, options.InlineGranularity, cancellationToken);
                oldLine = change.OldEnd;
            }
            AddContext(lines, oldLines, oldLine, oldTo, newTo - oldTo);

            hunks.Add(new DiffHunk(oldFrom + 1, oldTo - oldFrom, newFrom + 1, newTo - newFrom, lines.ToImmutable()));
            first = last + 1;
        }
        return new UnifiedDiff(hunks.ToImmutable());
    }

    /// <summary>A change as 0-based, end-exclusive line ranges of the old and the new text.</summary>
    private readonly record struct Change(int OldStart, int OldEnd, int NewStart, int NewEnd);

    /// <summary>Each run of deletions and insertions between two equalities of a line diff, as line ranges.</summary>
    private static List<Change> FindChanges(DiffResult diffs)
    {
        var changes = new List<Change>();
        int oldLine = 0, newLine = 0, runOld = 0, runNew = 0;
        foreach (var diff in diffs)
        {
            var count = CountLines(diff.Text);
            switch (diff.Operation)
            {
                case Operation.Delete:
                    oldLine += count;
                    break;
                case Operation.Insert:
                    newLine += count;
                    break;
                default:
                    if (count == 0) break;
                    if (oldLine != runOld || newLine != runNew)
                        changes.Add(new Change(runOld, oldLine, runNew, newLine));
                    oldLine += count;
                    newLine += count;
                    runOld = oldLine;
                    runNew = newLine;
                    break;
            }
        }
        if (oldLine != runOld || newLine != runNew)
            changes.Add(new Change(runOld, oldLine, runNew, newLine));
        return changes;
    }

    /// <summary>The number of lines in a piece of a line diff, which starts at a line start: its line feeds, plus one for a last line without one.</summary>
    private static int CountLines(string text)
    {
        var count = 0;
        foreach (var c in text)
        {
            if (c == '\n') count++;
        }
        return text.Length > 0 && text[text.Length - 1] != '\n' ? count + 1 : count;
    }

    private static void AddContext(ImmutableArray<DiffLine>.Builder lines, Lines oldLines, int from, int to, int newOffset)
    {
        for (var i = from; i < to; i++)
        {
            var (start, length, ending) = oldLines[i];
            lines.Add(new DiffLine(DiffLineKind.Context, i + 1, i + newOffset + 1, oldLines.Text.Substring(start, length), ending, ImmutableArray<InlineChange>.Empty));
        }
    }

    private static void AddChange(ImmutableArray<DiffLine>.Builder lines, Lines oldLines, Lines newLines, Change change, DiffGranularity? granularity, CancellationToken cancellationToken)
    {
        List<(int Start, int End)>? deletedRanges = null, insertedRanges = null;
        if (granularity is { } g && change.OldStart < change.OldEnd && change.NewStart < change.NewEnd)
        {
            var oldBlockStart = oldLines[change.OldStart].Start;
            var newBlockStart = newLines[change.NewStart].Start;
            var oldBlock = oldLines.Text.Substring(oldBlockStart, oldLines.StartOf(change.OldEnd) - oldBlockStart);
            var newBlock = newLines.Text.Substring(newBlockStart, newLines.StartOf(change.NewEnd) - newBlockStart);
            var inline = Diff.Compute(oldBlock, newBlock, new DiffOptions { Granularity = g, Cleanup = DiffCleanup.Semantic }, cancellationToken);

            deletedRanges = new List<(int, int)>();
            insertedRanges = new List<(int, int)>();
            int oldOffset = oldBlockStart, newOffset = newBlockStart;
            foreach (var diff in inline)
            {
                switch (diff.Operation)
                {
                    case Operation.Delete:
                        deletedRanges.Add((oldOffset, oldOffset + diff.TextLength));
                        oldOffset += diff.TextLength;
                        break;
                    case Operation.Insert:
                        insertedRanges.Add((newOffset, newOffset + diff.TextLength));
                        newOffset += diff.TextLength;
                        break;
                    default:
                        oldOffset += diff.TextLength;
                        newOffset += diff.TextLength;
                        break;
                }
            }
        }

        AddChangedLines(lines, oldLines, change.OldStart, change.OldEnd, DiffLineKind.Deleted, deletedRanges);
        AddChangedLines(lines, newLines, change.NewStart, change.NewEnd, DiffLineKind.Inserted, insertedRanges);
    }

    /// <summary>
    /// Add the deleted or inserted lines of a change, with the inline ranges (offsets in the whole text, in order)
    /// clipped to each line's text, so a range never includes a line ending.
    /// </summary>
    private static void AddChangedLines(ImmutableArray<DiffLine>.Builder lines, Lines textLines, int from, int to, DiffLineKind kind, List<(int Start, int End)>? ranges)
    {
        var r = 0;
        for (var i = from; i < to; i++)
        {
            var (start, length, ending) = textLines[i];
            var changes = ImmutableArray<InlineChange>.Empty;
            if (ranges is not null)
            {
                var textEnd = start + length;
                var lineEnd = textEnd + ending.Length;
                var builder = ImmutableArray.CreateBuilder<InlineChange>();
                for (; r < ranges.Count && ranges[r].Start < lineEnd; r++)
                {
                    var (rangeStart, rangeEnd) = (Math.Max(ranges[r].Start, start), Math.Min(ranges[r].End, textEnd));
                    if (rangeStart < rangeEnd)
                        builder.Add(new InlineChange(rangeStart - start, rangeEnd - rangeStart));
                    if (ranges[r].End > lineEnd)
                        break;
                }
                changes = builder.ToImmutable();
            }
            var number = i + 1;
            lines.Add(new DiffLine(kind, kind == DiffLineKind.Deleted ? number : null, kind == DiffLineKind.Inserted ? number : null,
                textLines.Text.Substring(start, length), ending, changes));
        }
    }

    /// <summary>The line starts of a text; a line runs up to and including a line feed.</summary>
    private sealed class Lines
    {
        private readonly List<int> _starts = new();

        public Lines(string text)
        {
            Text = text;
            if (text.Length > 0) _starts.Add(0);
            for (var i = text.IndexOf('\n'); i >= 0 && i + 1 < text.Length; i = text.IndexOf('\n', i + 1))
                _starts.Add(i + 1);
        }

        public string Text { get; }

        public int Count => _starts.Count;

        /// <summary>The offset of line <paramref name="index"/>, or the text length for the line after the last.</summary>
        public int StartOf(int index) => index < _starts.Count ? _starts[index] : Text.Length;

        /// <summary>Line <paramref name="index"/>: its offset, the length of its text without the line ending, and the line ending.</summary>
        public (int Start, int Length, string Ending) this[int index]
        {
            get
            {
                var start = _starts[index];
                var end = StartOf(index + 1);
                var ending = Text[end - 1] != '\n' ? "" : end - 2 >= start && Text[end - 2] == '\r' ? "\r\n" : "\n";
                return (start, end - start - ending.Length, ending);
            }
        }
    }

    /// <summary>
    /// Write the hunks in the GNU unified diff format, without file name lines: per hunk a header
    /// <c>@@ -old +new @@</c> and its lines prefixed <c>" "</c>, <c>"-"</c> or <c>"+"</c>.
    /// </summary>
    /// <remarks>
    /// A range in a header is written <c>start,count</c>, as <c>start</c> alone when the count is 1, and as the number of the
    /// line before it followed by <c>,0</c> when the count is 0. Each line is followed by its own line ending; a line
    /// without one is followed by <c>"\n"</c> and the line <c>\ No newline at end of file</c>. Header and marker lines end
    /// with <c>"\n"</c>. This is not the original's patch text: <see cref="PatchList.Parse"/> does not read it.
    /// </remarks>
    /// <returns>The unified diff; <c>""</c> when there are no hunks.</returns>
    public string ToText() => Write(new StringBuilder()).ToString();

    /// <summary>
    /// Write the hunks in the GNU unified diff format, as <see cref="ToText()"/>, after the lines <c>--- oldName</c> and
    /// <c>+++ newName</c>.
    /// </summary>
    /// <param name="oldName">The name of the old text, written after <c>---</c>.</param>
    /// <param name="newName">The name of the new text, written after <c>+++</c>.</param>
    /// <returns>The unified diff; <c>""</c> when there are no hunks, as GNU diff writes nothing for equal files.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="oldName"/> or <paramref name="newName"/> is null.</exception>
    public string ToText(string oldName, string newName)
    {
        if (oldName is null) throw new ArgumentNullException(nameof(oldName));
        if (newName is null) throw new ArgumentNullException(nameof(newName));
        if (Hunks.IsEmpty) return "";
        var text = new StringBuilder().Append("--- ").Append(oldName).Append('\n').Append("+++ ").Append(newName).Append('\n');
        return Write(text).ToString();
    }

    private StringBuilder Write(StringBuilder text)
    {
        foreach (var hunk in Hunks)
        {
            text.Append("@@ -");
            AppendRange(text, hunk.OldStart, hunk.OldCount);
            text.Append(" +");
            AppendRange(text, hunk.NewStart, hunk.NewCount);
            text.Append(" @@\n");
            foreach (var line in hunk.Lines)
            {
                text.Append(line.Kind switch { DiffLineKind.Deleted => '-', DiffLineKind.Inserted => '+', _ => ' ' })
                    .Append(line.Text);
                if (line.LineEnding.Length > 0)
                    text.Append(line.LineEnding);
                else
                    text.Append('\n').Append(NoNewlineMarker);
            }
        }
        return text;
    }

    private static void AppendRange(StringBuilder text, int start, int count)
    {
        switch (count)
        {
            case 0: text.Append(start - 1).Append(",0"); break;
            case 1: text.Append(start); break;
            default: text.Append(start).Append(',').Append(count); break;
        }
    }

    /// <summary>Whether <paramref name="other"/> has equal hunks in the same order.</summary>
    /// <param name="other">The unified diff to compare with.</param>
    public bool Equals(UnifiedDiff? other) => other is not null && Hunks.SequenceEqual(other.Hunks);

    /// <summary>A hash code computed from the hunks.</summary>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var hunk in Hunks)
            hash.Add(hunk);
        return hash.ToHashCode();
    }
}
