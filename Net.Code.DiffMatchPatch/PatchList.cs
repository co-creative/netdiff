using static Net.Code.DiffMatchPatch.Operation;

namespace Net.Code.DiffMatchPatch;

/// <summary>
/// An immutable list of patches. Two lists are equal when they contain equal patches in the same order.
/// </summary>
public sealed class PatchList : IReadOnlyList<Patch>, IEquatable<PatchList>
{
    private readonly ImmutableArray<Patch> _patches;

    internal PatchList(ImmutableArray<Patch> patches) => _patches = patches;

    /// <summary>The empty list.</summary>
    public static PatchList Empty { get; } = new(ImmutableArray<Patch>.Empty);

    /// <summary>Create a list from a sequence of patches.</summary>
    /// <param name="patches">The patches, in order.</param>
    /// <returns>An immutable copy of <paramref name="patches"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="patches"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="patches"/> contains null.</exception>
    public static PatchList Create(IEnumerable<Patch> patches)
    {
        if (patches is null) throw new ArgumentNullException(nameof(patches));
        var array = patches.ToImmutableArray();
        foreach (var patch in array)
        {
            if (patch is null) throw new ArgumentException("The patches must not contain null.", nameof(patches));
        }
        return array.IsEmpty ? Empty : new PatchList(array);
    }

    /// <summary>The number of patches.</summary>
    public int Count => _patches.Length;

    /// <summary>The patch at <paramref name="index"/>.</summary>
    /// <param name="index">The zero-based index.</param>
    public Patch this[int index] => _patches[index];

    /// <summary>Enumerate the patches in order.</summary>
    public IEnumerator<Patch> GetEnumerator() => ((IEnumerable<Patch>)_patches).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Whether <paramref name="other"/> has equal patches in the same order.</summary>
    /// <param name="other">The list to compare with.</param>
    public bool Equals(PatchList? other)
        => other is not null && _patches.SequenceEqual(other._patches);

    /// <summary>Whether <paramref name="obj"/> is a <see cref="PatchList"/> with equal patches in the same order.</summary>
    /// <param name="obj">The object to compare with.</param>
    public override bool Equals(object? obj) => Equals(obj as PatchList);

