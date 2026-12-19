namespace Net.Code.DiffMatchPatch;

/// <summary>
/// An immutable list of diffs, as returned by <see cref="Diff.Compute"/>, <see cref="DiffList.MakeHumanReadable"/>,
/// <see cref="DiffList.OptimizeForMachineProcessing"/> and <see cref="DiffList.FromDelta"/>.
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

    public int Count => Diffs.Length;

    public Diff this[int index] => Diffs[index];

    public ImmutableList<Diff> ToImmutableList() => Diffs.ToImmutableList();

    public IEnumerator<Diff> GetEnumerator() => ((IEnumerable<Diff>)Diffs).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public bool Equals(DiffResult other) => Diffs.SequenceEqual(other.Diffs);

    public override bool Equals(object? obj) => obj is DiffResult other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var diff in Diffs)
            hash.Add(diff);
        return hash.ToHashCode();
    }

    public static bool operator ==(DiffResult left, DiffResult right) => left.Equals(right);

    public static bool operator !=(DiffResult left, DiffResult right) => !left.Equals(right);
}
