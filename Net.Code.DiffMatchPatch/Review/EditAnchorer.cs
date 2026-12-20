namespace Net.Code.DiffMatchPatch.Review;

/// <summary>
/// A place where an <see cref="AgentEdit"/> matched: the range of <c>Before + Find + After</c> and of <c>Find</c> in the
/// base, and the share of errors (0 except for fuzzy places).
/// </summary>
internal readonly record struct AnchorPlace(int MatchStart, int MatchEnd, int FindStart, int FindEnd, double Score);

/// <summary>
/// Where an edit anchored: the method and the chosen places with their 1-based numbers, or, when it did not anchor, the
/// reason and the candidates.
/// </summary>
internal readonly record struct AnchorLocation(
    AnchorMethod Method, List<(AnchorPlace Place, int Number)> Chosen, UnanchoredReason? Failure, ImmutableArray<AnchorCandidate> Candidates);

/// <summary>
/// Finds the places of agent edits in one base text by the anchoring ladder: exact, white-space-normalised, then fuzzy.
/// The normalised base and the line starts are built on first use; an instance is used from one thread at a time.
/// </summary>
internal sealed class EditAnchorer(string baseText, AnchorOptions options)
{
    private static readonly DiffOptions CharacterDiff = new() { LineSpeedup = false };

    private NormalizedText? _normalized;
    private int[]? _lineStarts;

    public string Base { get; } = baseText;

    public AnchorOptions Options { get; } = options;

    /// <summary>
    /// The places of the edit at the first method of the ladder that finds any, in base order, and that method; no
    /// places when no enabled method finds one.
    /// </summary>
    public (AnchorMethod Method, List<AnchorPlace> Places) FindPlaces(AgentEdit edit)
    {
        var places = ExactPlaces(edit);
        if (places.Count > 0) return (AnchorMethod.Exact, places);
        if (Options.AllowWhitespaceNormalization)
        {
            places = NormalizedPlaces(edit);
            if (places.Count > 0) return (AnchorMethod.WhitespaceNormalized, places);
        }
        if (Options.AllowFuzzy)
        {
            places = FuzzyPlaces(edit);
            if (places.Count > 0) return (AnchorMethod.Fuzzy, places);
        }
        return (AnchorMethod.Exact, places);
    }

    /// <summary>
    /// Anchor an edit by the ladder and apply its <see cref="AgentEdit.Occurrence"/>: the chosen places with their 1-based
    /// numbers among the places found, or why there are none, with the candidates to report.
    /// </summary>
    public AnchorLocation Locate(AgentEdit edit)
    {
        var (method, places) = FindPlaces(edit);
        if (places.Count == 0)
        {
            var closest = Options.AllowFuzzy ? places : FuzzyPlaces(edit);
            return Failed(UnanchoredReason.NotFound, closest.OrderBy(p => p.Score).ThenBy(p => p.MatchStart));
        }
        switch (edit.Occurrence.Kind)
        {
            case OccurrenceKind.All:
                return new AnchorLocation(method, places.Select((p, i) => (p, i + 1)).ToList(), null, []);
            case OccurrenceKind.Nth when edit.Occurrence.N <= places.Count:
                return new AnchorLocation(method, [(places[edit.Occurrence.N - 1], edit.Occurrence.N)], null, []);
            case OccurrenceKind.Nth:
                return Failed(UnanchoredReason.OccurrenceOutOfRange, places);
            default:
                return places.Count > 1
                    ? Failed(UnanchoredReason.Ambiguous, places)
                    : new AnchorLocation(method, [(places[0], 1)], null, []);
        }

        AnchorLocation Failed(UnanchoredReason reason, IEnumerable<AnchorPlace> candidates)
            => new(method, [], reason, candidates.Take(Options.MaxCandidates).Select(p => Candidate(p, p.Score)).ToImmutableArray());
    }

    /// <summary>The 1-based line and column of an offset in the base.</summary>
    public (int Line, int Column) LineAndColumn(int offset)
    {
        var lineStarts = _lineStarts ??= LineStarts(Base);
        var line = Array.BinarySearch(lineStarts, offset);
        if (line < 0) line = ~line - 1;
        return (line + 1, offset - lineStarts[line] + 1);
    }

    public AnchorCandidate Candidate(AnchorPlace place, double? score)
    {
        var (line, column) = LineAndColumn(place.MatchStart);
        return new AnchorCandidate(place.MatchStart, place.MatchEnd - place.MatchStart, line, column, score);
    }

    private List<AnchorPlace> ExactPlaces(AgentEdit edit)
    {
        var pattern = Pattern(edit);
        var before = edit.Before?.Length ?? 0;
        var places = new List<AnchorPlace>();
        for (var i = Base.IndexOf(pattern, StringComparison.Ordinal); i >= 0;
             i = Base.IndexOf(pattern, i + pattern.Length, StringComparison.Ordinal))
        {
            places.Add(new AnchorPlace(i, i + pattern.Length, i + before, i + before + edit.Find.Length, 0));
        }
        return places;
    }

    private List<AnchorPlace> NormalizedPlaces(AgentEdit edit)
    {
        var normalized = _normalized ??= NormalizedText.Create(Base);
        var pattern = NormalizedText.Create(Pattern(edit));
        var before = edit.Before?.Length ?? 0;
        // The normalised characters of the pattern that hold the first and the last character of Find.
        var findFirst = pattern.IndexOf(before);
        var findLast = pattern.IndexOf(before + edit.Find.Length - 1);
        var length = pattern.Text.Length;

        var places = new List<AnchorPlace>();
        for (var i = normalized.Text.IndexOf(pattern.Text, StringComparison.Ordinal); i >= 0;
             i = normalized.Text.IndexOf(pattern.Text, i + length, StringComparison.Ordinal))
        {
            places.Add(new AnchorPlace(
                normalized.Map[i], normalized.Map[i + length], normalized.Map[i + findFirst], normalized.Map[i + findLast + 1], 0));
        }
        return places;
    }

