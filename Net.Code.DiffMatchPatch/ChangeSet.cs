namespace Net.Code.DiffMatchPatch;

/// <summary>
/// An immutable set of edits over a base text, in canonical form: ordered by <see cref="TextEdit.Start"/>, within the base,
/// not overlapping, not touching (between two edits there is at least one unchanged base character), and with no edit that
/// changes nothing. All offsets and lengths are UTF-16 code units.
/// Two change sets are equal when their base lengths and edits are equal; because touching edits are combined,
/// change sets with the same effect on the same base compare equal.
/// </summary>
public sealed record ChangeSet
{
    // _newStarts[i] is the offset of edit i's replacement in the new text.
    private readonly int[] _newStarts;

    private ChangeSet(int baseLength, ImmutableArray<TextEdit> edits)
    {
        BaseLength = baseLength;
        Edits = edits;
        _newStarts = new int[edits.Length];
        var delta = 0;
        for (var i = 0; i < edits.Length; i++)
        {
            _newStarts[i] = edits[i].Start + delta;
            delta += edits[i].NewText.Length - edits[i].Length;
        }
        NewLength = baseLength + delta;
    }

    /// <summary>The length of the base text the edits apply to.</summary>
    public int BaseLength { get; }

    /// <summary>The length of the text after the edits are applied.</summary>
    public int NewLength { get; }

    /// <summary>The edits, in canonical form.</summary>
    public ImmutableArray<TextEdit> Edits { get; }

    /// <summary>Create a change set with no edits.</summary>
    /// <param name="baseLength">The length of the base text.</param>
    /// <returns>A change set that leaves a base of length <paramref name="baseLength"/> unchanged.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="baseLength"/> is negative.</exception>
    public static ChangeSet Empty(int baseLength)
    {
        if (baseLength < 0) throw new ArgumentOutOfRangeException(nameof(baseLength), baseLength, "Must not be negative.");
        return new ChangeSet(baseLength, ImmutableArray<TextEdit>.Empty);
    }

    /// <summary>
    /// Create a change set from edits in any order. The edits are sorted by start (an insertion before a replacement
    /// at the same offset, otherwise in the given order), edits that touch are combined into one, and edits that change
    /// nothing (length 0 and an empty new text) are dropped.
    /// </summary>
    /// <param name="baseLength">The length of the base text.</param>
    /// <param name="edits">The edits; ranges of the base text.</param>
    /// <returns>The change set with the edits in canonical form.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="baseLength"/> is negative.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="edits"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// Two edits overlap (an insertion strictly inside another edit's range counts as overlapping), or an edit falls outside the base.
    /// </exception>
    public static ChangeSet Create(int baseLength, IEnumerable<TextEdit> edits)
    {
        if (baseLength < 0) throw new ArgumentOutOfRangeException(nameof(baseLength), baseLength, "Must not be negative.");
        if (edits is null) throw new ArgumentNullException(nameof(edits));

        var sorted = edits.Select((edit, index) => (edit, index)).ToList();
        foreach (var (edit, _) in sorted)
        {
            if ((long)edit.Start + edit.Length > baseLength)
                throw new ArgumentException($"The edit {edit} falls outside the base of length {baseLength}.", nameof(edits));
        }
        // Stable: by start, insertions first, then in the given order.
        sorted.Sort((x, y) =>
        {
            var c = x.edit.Start.CompareTo(y.edit.Start);
            if (c != 0) return c;
            c = x.edit.Length.CompareTo(y.edit.Length);
            return c != 0 ? c : x.index.CompareTo(y.index);
        });
        for (var i = 1; i < sorted.Count; i++)
        {
            var previous = sorted[i - 1].edit;
            var current = sorted[i].edit;
            if (previous.End > current.Start)
                throw new ArgumentException($"The edits {previous} and {current} overlap.", nameof(edits));
        }
        return Canonical(baseLength, sorted.Select(e => e.edit));
    }