    /// <summary>A hash code computed from the patches.</summary>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var patch in _patches)
            hash.Add(patch);
        return hash.ToHashCode();
    }

    /// <summary>Whether two lists have equal patches in the same order.</summary>
    /// <param name="left">The first list.</param>
    /// <param name="right">The second list.</param>
    public static bool operator ==(PatchList? left, PatchList? right)
        => left is null ? right is null : left.Equals(right);

    /// <summary>Whether two lists differ.</summary>
    /// <param name="left">The first list.</param>
    /// <param name="right">The second list.</param>
    public static bool operator !=(PatchList? left, PatchList? right) => !(left == right);

    private static readonly DiffOptions CharacterDiffWithoutLineSpeedup = new() { LineSpeedup = false };

    internal static readonly string NullPadding = CreateNullPadding(PatchSettings.Default.PatchMargin);

    /// <summary>The characters 1, 2, ... up to <paramref name="length"/>, used to pad the text in <see cref="Apply"/>.</summary>
    internal static string CreateNullPadding(int length)
    {
        var padding = new char[Math.Max(0, length)];
        for (var i = 0; i < padding.Length; i++)
            padding[i] = (char)(i + 1);
        return new string(padding);
    }

    /// <summary>
    /// Write the patches in the patch text format of the original's <c>patch_toText</c>.
    /// </summary>
    /// <returns>The patch text; <c>""</c> for an empty list.</returns>
    public string ToText()
    {
        var sb = new StringBuilder();
        foreach (var patch in _patches)
            sb.Append(patch);
        return sb.ToString();
    }

    static readonly Regex PatchHeader = new("^@@ -(\\d+),?(\\d*) \\+(\\d+),?(\\d*) @@$");

    /// <summary>
    /// Read patches written in the patch text format, as the original's <c>patch_fromText</c>.
    /// </summary>
    /// <param name="text">The patch text.</param>
    /// <returns>The patches.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="text"/> is not valid patch text.</exception>
    public static PatchList Parse(string text)
    {
        if (text is null) throw new ArgumentNullException(nameof(text));
        return Create(ParseImpl(text));
    }
    static IEnumerable<Patch> ParseImpl(string text)
    {
        if (text.Length == 0)
        {
            yield break;
        }

        var lines = text.SplitBy('\n').ToArray();
        var index = 0;
        while (index < lines.Length)
        {
            var line = lines[index];
            var m = PatchHeader.Match(line);
            if (!m.Success)
            {
                throw new ArgumentException("Invalid patch string: " + line);
            }

            (var start1, var length1) = GetStartAndLength(m, 1, 2);
            (var start2, var length2) = GetStartAndLength(m, 3, 4);

            index++;

            IEnumerable<Diff> CreateDiffs()
            {
                while (index < lines.Length)
                {
                    line = lines[index];
                    if (!string.IsNullOrEmpty(line))
                    {
                        var sign = line[0];
                        if (sign == '@') // Start of next patch.
                            break;
                        yield return sign switch
                        {
                            '+' => Diff.Insert(line[1..].Replace("+", "%2b").UrlDecoded()),
                            '-' => Diff.Delete(line[1..].Replace("+", "%2b").UrlDecoded()),
                            ' ' => Diff.Equal(line[1..].Replace("+", "%2b").UrlDecoded()),
                            _ => throw new ArgumentException($"Invalid patch mode '{sign}' in: {line}")
                        };

                    }
                    index++;
                }
            }


            yield return new Patch
            (
                start1,
                length1,
                start2,
                length2,
                CreateDiffs().ToImmutableArray()
            );
        }
    }


    static (int start, int length) GetStartAndLength(Match m, int startIndex, int lengthIndex)
    {
        var lengthStr = m.Groups[lengthIndex].Value;
        var value = Convert.ToInt32(m.Groups[startIndex].Value);
        return lengthStr switch
        {
            "0" => (value, 0),
            "" => (value - 1, 1),
            _ => (value - 1, Convert.ToInt32(lengthStr))
        };
    }

    /// <summary>The largest <see cref="PatchSettings.PatchMargin"/> <see cref="Apply"/> accepts: less than half the Bitap width.</summary>
    internal const int MaxPatchMargin = Constants.MatchMaxBits / 2 - 1;

    /// <summary>
    /// Apply the patches to a text, as the original's <c>patch_apply</c>: each patch is looked for near its
    /// expected location, and applied where its text is found exactly or closely enough. The resulting text, and
    /// which fragments apply, are those of the original; the outcomes report how and where each patch applied.
    /// </summary>
    /// <param name="text">The text to patch.</param>
    /// <param name="matchSettings">How closely and how near a patch must match; <see langword="null"/> for <see cref="MatchSettings.Default"/>.</param>
    /// <param name="patchSettings">The delete threshold and margin; <see langword="null"/> for <see cref="PatchSettings.Default"/>.</param>
    /// <returns>The patched text, and one outcome per patch, in list order.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// A threshold is outside [0, 1], the distance is negative, or the margin is negative or 16 or more
    /// (half the 32-bit width of the fuzzy match; with such a margin, the original's <c>patch_apply</c> does not return).
    /// </exception>
    public PatchApplyResult Apply(string text, MatchSettings? matchSettings = null, PatchSettings? patchSettings = null)
    {
        if (text is null) throw new ArgumentNullException(nameof(text));
        var settings = patchSettings ?? PatchSettings.Default;
        var match = matchSettings ?? MatchSettings.Default;
        if (!(match.MatchThreshold >= 0 && match.MatchThreshold <= 1))
            throw new ArgumentOutOfRangeException(nameof(matchSettings), match.MatchThreshold, $"{nameof(MatchSettings.MatchThreshold)} must be between 0 and 1.");
        if (match.MatchDistance < 0)
            throw new ArgumentOutOfRangeException(nameof(matchSettings), match.MatchDistance, $"{nameof(MatchSettings.MatchDistance)} must not be negative.");
        if (!(settings.PatchDeleteThreshold >= 0 && settings.PatchDeleteThreshold <= 1))
            throw new ArgumentOutOfRangeException(nameof(patchSettings), settings.PatchDeleteThreshold, $"{nameof(PatchSettings.PatchDeleteThreshold)} must be between 0 and 1.");
        if (settings.PatchMargin < 0)
            throw new ArgumentOutOfRangeException(nameof(patchSettings), settings.PatchMargin, $"{nameof(PatchSettings.PatchMargin)} must not be negative.");
        // With a margin of half the Bitap width or more, SplitMax makes no progress (divergence V8).
        if (settings.PatchMargin > MaxPatchMargin)
            throw new ArgumentOutOfRangeException(nameof(patchSettings), settings.PatchMargin, $"{nameof(PatchSettings.PatchMargin)} must not be more than {MaxPatchMargin}.");
        if (_patches.IsEmpty)
        {
            return new PatchApplyResult(text, ImmutableArray<PatchOutcome>.Empty);
        }

        var nullPadding = settings.PatchMargin == PatchSettings.Default.PatchMargin
            ? NullPadding
            : CreateNullPadding(settings.PatchMargin);
        var paddingLength = nullPadding.Length;
        text = nullPadding + text + nullPadding;

        var fragments = _patches.AddPadding(nullPadding).SplitMax(settings.PatchMargin).ToList();

        // Reporting (divergence V2) is additive: it records what the loop below decides, and never changes
        // which location is chosen or which edits are made. Positions are kept in the padded text until the end.
        var expectedStarts = new int[_patches.Length];
        var nextSource = 0;
        var records = new FragmentRecord[fragments.Count];
        var ranges = new ResultRanges(fragments.Count);

        // delta keeps track of the offset between the expected and actual
        // location of the previous patch.  If there are patches expected at
        // positions 10 and 20, but the first patch was found at 12, delta is 2
        // and the second patch has an effective expected position of 22.
        var delta = 0;
        for (var x = 0; x < fragments.Count; x++)
        {
            var (aPatch, source, paddingBefore, paddingAfter) = fragments[x];
            for (; nextSource <= source; nextSource++)
                expectedStarts[nextSource] = _patches[nextSource].Start2 + delta;

            var expectedLoc = aPatch.Start2 + delta;
            var expectedStart = expectedLoc + paddingBefore - paddingLength;
            var text1 = aPatch.Diffs.Text1();
            int startLoc;
            double score;
            var endLoc = -1;
            if (text1.Length > Constants.MatchMaxBits)
            {
                // patch_splitMax will only provide an oversized pattern
                // in the case of a monster delete.
                (startLoc, score) = text.FindBestMatch(text1[..Constants.MatchMaxBits], expectedLoc, match);

                if (startLoc != -1)
                {
                    (endLoc, var endScore) = text.FindBestMatch(
                        text1[^Constants.MatchMaxBits..], expectedLoc + text1.Length - Constants.MatchMaxBits, match
                        );

                    if (endLoc == -1 || startLoc >= endLoc)
                    {
                        // Can't find valid trailing context.  Drop this patch.
                        startLoc = -1;
                    }
                    else
                    {
                        score = Math.Max(score, endScore);
                    }
                }
            }
            else
            {
                (startLoc, score) = text.FindBestMatch(text1, expectedLoc, match);
            }
            if (startLoc == -1)
            {
                // No match found.  :(
                records[x] = FragmentRecord.Failed(source, PatchFailureReason.NoMatch, expectedStart);
                // Subtract the delta for this failed patch from subsequent patches.
                delta -= aPatch.Length2 - aPatch.Length1;
                continue;
            }

            // Found a match.  :)
            delta = startLoc - expectedLoc;
            int actualEndLoc;
            if (endLoc == -1)
            {
                actualEndLoc = Math.Min(startLoc + text1.Length, text.Length);
            }
            else
            {
                actualEndLoc = Math.Min(endLoc + Constants.MatchMaxBits, text.Length);
            }
            var text2 = text[startLoc..actualEndLoc];
            var expectedLength = text1.Length - paddingBefore - paddingAfter;
            if (text1 == text2)
            {
                // Perfect match, just shove the Replacement text in.
                var perfectStart = startLoc + paddingBefore;
                var perfectRange = ranges.Add(perfectStart, perfectStart + expectedLength);
                ranges.Record(aPatch.Diffs, startLoc, perfectRange);
                records[x] = FragmentRecord.Applied(source, PatchApplyStatus.Exact, expectedStart, WorkingOffset(perfectStart), score, 0, perfectRange);
                text = text[..startLoc] + aPatch.Diffs.Text2()
                       + text[(startLoc + text1.Length)..];
                continue;
            }

            // Imperfect match.  Run a diff to get a framework of equivalent
            // indices.
            var diffs = Diff.Compute(text1, text2, CharacterDiffWithoutLineSpeedup).ToImmutableList();
            var levenshtein = diffs.Levenshtein();
            if (text1.Length > Constants.MatchMaxBits
                && levenshtein / (float)text1.Length
                > settings.PatchDeleteThreshold)
            {
                // The end points match, but the content is unacceptably bad.
                records[x] = FragmentRecord.Failed(source, PatchFailureReason.ContentMismatch, expectedStart);
                continue;
            }

            diffs = diffs.CleanupSemanticLossless().ToImmutableList();
            // A padded pattern may match imperfectly only because of its padding, with the caller's text there verbatim,
            // possibly shifted: look for it in the window widened by the padding length on each side.
            var widening = paddingBefore + paddingAfter > 0 ? paddingLength : 0;
            var verbatimStart = FindVerbatim(text, text1.AsSpan(paddingBefore, expectedLength),
                startLoc - widening, actualEndLoc + widening, startLoc + paddingBefore);
            var exact = verbatimStart >= 0;
            var matchStart = exact ? verbatimStart : startLoc + diffs.FindEquivalentLocation2(paddingBefore);
            var matchEnd = exact ? verbatimStart + expectedLength : startLoc + diffs.FindEquivalentLocation2(text1.Length - paddingAfter);
            var own = ranges.Add(matchStart, matchEnd);
            records[x] = FragmentRecord.Applied(source, exact ? PatchApplyStatus.Exact : PatchApplyStatus.Fuzzy,
                expectedStart, WorkingOffset(matchStart), score, exact ? 0 : levenshtein, own);

            var index1 = 0;
            foreach (var aDiff in aPatch.Diffs)
            {
                if (aDiff.Operation != Equal)
                {
                    var index2 = diffs.FindEquivalentLocation2(index1);
                    if (aDiff.Operation == Insert)
                    {
                        // Insertion
                        text = text.Insert(startLoc + index2, aDiff.Text);
                        ranges.Inserted(startLoc + index2, aDiff.Text.Length, own);
                    }
                    else if (aDiff.Operation == Delete)
                    {
                        // Deletion
                        var length = diffs.FindEquivalentLocation2(index1 + aDiff.Text.Length) - index2;
                        text = text.Remove(startLoc + index2, length);
                        ranges.Deleted(startLoc + index2, length);
                    }
                }
                if (aDiff.Operation != Delete)
                {
                    index1 += aDiff.Text.Length;
                }
            }
        }
        for (; nextSource < _patches.Length; nextSource++)
            expectedStarts[nextSource] = _patches[nextSource].Start2 + delta;

        // Strip the padding off.
        text = text.Substring(paddingLength, text.Length - 2 * paddingLength);
        return new PatchApplyResult(text, CreateOutcomes(expectedStarts, records, ranges, paddingLength, text.Length));

        // A position in the padded text as an offset in the working text, clamped to it.
        int WorkingOffset(int position) => Math.Max(0, Math.Min(position - paddingLength, text.Length - 2 * paddingLength));
    }

    /// <summary>
    /// The occurrence of <paramref name="expected"/> in <paramref name="text"/>[<paramref name="from"/>..<paramref name="to"/>]
    /// nearest to <paramref name="preferred"/>, or -1.
    /// </summary>
    private static int FindVerbatim(string text, ReadOnlySpan<char> expected, int from, int to, int preferred)
    {
        from = Math.Max(0, from);
        to = Math.Min(text.Length, to);
        if (to - from < expected.Length) return -1;
        if (expected.IsEmpty) return Math.Max(from, Math.Min(preferred, to));
        var best = -1;
        var window = text.AsSpan(from, to - from);
        for (var offset = 0; offset <= window.Length - expected.Length;)
        {
            var found = window[offset..].IndexOf(expected, StringComparison.Ordinal);
            if (found < 0) break;
            var position = from + offset + found;
            if (best < 0 || Math.Abs(position - preferred) < Math.Abs(best - preferred)) best = position;
            if (position >= preferred) break;
            offset += found + 1;
        }
        return best;
    }

    private ImmutableArray<PatchOutcome> CreateOutcomes(int[] expectedStarts, FragmentRecord[] records, ResultRanges ranges, int paddingLength, int textLength)
    {
        (int? Start, int? Length) Result(int start, int end)
        {
            start = Math.Max(0, Math.Min(start - paddingLength, textLength));
            end = Math.Max(start, Math.Min(end - paddingLength, textLength));
            return (start, end - start);
        }

        var outcomes = ImmutableArray.CreateBuilder<PatchOutcome>(_patches.Length);
        var r = 0;
        for (var source = 0; source < _patches.Length; source++)
        {
            var fragments = ImmutableArray.CreateBuilder<PatchFragmentOutcome>();
            int applied = 0, exact = 0;
            var failureReason = PatchFailureReason.None;
            int? actualStart = null, editDistance = null;
            double? matchScore = null;
            int rangeStart = int.MaxValue, rangeEnd = int.MinValue;
            for (; r < records.Length && records[r].Source == source; r++)
            {
                var record = records[r];
                if (record.Status == PatchApplyStatus.Failed)
                {
                    if (failureReason == PatchFailureReason.None) failureReason = record.FailureReason;
                    fragments.Add(new PatchFragmentOutcome(record.Status, record.FailureReason, record.ExpectedStart, null, null, null, null, null));
                    continue;
                }
                applied++;
                if (record.Status == PatchApplyStatus.Exact) exact++;
                actualStart ??= record.ActualStart;
                matchScore = Math.Max(matchScore ?? 0.0, record.MatchScore);
                editDistance = (editDistance ?? 0) + record.EditDistance;
                var (start, end) = ranges[record.Range];
                rangeStart = Math.Min(rangeStart, start);
                rangeEnd = Math.Max(rangeEnd, end);
                var (resultStart, resultLength) = Result(start, end);
                fragments.Add(new PatchFragmentOutcome(record.Status, PatchFailureReason.None, record.ExpectedStart,
                    record.ActualStart, record.MatchScore, record.EditDistance, resultStart, resultLength));
            }

            var status = applied == fragments.Count
                ? (exact == applied ? PatchApplyStatus.Exact : PatchApplyStatus.Fuzzy)
                : applied == 0 ? PatchApplyStatus.Failed : PatchApplyStatus.Partial;
            var result = applied == 0 ? ((int?)null, (int?)null) : Result(rangeStart, rangeEnd);
            outcomes.Add(new PatchOutcome(source, status, applied == fragments.Count ? PatchFailureReason.None : failureReason,
                expectedStarts[source], actualStart, matchScore, editDistance, result.Item1, result.Item2, fragments.ToImmutable()));
        }
        return outcomes.MoveToImmutable();
    }

    /// <summary>What <see cref="Apply"/> found for one fragment; the result range is looked up at the end.</summary>
    private readonly record struct FragmentRecord(
        int Source, PatchApplyStatus Status, PatchFailureReason FailureReason, int ExpectedStart,
        int ActualStart, double MatchScore, int EditDistance, int Range)
    {
        public static FragmentRecord Failed(int source, PatchFailureReason reason, int expectedStart)
            => new(source, PatchApplyStatus.Failed, reason, expectedStart, 0, 0, 0, -1);

        public static FragmentRecord Applied(int source, PatchApplyStatus status, int expectedStart, int actualStart, double matchScore, int editDistance, int range)
            => new(source, status, PatchFailureReason.None, expectedStart, actualStart, matchScore, editDistance, range);
    }

    /// <summary>
    /// The ranges of the working text that the matched text of each applied fragment became, adjusted after each edit
    /// (design D5). An edit of the fragment itself is covered by its range; a later edit that ends at or before a
    /// range (an insertion at its start included) shifts it, one inside resizes it, and one that overlaps an end
    /// extends the range to the edit's result.
    /// </summary>
    private sealed class ResultRanges(int capacity)
    {
        private readonly List<(int Start, int End)> _ranges = new(capacity);

        public (int Start, int End) this[int index] => _ranges[index];

        public int Add(int start, int end)
        {
            _ranges.Add((start, Math.Max(start, end)));
            return _ranges.Count - 1;
        }

        /// <summary>Record the edits of a patch applied verbatim at <paramref name="position"/>, one per diff.</summary>
        public void Record(ImmutableArray<Diff> diffs, int position, int own)
        {
            foreach (var diff in diffs)
            {
                switch (diff.Operation)
                {
                    case Equal:
                        position += diff.TextLength;
                        break;
                    case Insert:
                        Inserted(position, diff.TextLength, own);
                        position += diff.TextLength;
                        break;
                    case Delete:
                        Deleted(position, diff.TextLength);
                        break;
                }
            }
        }

        public void Inserted(int position, int length, int own)
        {
            if (length == 0) return;
            for (var i = 0; i < _ranges.Count; i++)
            {
                var (start, end) = _ranges[i];
                if (i == own)
                    _ranges[i] = (Math.Min(start, position), Math.Max(end, position) + length);
                else if (position <= start)
                    _ranges[i] = (start + length, end + length);
                else if (position < end)
                    _ranges[i] = (start, end + length);
            }
        }

        public void Deleted(int position, int length)
        {
            if (length == 0) return;
            int Map(int x) => x <= position ? x : x >= position + length ? x - length : position;
            for (var i = 0; i < _ranges.Count; i++)
            {
                var (start, end) = _ranges[i];
                _ranges[i] = (Map(start), Map(end));
            }
        }
    }
}