    /// <summary>
    /// Every fuzzy place within the threshold, in base order: Bitap search of the whole base, then of the text before and
    /// after each place found. Patterns over 32 characters are searched by their head and accepted when the whole pattern
    /// is within the threshold's edit distance of the text at the place (divergence V10).
    /// </summary>
    public List<AnchorPlace> FuzzyPlaces(AgentEdit edit)
    {
        var pattern = Pattern(edit);
        var before = edit.Before?.Length ?? 0;
        var threshold = Options.MatchThreshold;
        var head = pattern.Length > Constants.MatchMaxBits ? pattern.Substring(0, Constants.MatchMaxBits) : pattern;
        var bitap = new BitapAlgorithm(new MatchSettings((float)threshold, int.MaxValue));

        var places = new List<AnchorPlace>();
        var ranges = new Stack<(int Start, int End)>();
        ranges.Push((0, Base.Length));
        while (ranges.Count > 0)
        {
            var (start, end) = ranges.Pop();
            if (end <= start) continue;
            var (index, _, errors) = bitap.MatchWithErrors(Base.Substring(start, end - start), head, 0);
            if (index < 0) continue;

            var at = start + index;
            var diffs = Diff.Compute(pattern, Base.Substring(at, Math.Min(end, at + pattern.Length) - at), CharacterDiff);
            var matchEnd = at + MapEnd(diffs, pattern.Length);
            double score;
            if (pattern.Length > Constants.MatchMaxBits)
            {
                var levenshtein = diffs.Levenshtein();
                if (levenshtein > threshold * pattern.Length)
                {
                    // The head matched, the whole did not: search on, past the head.
                    var headDiffs = Diff.Compute(head, Base.Substring(at, Math.Min(end, at + head.Length) - at), CharacterDiff);
                    ranges.Push((at + Math.Max(MapEnd(headDiffs, head.Length), 1), end));
                    ranges.Push((start, at));
                    continue;
                }
                score = levenshtein / (double)pattern.Length;
            }
            else
            {
                score = errors / (double)pattern.Length;
            }
            places.Add(new AnchorPlace(at, matchEnd, at + MapStart(diffs, before), at + MapEnd(diffs, before + edit.Find.Length), score));
            ranges.Push((at + Math.Max(matchEnd - at, 1), end));
            ranges.Push((start, at));
        }
        places.Sort((x, y) => x.MatchStart.CompareTo(y.MatchStart));
        return places;
    }

    private static string Pattern(AgentEdit edit) => (edit.Before ?? "") + edit.Find + (edit.After ?? "");

    // The offset in the matched text of the character at offset p of the pattern (or where it would be, if deleted).
    private static int MapStart(DiffResult diffs, int p)
    {
        int chars1 = 0, chars2 = 0;
        foreach (var diff in diffs)
        {
            var length = diff.Text.Length;
            switch (diff.Operation)
            {
                case Operation.Equal:
                    if (chars1 + length > p) return chars2 + (p - chars1);
                    chars1 += length;
                    chars2 += length;
                    break;
                case Operation.Delete:
                    if (chars1 + length > p) return chars2;
                    chars1 += length;
                    break;
                default:
                    chars2 += length;
                    break;
            }
        }
        return chars2;
    }

    // The offset in the matched text just after the first p characters of the pattern, without text inserted after them.
    private static int MapEnd(DiffResult diffs, int p)
    {
        if (p == 0) return 0;
        int chars1 = 0, chars2 = 0;
        foreach (var diff in diffs)
        {
            var length = diff.Text.Length;
            switch (diff.Operation)
            {
                case Operation.Equal:
                    if (chars1 + length >= p) return chars2 + (p - chars1);
                    chars1 += length;
                    chars2 += length;
                    break;
                case Operation.Delete:
                    if (chars1 + length >= p) return chars2;
                    chars1 += length;
                    break;
                default:
                    if (chars1 >= p) return chars2;
                    chars2 += length;
                    break;
            }
        }
        return chars2;
    }

    /// <summary>The offsets where the lines of a text start; "\r\n", "\n" and "\r" end a line.</summary>
    public static int[] LineStarts(string text)
    {
        var starts = new List<int> { 0 };
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
            if (text[i] is '\n' or '\r') starts.Add(i + 1);
        }
        return starts.ToArray();
    }

    /// <summary>
    /// A text in which every run of white space is one space, with the offset in the original text of each normalised
    /// character (<see cref="Map"/>, one longer than the text: its last entry is the original length). The normalised
    /// characters cover the original contiguously, so character k stands for the range [Map[k], Map[k + 1]).
    /// </summary>
    private sealed class NormalizedText(string text, int[] map)
    {
        public string Text { get; } = text;

        public int[] Map { get; } = map;

        public static NormalizedText Create(string text)
        {
            var builder = new StringBuilder(text.Length);
            var map = new List<int>(text.Length + 1);
            for (var i = 0; i < text.Length; i++)
            {
                if (char.IsWhiteSpace(text[i]))
                {
                    if (i > 0 && char.IsWhiteSpace(text[i - 1])) continue;
                    builder.Append(' ');
                }
                else
                {
                    builder.Append(text[i]);
                }
                map.Add(i);
            }
            map.Add(text.Length);
            return new NormalizedText(builder.ToString(), map.ToArray());
        }

        /// <summary>The normalised character that stands for the character at <paramref name="offset"/> of the original.</summary>
        public int IndexOf(int offset)
        {
            var index = Array.BinarySearch(Map, offset);
            return index >= 0 ? index : ~index - 1;
        }
    }
}