    /// <summary>
    /// Create a change set from edits that are ordered and do not overlap: drop empty edits and combine touching ones.
    /// </summary>
    internal static ChangeSet Canonical(int baseLength, IEnumerable<TextEdit> orderedEdits)
    {
        var builder = ImmutableArray.CreateBuilder<TextEdit>();
        StringBuilder? combined = null;
        foreach (var edit in orderedEdits)
        {
            if (edit.Length == 0 && edit.NewText.Length == 0) continue;
            if (builder.Count > 0 && builder[builder.Count - 1].End == edit.Start)
            {
                var last = builder[builder.Count - 1];
                combined ??= new StringBuilder();
                combined.Clear().Append(last.NewText).Append(edit.NewText);
                builder[builder.Count - 1] = new TextEdit(last.Start, last.Length + edit.Length, combined.ToString());
            }
            else
            {
                builder.Add(edit);
            }
        }
        return new ChangeSet(baseLength, builder.ToImmutable());
    }

    /// <summary>Apply the edits to <paramref name="baseText"/>.</summary>
    /// <param name="baseText">The base text; its length must be <see cref="BaseLength"/>.</param>
    /// <returns>The base text with every edit applied.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="baseText"/> is null.</exception>
    /// <exception cref="ArgumentException">The length of <paramref name="baseText"/> is not <see cref="BaseLength"/>.</exception>
    public string Apply(string baseText)
    {
        CheckBaseText(baseText, nameof(baseText));
        if (Edits.IsEmpty) return baseText;
        return string.Create(NewLength, (baseText, Edits), static (span, state) =>
        {
            var (text, edits) = state;
            var from = 0;
            var to = 0;
            foreach (var edit in edits)
            {
                text.AsSpan(from, edit.Start - from).CopyTo(span.Slice(to));
                to += edit.Start - from;
                edit.NewText.AsSpan().CopyTo(span.Slice(to));
                to += edit.NewText.Length;
                from = edit.End;
            }
            text.AsSpan(from).CopyTo(span.Slice(to));
        });
    }

    /// <summary>
    /// Map a position of the base text to the corresponding offset in the new text.
    /// A position at the start or end of an edit's range, or strictly inside it, maps to the start of the edit's
    /// replacement for <see cref="Association.Before"/> and to its end for <see cref="Association.After"/>;
    /// at the end of a range that has no replacement, both are the same offset.
    /// </summary>
    /// <param name="position">An offset in the base text, in [0, <see cref="BaseLength"/>].</param>
    /// <param name="association">Which side text inserted or replaced at the position ends up on.</param>
    /// <returns>The offset in the new text, and whether the position lay strictly inside a replaced or deleted range.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="position"/> is outside [0, <see cref="BaseLength"/>], or <paramref name="association"/> is not a defined value.
    /// </exception>
    public MappedPosition MapPosition(int position, Association association)
    {
        if (position < 0 || position > BaseLength)
            throw new ArgumentOutOfRangeException(nameof(position), position, $"Must be in [0, {BaseLength}].");
        CheckAssociation(association, nameof(association));
        return MapPosition(position, association, FirstEndingAtOrAfter(position));
    }

