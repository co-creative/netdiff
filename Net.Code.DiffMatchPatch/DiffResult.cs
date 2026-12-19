namespace Net.Code.DiffMatchPatch;

/// <summary>
/// An immutable list of diffs, as returned by <see cref="Diff.Compute"/>, <see cref="DiffList.MakeHumanReadable"/>,
/// <see cref="DiffList.OptimizeForMachineProcessing"/> and <see cref="DiffList.FromDelta(string, string)"/>.
/// <c>default(DiffResult)</c> is an empty result.
/// Two results are equal when they contain equal diffs in the same order.
/// </summary>
public readonly struct DiffResult : IReadOnlyList<Diff>, IEquatable<DiffResult>
{
    private readonly ImmutableArray<Diff> _diffs;

    /// <summary>
    /// A result for which the source texts may be known, so that cleanup operations
    /// do not need to reconstruct them from the diffs.
    /// </summary>
    internal DiffResult(ImmutableArray<Diff> diffs, string? text1 = null, string? text2 = null)
    {
        _diffs = diffs;
        SourceText = text1;
        DestinationText = text2;
    }

    /// <summary>The source text, if known (otherwise null).</summary>
    internal string? SourceText { get; }

    /// <summary>The destination text, if known (otherwise null).</summary>
    internal string? DestinationText { get; }

    private ImmutableArray<Diff> Diffs => _diffs.IsDefault ? ImmutableArray<Diff>.Empty : _diffs;

    /// <summary>Create a result from a sequence of diffs.</summary>
    /// <param name="diffs">The diffs, in order.</param>
    /// <returns>An immutable copy of <paramref name="diffs"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="diffs"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="diffs"/> contains a diff with an undefined operation, such as <c>default(Diff)</c>.</exception>
    public static DiffResult Create(IEnumerable<Diff> diffs)
    {
        if (diffs is null) throw new ArgumentNullException(nameof(diffs));
        var array = diffs.ToImmutableArray();
        foreach (var diff in array)
        {
            if (diff.Operation is not (Operation.Delete or Operation.Insert or Operation.Equal))
                throw new ArgumentException($"Invalid operation: {diff.Operation}.", nameof(diffs));
        }
        return new DiffResult(array);
    }

    /// <summary>The number of diffs.</summary>
    public int Count => Diffs.Length;

    /// <summary>The diff at <paramref name="index"/>.</summary>
    /// <param name="index">The zero-based index.</param>
    public Diff this[int index] => Diffs[index];

    /// <summary>
    /// The change set whose edits are the changes of this diff: each run of deletions and insertions between two
    /// equalities becomes one edit over the diff's source text. A run whose deleted and inserted texts are equal
    /// changes nothing and is left out.
    /// </summary>
    /// <returns>A change set over the source text that gives the destination text.</returns>
    public ChangeSet ToChangeSet()
    {
        var edits = new List<TextEdit>();
        var position = 0;
        var runStart = 0;
        var deleted = new StringBuilder();
        var inserted = new StringBuilder();
        foreach (var diff in Diffs)
        {
            switch (diff.Operation)
            {
                case Operation.Delete:
                    deleted.Append(diff.Text);
                    position += diff.TextLength;
                    break;
                case Operation.Insert:
                    inserted.Append(diff.Text);
                    break;
                default:
                    if (diff.TextLength == 0) break;
                    AddRun();
                    position += diff.TextLength;
                    runStart = position;
                    break;
            }
        }
        AddRun();
        return ChangeSet.Canonical(position, edits);

        void AddRun()
        {
            if (deleted.Length != inserted.Length || !deleted.Equals(inserted))
                edits.Add(new TextEdit(runStart, deleted.Length, inserted.ToString()));
            deleted.Clear();
            inserted.Clear();
        }
    }

    /// <summary>The diffs as an <see cref="ImmutableList{T}"/>.</summary>
    public ImmutableList<Diff> ToImmutableList() => Diffs.ToImmutableList();

    /// <summary>Enumerate the diffs in order.</summary>
    public IEnumerator<Diff> GetEnumerator() => ((IEnumerable<Diff>)Diffs).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Whether <paramref name="other"/> has equal diffs in the same order.</summary>
    /// <param name="other">The result to compare with.</param>
    public bool Equals(DiffResult other) => Diffs.SequenceEqual(other.Diffs);

    /// <summary>Whether <paramref name="obj"/> is a <see cref="DiffResult"/> with equal diffs in the same order.</summary>
    /// <param name="obj">The object to compare with.</param>
    public override bool Equals(object? obj) => obj is DiffResult other && Equals(other);

    /// <summary>A hash code computed from the diffs.</summary>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var diff in Diffs)
            hash.Add(diff);
        return hash.ToHashCode();
    }

    /// <summary>Whether two results have equal diffs in the same order.</summary>
    /// <param name="left">The first result.</param>
    /// <param name="right">The second result.</param>
    public static bool operator ==(DiffResult left, DiffResult right) => left.Equals(right);

    /// <summary>Whether two results differ.</summary>
    /// <param name="left">The first result.</param>
    /// <param name="right">The second result.</param>
    public static bool operator !=(DiffResult left, DiffResult right) => !left.Equals(right);
}
