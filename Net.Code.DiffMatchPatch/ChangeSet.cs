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