    /// <summary>
    /// Map a range of the base text to the corresponding range of the new text, and report how the edits affect it
    /// (see <see cref="MappedRangeKind"/>). Edits that only touch the range stay outside the mapped range; the mapped range
    /// of a <see cref="MappedRangeKind.Modified"/> range covers the replacement text of every edit that enters it.
    /// </summary>
    /// <param name="start">The start of the range in the base text.</param>
    /// <param name="length">The length of the range.</param>
    /// <param name="emptyRangeAssociation">
    /// For an empty range: the association its position is mapped with (see <see cref="MapPosition"/>). The default is
    /// <see cref="Association.Before"/>.
    /// </param>
    /// <returns>The range in the new text and its kind.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="start"/> or <paramref name="length"/> is negative, the range ends after <see cref="BaseLength"/>,
    /// or <paramref name="emptyRangeAssociation"/> is not a defined value.
    /// </exception>
    public MappedRange MapRange(int start, int length, Association emptyRangeAssociation = Association.Before)
    {
        if (start < 0 || start > BaseLength)
            throw new ArgumentOutOfRangeException(nameof(start), start, $"Must be in [0, {BaseLength}].");
        if (length < 0 || length > BaseLength - start)
            throw new ArgumentOutOfRangeException(nameof(length), length, $"The range must end at or before {BaseLength}.");
        CheckAssociation(emptyRangeAssociation, nameof(emptyRangeAssociation));

        var first = FirstEndingAtOrAfter(start);
        if (length == 0)
        {
            var mapped = MapPosition(start, emptyRangeAssociation, first);
            var kind = first == Edits.Length || Edits[first].Start > start ? MappedRangeKind.Unchanged
                : mapped.IsDeleted ? MappedRangeKind.Modified
                : MappedRangeKind.Touched;
            return new MappedRange(mapped.Position, 0, kind);
        }

        var end = start + length;
        var last = FirstStartingAfter(end) - 1;
        if (first > last)
        {
            var delta = DeltaBefore(first);
            return new MappedRange(start + delta, length, MappedRangeKind.Unchanged);
        }

        var firstEnters = Enters(Edits[first], start, end);
        var lastEnters = Enters(Edits[last], start, end);
        var mappedStart = MapPosition(start, firstEnters ? Association.Before : Association.After, first).Position;
        var endIndex = Edits[last].End >= end ? last : last + 1;
        var mappedEnd = MapPosition(end, lastEnters ? Association.After : Association.Before, endIndex).Position;

        MappedRangeKind rangeKind;
        if (first == last && firstEnters && Edits[first].NewText.Length == 0 && Edits[first].Start <= start && Edits[first].End >= end)
            rangeKind = MappedRangeKind.Deleted;
        else if (firstEnters || lastEnters || last - first >= 2)
            rangeKind = MappedRangeKind.Modified;
        else
            rangeKind = MappedRangeKind.Touched;
        return new MappedRange(mappedStart, mappedEnd - mappedStart, rangeKind);

        static bool Enters(TextEdit edit, int start, int end) => edit.Start < end && edit.End > start;
    }

    /// <summary>Map <paramref name="position"/>, given the index of the first edit that ends at or after it.</summary>
    internal MappedPosition MapPosition(int position, Association association, int index)
    {
        if (index == Edits.Length || Edits[index].Start > position)
            return new MappedPosition(position + DeltaBefore(index), false);
        var edit = Edits[index];
        var newStart = _newStarts[index];
        var mapped = association == Association.Before ? newStart : newStart + edit.NewText.Length;
        return new MappedPosition(mapped, position > edit.Start && position < edit.End);
    }

    /// <summary>The change in length caused by the edits before the edit at <paramref name="index"/>.</summary>
    private int DeltaBefore(int index)
        => index == Edits.Length ? NewLength - BaseLength : _newStarts[index] - Edits[index].Start;

    /// <summary>The index of the first edit that ends at or after <paramref name="position"/>, or the number of edits.</summary>
    internal int FirstEndingAtOrAfter(int position)
    {
        int lo = 0, hi = Edits.Length;
        while (lo < hi)
        {
            var mid = (lo + hi) >>> 1;
            if (Edits[mid].End < position) lo = mid + 1; else hi = mid;
        }
        return lo;
    }

    /// <summary>The index of the first edit that starts after <paramref name="position"/>, or the number of edits.</summary>
    private int FirstStartingAfter(int position)
    {
        int lo = 0, hi = Edits.Length;
        while (lo < hi)
        {
            var mid = (lo + hi) >>> 1;
            if (Edits[mid].Start <= position) lo = mid + 1; else hi = mid;
        }
        return lo;
    }

    private static void CheckAssociation(Association association, string paramName)
    {
        if (association is not (Association.Before or Association.After))
            throw new ArgumentOutOfRangeException(paramName, association, "Not a defined association.");
    }

