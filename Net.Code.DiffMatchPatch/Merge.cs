namespace Net.Code.DiffMatchPatch;

/// <summary>Three-way merge of two texts derived from a common base.</summary>
public static class Merge
{
    private static readonly MergeOptions DefaultOptions = new();

    /// <summary>Merge two texts that were both derived from <paramref name="baseText"/>.</summary>
    /// <remarks>
    /// Each side is diffed from the base without a time limit, at <see cref="MergeOptions.Granularity"/>, and its edits are
    /// taken as a <see cref="ChangeSet"/>. Edits of the two sides conflict as <see cref="ChangeSet.MapThrough"/> decides:
    /// when their base ranges overlap, when one is an insertion strictly inside the other, when both are insertions at the
    /// same offset, and, with <see cref="MergeOptions.AdjacentChangesConflict"/>, when they touch. Conflicting edits,
    /// directly or through a chain, form one region over the union of their ranges: <see cref="MergeRegionKind.Both"/> when
    /// both sides give it the same text, otherwise <see cref="MergeRegionKind.Conflict"/>. The library never chooses a side
    /// for a conflict. The result depends only on the arguments; swapping <paramref name="ours"/> and
    /// <paramref name="theirs"/> swaps the sides of every region.
    /// </remarks>
    /// <param name="baseText">The common base text.</param>
    /// <param name="ours">One text derived from the base.</param>
    /// <param name="theirs">The other text derived from the base.</param>
    /// <param name="options">The granularity and the adjacency rule; <see langword="null"/> for the defaults.</param>
    /// <param name="cancellationToken">Cancels the merge; cancellation throws, it never gives a partial result.</param>
    /// <returns>The regions over the base text and each side's change set.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="baseText"/>, <paramref name="ours"/> or <paramref name="theirs"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><see cref="MergeOptions.Granularity"/> is not a defined value.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public static MergeResult Compute(string baseText, string ours, string theirs, MergeOptions? options = null, CancellationToken cancellationToken = default)
    {
        if (baseText is null) throw new ArgumentNullException(nameof(baseText));
        if (ours is null) throw new ArgumentNullException(nameof(ours));
        if (theirs is null) throw new ArgumentNullException(nameof(theirs));
        options ??= DefaultOptions;
        options.Validate(nameof(options));
        cancellationToken.ThrowIfCancellationRequested();

        var diffOptions = new DiffOptions
        {
            Granularity = options.Granularity,
            Cleanup = options.Granularity == DiffGranularity.Character ? DiffCleanup.Semantic : DiffCleanup.None,
        };
        var oursSet = Diff.Compute(baseText, ours, diffOptions, cancellationToken).ToChangeSet();
        var theirsSet = Diff.Compute(baseText, theirs, diffOptions, cancellationToken).ToChangeSet();

        var groups = oursSet.FindConflicts(theirsSet, options.AdjacentChangesConflict, baseText, new (int, int)[oursSet.Edits.Length]);
        var spans = Sweep(oursSet.Edits, theirsSet.Edits, groups, baseText.Length);
        return new MergeResult(CreateRegions(spans, oursSet.Edits, theirsSet.Edits, baseText, ours, theirs), oursSet, theirsSet);
    }

    /// <summary>
    /// A region before its strings are created: the base range from <see cref="Start"/> to <see cref="End"/> and the
    /// edits of each side inside it, as index ranges.
    /// </summary>
    private struct Span
    {
        public MergeRegionKind Kind;
        public int Start, End, OursFrom, OursTo, TheirsFrom, TheirsTo;
    }