/// <summary>
/// Preparation steps of <see cref="PatchList.Apply"/>, as in the original's patch_apply.
/// </summary>
internal static class PatchListExtensions
{
    /// <summary>
    /// Add some padding on text start and end so that edges can match something.
    /// Intended to be called only from within patch_apply.
    /// </summary>
    /// <param name="patches">The patches.</param>
    /// <param name="padding">The padding added to each side of the text.</param>
    /// <returns>The patches, shifted by the padding, with the first and last one extended into it; each with its
    /// index in <paramref name="patches"/> and the number of padding characters added in front and at the end.</returns>
    internal static IEnumerable<ApplyFragment> AddPadding(this IReadOnlyList<Patch> patches, string padding)
    {
        for (var i = 0; i < patches.Count; i++)
        {
            var patch = patches[i].Bump(padding.Length);
            var before = 0;
            var after = 0;
            if (i == 0)
                (patch, before) = patch.AddPaddingInFront(padding);
            if (i == patches.Count - 1)
                (patch, after) = patch.AddPaddingAtEnd(padding);
            yield return new ApplyFragment(patch, i, before, after);
        }
    }


    /// <summary>
    /// Look through the patches and break up any which are longer than the
    /// maximum limit of the match algorithm.
    /// Intended to be called only from within patch_apply.
    ///  </summary>
    /// <param name="patches">The patches, with their source index and padding.</param>
    /// <param name="patchMargin">The context kept around each piece.</param>
    /// <returns>The pieces, each with the source index of the patch it comes from and the number of padding
    /// characters at the start and end of its text.</returns>
    internal static IEnumerable<ApplyFragment> SplitMax(this IEnumerable<ApplyFragment> patches, int patchMargin = 4)
    {
        var patchSize = Constants.MatchMaxBits;
        foreach (var fragment in patches)
        {
            var patch = fragment.Patch;
            if (patch.Length1 <= patchSize)
            {
                yield return fragment;
                continue;
            }

            var bigpatch = patch;
            // Remove the big old patch.
            (var start1, _, var start2, _, _) = bigpatch;
            var diffs = bigpatch.Diffs.ToImmutableList();
            var padding = new PaddingCounter(start1, start2, bigpatch.Diffs, fragment.PaddingBefore, fragment.PaddingAfter);

            var precontext = string.Empty;
            while (diffs.Any())
            {
                // Create one of several smaller patches.
                (int s1, int l1, int s2, int l2, List<Diff> thediffs)
                    = (start1 - precontext.Length, precontext.Length, start2 - precontext.Length, precontext.Length, new List<Diff>());
                var (pieceStart1, pieceStart2, precontextLength) = (start1, start2, precontext.Length);

                var empty = true;

                if (precontext.Length != 0)
                {
                    thediffs.Add(Diff.Equal(precontext));
                }
                while (diffs.Any() && l1 < patchSize - patchMargin)
                {
                    var first = diffs[0];
                    var diffType = diffs[0].Operation;
                    var diffText = diffs[0].Text;

                    if (first.Operation == Insert)
                    {
                        // Insertions are harmless.
                        l2 += diffText.Length;
                        start2 += diffText.Length;
                        thediffs.Add(Diff.Insert(diffText));
                        diffs = diffs.RemoveAt(0);
                        empty = false;
                    }
                    else if (first.IsLargeDelete(2 * patchSize) && thediffs.Count == 1 && thediffs[0].Operation == Equal)
                    {
                        // This is a large deletion.  Let it pass in one chunk.
                        l1 += diffText.Length;
                        start1 += diffText.Length;
                        thediffs.Add(Diff.Delete(diffText));
                        diffs = diffs.RemoveAt(0);
                        empty = false;
                    }
                    else
                    {
                        // Deletion or equality.  Only take as much as we can stomach.
                        var cutoff = diffText[..Math.Min(diffText.Length, patchSize - l1 - patchMargin)];
                        l1 += cutoff.Length;
                        start1 += cutoff.Length;
                        if (diffType == Equal)
                        {
                            l2 += cutoff.Length;
                            start2 += cutoff.Length;
                        }
                        else
                        {
                            empty = false;
                        }
                        thediffs.Add(Diff.Create(diffType, cutoff));
                        if (cutoff == first.Text)
                        {
                            diffs = diffs.RemoveAt(0);
                        }
                        else
                        {
                            diffs = diffs.RemoveAt(0).Insert(0, first.Replace(first.Text[cutoff.Length..]));
                        }
                    }
                }
                
                // Compute the head context for the next patch.
                precontext = thediffs.Text2();
                
                // if (thediffs.Text2() != precontext) throw new E
                precontext = precontext[Math.Max(0, precontext.Length - patchMargin)..];

                // Append the end context for this patch.
                var text1 = diffs.Text1();
                var postcontext = text1.Length > patchMargin ? text1[..patchMargin] : text1;

                if (postcontext.Length != 0)
                {
                    l1 += postcontext.Length;
                    l2 += postcontext.Length;
                    var lastDiff = thediffs.Last();
                    if (thediffs.Count > 0 && lastDiff.Operation == Equal)
                        thediffs[^1] = lastDiff.Append(postcontext);
                    else
                        thediffs.Add(Diff.Equal(postcontext));
                }
                if (!empty)
                {
                    var (before, after) = padding.Count(pieceStart2 - precontextLength, pieceStart2, pieceStart1, start1, start1 + postcontext.Length);
                    yield return new ApplyFragment(new Patch(s1, l1, s2, l2, thediffs.ToImmutableArray()), fragment.SourceIndex, before, after);
                }
            }
        }
    }