    /// <summary>
    /// The change set over this set's base that has the effect of applying this set and then <paramref name="next"/>.
    /// The base text is not needed: text that <paramref name="next"/> changes inside this set's replacements is taken
    /// from their <see cref="TextEdit.NewText"/>.
    /// </summary>
    /// <param name="next">A change set over the new text of this set.</param>
    /// <returns>The composed change set, in canonical form.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="next"/> is null.</exception>
    /// <exception cref="ArgumentException">The <see cref="BaseLength"/> of <paramref name="next"/> is not this set's <see cref="NewLength"/>.</exception>
    public ChangeSet Compose(ChangeSet next)
    {
        if (next is null) throw new ArgumentNullException(nameof(next));
        if (next.BaseLength != NewLength)
            throw new ArgumentException($"The change set's base length is {next.BaseLength}; this set's new length is {NewLength}.", nameof(next));

        var first = Edits;
        var second = next.Edits;
        var result = new List<TextEdit>(first.Length + second.Length);
        var text = new StringBuilder();
        int a = 0, b = 0;
        while (a < first.Length || b < second.Length)
        {
            // A cluster: the edits of this set (by their replacement in the middle text) and of next that overlap or touch there.
            int a0 = a, b0 = b, start, end;
            if (b == second.Length || (a < first.Length && _newStarts[a] <= second[b].Start))
            {
                start = _newStarts[a];
                end = start + first[a++].NewText.Length;
            }
            else
            {
                start = second[b].Start;
                end = second[b++].End;
            }
            while (true)
            {
                if (a < first.Length && _newStarts[a] <= end)
                    end = Math.Max(end, _newStarts[a] + first[a++].NewText.Length);
                else if (b < second.Length && second[b].Start <= end)
                    end = Math.Max(end, second[b++].End);
                else
                    break;
            }

            var baseStart = start - DeltaBefore(a0);
            var baseEnd = end - DeltaBefore(a);
            string newText;
            if (b == b0)
                newText = first[a0].NewText;
            else if (a == a0 || (b - b0 == 1 && second[b0].Start <= start && second[b0].End >= end))
                newText = second[b0].NewText;
            else
                newText = ComposeText(first, a0, second, b0, b, start, end, text);
            result.Add(new TextEdit(baseStart, baseEnd - baseStart, newText));
        }
        return Canonical(BaseLength, result);
    }

    /// <summary>
    /// The text of a cluster from <paramref name="start"/> to <paramref name="end"/> of the middle text: the edits of
    /// <paramref name="second"/> applied to it. Every part of the cluster that no edit of <paramref name="second"/> covers
    /// lies in a replacement of this set.
    /// </summary>
    private string ComposeText(ImmutableArray<TextEdit> first, int a, ImmutableArray<TextEdit> second, int b, int bEnd, int start, int end, StringBuilder text)
    {
        text.Clear();
        var position = start;
        while (true)
        {
            if (b < bEnd && second[b].Start == position)
            {
                text.Append(second[b].NewText);
                position = second[b++].End;
                continue;
            }
            if (position >= end) break;
            while (_newStarts[a] + first[a].NewText.Length <= position) a++;
            var stop = Math.Min(_newStarts[a] + first[a].NewText.Length, b < bEnd ? second[b].Start : end);
            text.Append(first[a].NewText, position - _newStarts[a], stop - position);
            position = stop;
        }
        return text.ToString();
    }

    /// <summary>The change set over the new text that restores <paramref name="baseText"/>.</summary>
    /// <param name="baseText">The base text of this set; its length must be <see cref="BaseLength"/>.</param>
    /// <returns>A change set with base length <see cref="NewLength"/> that gives <paramref name="baseText"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="baseText"/> is null.</exception>
    /// <exception cref="ArgumentException">The length of <paramref name="baseText"/> is not <see cref="BaseLength"/>.</exception>
    public ChangeSet Invert(string baseText)
    {
        CheckBaseText(baseText, nameof(baseText));
        var edits = ImmutableArray.CreateBuilder<TextEdit>(Edits.Length);
        for (var i = 0; i < Edits.Length; i++)
            edits.Add(new TextEdit(_newStarts[i], Edits[i].NewText.Length, baseText.Substring(Edits[i].Start, Edits[i].Length)));
        return new ChangeSet(NewLength, edits.MoveToImmutable());
    }

    private void CheckBaseText(string baseText, string paramName)
    {
        if (baseText is null) throw new ArgumentNullException(paramName);
        if (baseText.Length != BaseLength)
            throw new ArgumentException($"The text has length {baseText.Length}; the change set's base length is {BaseLength}.", paramName);
    }

    /// <summary>Whether <paramref name="other"/> has the same base length and equal edits.</summary>
    /// <param name="other">The change set to compare with.</param>
    public bool Equals(ChangeSet? other)
        => other is not null && BaseLength == other.BaseLength && Edits.SequenceEqual(other.Edits);

    /// <summary>A hash code computed from the base length and the edits.</summary>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(BaseLength);
        foreach (var edit in Edits)
            hash.Add(edit);
        return hash.ToHashCode();
    }
}