    /// <summary>
    /// The regions in base order, in one sweep over both edit lists and the conflict groups. Single-side edits become
    /// <see cref="MergeRegionKind.Ours"/> or <see cref="MergeRegionKind.Theirs"/>, groups <see cref="MergeRegionKind.Both"/>
    /// or <see cref="MergeRegionKind.Conflict"/>, gaps <see cref="MergeRegionKind.Unchanged"/>. Of two items at the same
    /// offset, an insertion comes first. Adjacent regions of the same kind other than conflict are combined.
    /// </summary>
    private static List<Span> Sweep(ImmutableArray<TextEdit> ours, ImmutableArray<TextEdit> theirs, List<ConflictGroup> groups, int baseLength)
    {
        var spans = new List<Span>();
        int i = 0, j = 0, g = 0, position = 0;
        while (true)
        {
            var group = g < groups.Count ? groups[g] : (ConflictGroup?)null;
            var oursLimit = group?.ThisStart ?? ours.Length;
            var theirsLimit = group?.OtherStart ?? theirs.Length;

            var next = (Start: int.MaxValue, Empty: false, Kind: MergeRegionKind.Unchanged);
            if (i < oursLimit) Consider(ours[i].Start, ours[i].Length == 0, MergeRegionKind.Ours);
            if (j < theirsLimit) Consider(theirs[j].Start, theirs[j].Length == 0, MergeRegionKind.Theirs);
            if (group is { } gr) Consider(gr.BaseStart, gr.BaseStart == gr.BaseEnd, gr.ProducesSameText ? MergeRegionKind.Both : MergeRegionKind.Conflict);
            if (next.Start == int.MaxValue) break;

            if (position < next.Start)
                Add(MergeRegionKind.Unchanged, position, next.Start, i, i, j, j);
            switch (next.Kind)
            {
                case MergeRegionKind.Ours:
                    Add(MergeRegionKind.Ours, ours[i].Start, ours[i].End, i, i + 1, j, j);
                    i++;
                    break;
                case MergeRegionKind.Theirs:
                    Add(MergeRegionKind.Theirs, theirs[j].Start, theirs[j].End, i, i, j, j + 1);
                    j++;
                    break;
                default:
                    var gv = group!.Value;
                    Add(next.Kind, gv.BaseStart, gv.BaseEnd, gv.ThisStart, gv.ThisEnd, gv.OtherStart, gv.OtherEnd);
                    (i, j) = (gv.ThisEnd, gv.OtherEnd);
                    g++;
                    break;
            }
            position = spans[spans.Count - 1].End;

            void Consider(int start, bool empty, MergeRegionKind kind)
            {
                if (start < next.Start || start == next.Start && empty && !next.Empty)
                    next = (start, empty, kind);
            }
        }
        if (position < baseLength)
            Add(MergeRegionKind.Unchanged, position, baseLength, i, i, j, j);
        return spans;

        void Add(MergeRegionKind kind, int start, int end, int oursFrom, int oursTo, int theirsFrom, int theirsTo)
        {
            if (spans.Count > 0 && kind != MergeRegionKind.Conflict && spans[spans.Count - 1].Kind == kind)
            {
                var last = spans[spans.Count - 1];
                last.End = end;
                last.OursTo = oursTo;
                last.TheirsTo = theirsTo;
                spans[spans.Count - 1] = last;
                return;
            }
            spans.Add(new Span { Kind = kind, Start = start, End = end, OursFrom = oursFrom, OursTo = oursTo, TheirsFrom = theirsFrom, TheirsTo = theirsTo });
        }
    }

    /// <summary>The regions with their strings, each taken once from the text it belongs to.</summary>
    private static ImmutableArray<MergeRegion> CreateRegions(List<Span> spans, ImmutableArray<TextEdit> oursEdits, ImmutableArray<TextEdit> theirsEdits,
        string baseText, string ours, string theirs)
    {
        var regions = ImmutableArray.CreateBuilder<MergeRegion>(spans.Count);
        int oursStart = 0, theirsStart = 0;
        foreach (var span in spans)
        {
            var baseSpan = baseText.Substring(span.Start, span.End - span.Start);
            var oursText = span.OursFrom == span.OursTo
                ? baseSpan
                : ours.Substring(oursStart, SideLength(span, oursEdits, span.OursFrom, span.OursTo));
            var theirsText = span.TheirsFrom == span.TheirsTo
                ? baseSpan
                : span.Kind == MergeRegionKind.Both ? oursText
                : theirs.Substring(theirsStart, SideLength(span, theirsEdits, span.TheirsFrom, span.TheirsTo));
            regions.Add(new MergeRegion(span.Kind, span.Start, baseSpan, oursText, theirsText, oursStart, theirsStart));
            oursStart += oursText.Length;
            theirsStart += theirsText.Length;
        }
        return regions.MoveToImmutable();
    }

    /// <summary>The length of the span's base range with the edits from <paramref name="from"/> to <paramref name="to"/> applied.</summary>
    private static int SideLength(Span span, ImmutableArray<TextEdit> edits, int from, int to)
    {
        var length = span.End - span.Start;
        for (var k = from; k < to; k++)
            length += edits[k].NewText.Length - edits[k].Length;
        return length;
    }
}