    /// <summary>
    /// Counts the padding characters at the start and end of a piece that <see cref="SplitMax"/> cuts from a big patch.
    /// A piece's text is its precontext (a range of the big patch's Text2), the Text1 it consumes and its postcontext
    /// (ranges of the big patch's Text1). The front padding is the first <c>before</c> characters of both texts, the
    /// back padding the last <c>after</c> characters of each.
    /// </summary>
    private readonly struct PaddingCounter
    {
        private readonly int _start1, _start2, _length1, _length2, _before, _after;

        public PaddingCounter(int start1, int start2, ImmutableArray<Diff> diffs, int before, int after)
        {
            (_start1, _start2, _before, _after) = (start1, start2, before, after);
            foreach (var diff in diffs)
            {
                if (diff.Operation != Insert) _length1 += diff.TextLength;
                if (diff.Operation != Delete) _length2 += diff.TextLength;
            }
        }

        /// <summary>
        /// The padding at the start and end of a piece made of Text2[<paramref name="pre"/>..<paramref name="consumed2"/>)
        /// followed by Text1[<paramref name="consumed1"/>..<paramref name="end1"/>), all as positions in the patched text.
        /// </summary>
        public (int Before, int After) Count(int pre, int consumed2, int consumed1, int end1, int post1)
        {
            if (_before == 0 && _after == 0) return (0, 0);
            // The piece's text as segments of one of the two texts, relative to the big patch.
            Span<(int Start, int End, bool InText2)> segments = stackalloc (int, int, bool)[]
            {
                (pre - _start2, consumed2 - _start2, true),
                (consumed1 - _start1, end1 - _start1, false),
                (end1 - _start1, post1 - _start1, false),
            };
            var before = 0;
            foreach (var (start, end, _) in segments)
            {
                if (end <= start) continue;
                var count = start < _before ? Math.Min(end, _before) - start : 0;
                before += count;
                if (count < end - start) break;
            }
            var after = 0;
            for (var i = segments.Length - 1; i >= 0; i--)
            {
                var (start, end, inText2) = segments[i];
                if (end <= start) continue;
                var paddingStart = (inText2 ? _length2 : _length1) - _after;
                var count = end > paddingStart ? end - Math.Max(start, paddingStart) : 0;
                after += count;
                if (count < end - start) break;
            }
            return (before, after);
        }
    }
}

/// <summary>A patch as <see cref="PatchList.Apply"/> matches it, with the index of the caller's patch it comes from
/// and the number of padding characters at the start and end of its text.</summary>
internal readonly record struct ApplyFragment(Patch Patch, int SourceIndex, int PaddingBefore, int PaddingAfter);
